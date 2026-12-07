using System;
using ColdStorage.Framework;
using Scada.Core.Message;
using ScadaSystem.Core.Telemetry;

namespace ColdStorage.Devices
{
    public class Generator : IActuator
    {
        private const string ActiveMetric = "generator_active";
        private const string FuelMetric = "fuel_percent";
        private const string RuntimeMetric = "runtime_hours";
        private const string FaultedMetric = "generator_faulted";

        public string Id { get; private set; }
        public string Name { get; private set; }
        public bool IsActive { get; private set; }

        public bool IsFaulty { get; private set; } = false;
        public double Fuel { get; private set; } = 100.0; // Percentage
        public double Runtime { get; private set; } = 0.0; // in hours
        public string Status => IsFaulty ? "Faulty" : (IsActive ? "Running" : "Standby");

        // Optional: Connect to the Message Bus
        private readonly IMessageBus? _messageBus;
        private readonly string _roomId;

        public Generator(string id, string name, IMessageBus? messageBus = null, double initialFuel = 100.0,
            string roomId = "Unknown")
        {
            Id = id;
            Name = name;
            IsActive = false;
            IsFaulty = false;
            Fuel = initialFuel;
            Runtime = 0.0;
            ArgumentException.ThrowIfNullOrWhiteSpace(roomId);
            _roomId = roomId;
            _messageBus = messageBus;

            _messageBus?.Subscribe("PowerAlarmTriggered", _ => Start());

            _messageBus?.Subscribe("StartGeneratorCommand", _ => Start());
        }

        public void Switch(bool turnOn)
        {
            if (turnOn)
                Start();
            else
                Stop();
        }
        public void Start()
        {
            if (IsActive) return;

            if (IsFaulty || Fuel <= 0)
            {
                Fail($"{Name} failed to start (faulty or 0% fuel).");
                return;
            }

            IsActive = true;
            Console.WriteLine($"[{Name}] Generator is now running. Producing power...");
            PublishTelemetry(ActiveMetric, 1.0);

            // Publish event to the system
            _messageBus?.Publish("GeneratorStarted", new { GeneratorId = Id, Status, Fuel, Runtime, Timestamp = DateTime.UtcNow });
        }

        public void Stop()
        {
            if (!IsActive) return;

            IsActive = false;
            Console.WriteLine($"[{Name}] Generator stopped.");
            PublishTelemetry(ActiveMetric, 0.0);

            // Publish event to the system
            _messageBus?.Publish("GeneratorStopped", new { GeneratorId = Id, Status, Fuel, Runtime, Timestamp = DateTime.UtcNow });
        }
    
        public void UpdateTick(double hours)
        {
            if (!IsActive || IsFaulty) return;
            
            if (IsActive)
            {
                Runtime += hours;
                Fuel -= hours * 5; // Consumes 5% fuel per hour

                if (Fuel <= 0)
                    Fuel = 0;

                PublishTelemetry(FuelMetric, Fuel);
                PublishTelemetry(RuntimeMetric, Runtime);

                if (Fuel <= 0)
                {
                    Fail($"{Name} ran out of fuel.");
                }
            }
        }

        public void SetFault(bool isFaulty)
        {
            if (isFaulty)
            {
                Fail($"{Name} is marked as faulty.");
            }
            else
            {
                IsFaulty = false;
                Console.WriteLine($"[{Name}] Generator fault cleared.");
                PublishTelemetry(FaultedMetric, 0.0);
                _messageBus?.Publish("GeneratorFaultCleared", new { GeneratorId = Id, Message = $"{Name} fault cleared.", Timestamp = DateTime.UtcNow });
            }
        }

        private void Fail(string message)
        {
            Stop();
            IsFaulty = true;
            PublishTelemetry(FaultedMetric, 1.0);
            _messageBus?.Publish("GeneratorFaultAlarm", new { GeneratorId = Id, Message = message, Timestamp = DateTime.UtcNow });
        }

        private void PublishTelemetry(string metric, double value)
        {
            _messageBus?.Publish("TelemetryRecorded", new TelemetryData
            {
                DeviceId = Id,
                RoomId = _roomId,
                Metric = metric,
                value = value,
                Timestamp = DateTime.UtcNow
            });
        }
    }
}
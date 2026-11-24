using System;
using ColdStorage.Framework;
using Scada.Core.Message;

namespace ColdStorage.Devices
{
    public class Generator : IActuator
    {
        public string Id { get; private set; }
        public string Name { get; private set; }
        public bool IsActive { get; private set; }

        public bool IsFaulty { get; private set; } = false;
        public double Fuel { get; private set; } = 100.0; // Percentage
        public double Runtime { get; private set; } = 0.0; // in hours
        public string Status => IsFaulty ? "Faulty" : (IsActive ? "Running" : "Standby");

        // Optional: Connect to the Message Bus
        private readonly IMessageBus? _messageBus;

        public Generator(string id, string name, IMessageBus? messageBus = null, double initialFuel = 100.0)
        {
            Id = id;
            Name = name;
            IsActive = false;
            IsFaulty = false;
            Fuel = initialFuel;
            Runtime = 0.0;
            _messageBus = messageBus;

            _messageBus?.Subscribe("PowerOutageDetected", _ => Start());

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
                IsFaulty = true;
                Console.WriteLine($"[{Name}] Generator cannot start. It is faulty or out of fuel.");
                _messageBus?.Publish("GeneratorFaultAlarm", new { GeneratorId = Id, Message = $"{Name} failed to start (faulty or 0% fuel).", Timestamp = DateTime.UtcNow });
                
                return;
            }

            IsActive = true;
            Console.WriteLine($"[{Name}] Generator is now running. Producing power...");

            // Publish event to the system
            _messageBus?.Publish("GeneratorStarted", new { GeneratorId = Id, Status, Fuel, Runtime, Timestamp = DateTime.UtcNow });
        }

        public void Stop()
        {
            if (!IsActive) return;

            IsActive = false;
            Console.WriteLine($"[{Name}] Generator stopped.");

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
                {
                    Fuel = 0;
                    IsActive = false;
                    SetFault(true);
                    Stop();
                    Console.WriteLine($"[{Name}] Generator has run out of fuel and stopped.");
                    _messageBus?.Publish("GeneratorFaultAlarm", new { GeneratorId = Id, Message = $"{Name} ran out of fuel.", Timestamp = DateTime.UtcNow });
                }
            }
        }

        public void SetFault(bool isFaulty)
        {
            IsFaulty = isFaulty;
            if (isFaulty)
            {
                IsActive = false;
                Console.WriteLine($"[{Name}] Generator is now marked as FAULTY.");
                _messageBus?.Publish("GeneratorFaultAlarm", new { GeneratorId = Id, Message = $"{Name} is marked as faulty.", Timestamp = DateTime.UtcNow });
            }
            else
            {
                Console.WriteLine($"[{Name}] Generator fault cleared.");
                _messageBus?.Publish("GeneratorFaultCleared", new { GeneratorId = Id, Message = $"{Name} fault cleared.", Timestamp = DateTime.UtcNow });
            }
        }
    }
}
using System;
using System.Collections.Generic;
using ColdStorage.Framework;
using ColdStorage.Sensors;
using ColdStorage.Storage;
using Scada.Core.Message;
using ScadaSystem.Core.Telemetry;

namespace ColdStorage.Devices
{
    /// <summary>Saves readings from every added sensor and actuator in one call. Update the sensors before each Record.</summary>
    public class TelemetryRecorder : IDisposable
    {
        private readonly ITelemetryStore _store;
        private readonly List<(string RoomId, IDevice Device)> _devices = new();
        private readonly object _lock = new();
        private readonly IMessageBus? _messageBus;

        public TelemetryRecorder(ITelemetryStore store)
        {
            ArgumentNullException.ThrowIfNull(store);
            _store = store;
        }

        public TelemetryRecorder(ITelemetryStore store, IMessageBus messageBus)
            : this(store)
        {
            ArgumentNullException.ThrowIfNull(messageBus);
            _messageBus = messageBus;
            _messageBus.Subscribe("TelemetryRecorded", OnTelemetryRecorded);
        }

        /// <summary>Adds a device to record. Throws if the room ID is blank, the device has no telemetry mapping, or its ID was already added.</summary>
        public void Add(string roomId, IDevice device)
        {
            ArgumentNullException.ThrowIfNull(device);
            Read(roomId, device); // Checks the room ID and device now, rather than on every Record.
            lock (_lock)
            {
                if (_devices.Exists(added => added.Device.Id == device.Id))
                    throw new ArgumentException($"Device {device.Id} has already been added.", nameof(device));
                _devices.Add((roomId, device));
            }
        }

        /// <summary>Reads every added device, then saves all the readings. Returns how many readings were saved.</summary>
        public int Record()
        {
            var readings = new List<TelemetryData>();
            lock (_lock)
            {
                foreach (var (roomId, device) in _devices) readings.AddRange(Read(roomId, device));
            }
            foreach (TelemetryData reading in readings) _store.Save(reading);
            return readings.Count;
        }

        public void Dispose() => _messageBus?.Unsubscribe("TelemetryRecorded", OnTelemetryRecorded);

        private void OnTelemetryRecorded(object data)
        {
            if (data is not TelemetryData reading)
                throw new ArgumentException("TelemetryRecorded events must contain a TelemetryData payload.", nameof(data));

            _store.Save(reading);
        }

        private static IReadOnlyList<TelemetryData> Read(string roomId, IDevice device) => device switch
        {
            ISensor sensor => SensorTelemetry.Read(sensor, roomId),
            IActuator actuator => ActuatorTelemetry.Read(actuator, roomId),
            _ => throw new NotSupportedException($"No telemetry mapping for {device.GetType().Name}.")
        };
    }
}

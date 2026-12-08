using System;
using ColdStorage.Framework;
using ColdStorage.Storage; // Teammate's SqliteEventStore
using Scada.Core.Message;

namespace ColdStorage.Devices
{
    public class UPS : IActuator
    {
        public string Id { get; private set; }
        public string Name { get; private set; }
        public bool IsActive { get; private set; }
        public double BatteryLevel { get; private set; }

        private readonly IMessageBus? _messageBus;
        private readonly IEventStore? _eventStore;

        public UPS(string id, string name, IMessageBus? bus = null, IEventStore? eventStore = null)
        {
            Id = id;
            Name = name;
            BatteryLevel = 100.0;
            _messageBus = bus;
            _eventStore = eventStore;
        }

        public void Start()
        {
            IsActive = true;
            _messageBus?.Publish("UPSActivated", new { UPSId = Id, Battery = BatteryLevel });

            _eventStore?.Save(new EventRecord
            {
                EventType = "UPSActivated",
                Source = "UPS",
                Details = $"UPS {Id} activated at {BatteryLevel}% battery",
                Timestamp = DateTime.UtcNow
            });
        }

        public void Stop()
        {
            IsActive = false;
            _messageBus?.Publish("UPSDeactivated", new { UPSId = Id });

            _eventStore?.Save(new EventRecord
            {
                EventType = "UPSDeactivated",
                Source = "UPS",
                Details = $"UPS {Id} deactivated",
                Timestamp = DateTime.UtcNow
            });
        }
    }
}
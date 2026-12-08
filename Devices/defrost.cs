using System;
using ColdStorage.Framework;
using ColdStorage.Storage; // Teammate's SqliteEventStore
using Scada.Core.Message;

namespace ColdStorage.Devices
{
    public class Defrost : IActuator
    {
        public string Id { get; private set; }
        public string Name { get; private set; }
        public bool IsActive { get; private set; }

        private readonly IMessageBus? _messageBus;
        private readonly IEventStore? _eventStore;

        public Defrost(string id, string name, IMessageBus? bus = null, IEventStore? eventStore = null)
        {
            Id = id;
            Name = name;
            _messageBus = bus;
            _eventStore = eventStore;
        }

        public void Start()
        {
            IsActive = true;
            _messageBus?.Publish("DefrostStarted", new { DefrostId = Id });

            _eventStore?.Save(new EventRecord
            {
                EventType = "DefrostStarted",
                Source = "Defrost",
                Details = $"Defrost {Id} started",
                Timestamp = DateTime.UtcNow
            });
        }

        public void Stop()
        {
            IsActive = false;
            _messageBus?.Publish("DefrostStopped", new { DefrostId = Id });

            _eventStore?.Save(new EventRecord
            {
                EventType = "DefrostStopped",
                Source = "Defrost",
                Details = $"Defrost {Id} stopped",
                Timestamp = DateTime.UtcNow
            });
        }
    }
}
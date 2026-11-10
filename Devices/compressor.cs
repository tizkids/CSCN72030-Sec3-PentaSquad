using System;
using ColdStorage.Framework;
using Scada.Core.Message;

namespace ColdStorage.Devices
{
    public class Compressor : IActuator
    {
        public string Id { get; private set; }
        public string Name { get; private set; }
        public bool IsActive { get; private set; }

        // Optional: The Message Bus to send events when it turns on/off
        private readonly IMessageBus? _messageBus;

        public Compressor(string id, string name, IMessageBus? messageBus = null)
        {
            Id = id;
            Name = name;
            IsActive = false;
            _messageBus = messageBus;
        }

        public void Start()
        {
            if (IsActive) return; // Already running

            IsActive = true;
            Console.WriteLine($"[{Name}] Compressor STARTED. Cooling room...");

            // Publish event to the system
            _messageBus?.Publish("CompressorStarted", new { CompressorId = Id, ZoneId = "Unknown" });
        }

        public void Stop()
        {
            if (!IsActive) return; // Already stopped

            IsActive = false;
            Console.WriteLine($"[{Name}] Compressor STOPPED.");

            // Publish event to the system
            _messageBus?.Publish("CompressorStopped", new { CompressorId = Id });
        }
    }
}
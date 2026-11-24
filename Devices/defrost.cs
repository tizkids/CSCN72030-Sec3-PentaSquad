using ColdStorage.Framework;
using Scada.Core.Message;

namespace ColdStorage.Devices
{
    public class Defrost : IActuator
    {
        public string Id { get; private set; }
        public string Name { get; private set; }
        public bool IsActive { get; private set; }

        private readonly IMessageBus? _messageBus;

        public Defrost(string id, string name, IMessageBus? bus = null)
        {
            Id = id;
            Name = name;
            _messageBus = bus;
        }

        public void Start()
        {
            IsActive = true;
            _messageBus?.Publish("DefrostStarted", new { DefrostId = Id });
        }

        public void Stop()
        {
            IsActive = false;
            _messageBus?.Publish("DefrostStopped", new { DefrostId = Id });
        }
    }
}
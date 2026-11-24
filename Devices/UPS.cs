using ColdStorage.Framework;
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

        public UPS(string id, string name, IMessageBus? bus = null)
        {
            Id = id;
            Name = name;
            BatteryLevel = 100.0;
            _messageBus = bus;
        }

        public void Start()
        {
            IsActive = true;
            _messageBus?.Publish("UPSActivated", new { UPSId = Id, Battery = BatteryLevel });
        }

        public void Stop()
        {
            IsActive = false;
            _messageBus?.Publish("UPSDeactivated", new { UPSId = Id });
        }
    }
}
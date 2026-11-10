using System.Collections.Generic;
using System.Linq;
using Scada.Core.Message; // <-- Your teammate's namespace

namespace ColdStorage.Framework
{
    public interface IDevice
    {
        string Id { get; }
        string Name { get; }
    }

    public interface ISensor : IDevice
    {
        double CurrentValue { get; }
        void Update();
    }

    public interface IActuator : IDevice
    {
        bool IsActive { get; }
        void Start();
        void Stop();
    }
}

namespace ColdStorage.Zones
{
    using ColdStorage.Framework;

    public abstract class Zone
    {
        public string ZoneId { get; private set; }
        public string Name { get; private set; }
        public double Setpoint { get; set; }

        private readonly List<IDevice> _devices = new();
        private readonly IMessageBus? _messageBus;

        // Constructor 1: Without Bus
        protected Zone(string id, string name, double setpoint)
        {
            ZoneId = id;
            Name = name;
            Setpoint = setpoint;
        }

        // Constructor 2: With Bus
        protected Zone(string id, string name, double setpoint, IMessageBus messageBus)
        {
            ZoneId = id;
            Name = name;
            Setpoint = setpoint;
            _messageBus = messageBus;
        }

        public void AddDevice(IDevice device)
        {
            _devices.Add(device);
            _messageBus?.Publish("DeviceAdded", new { ZoneId = ZoneId, DeviceId = device.Id });
        }

        public List<ISensor> GetSensors() => _devices.OfType<ISensor>().ToList();
        public List<IActuator> GetActuators() => _devices.OfType<IActuator>().ToList();
    }
}
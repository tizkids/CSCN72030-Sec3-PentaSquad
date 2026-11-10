using System.Collections.Generic;
using System.Linq;
using ColdStorage.Framework;

namespace ColdStorage.Zones
{
	public abstract class Zone
	{
		public string ZoneId { get; private set; }
		public string Name { get; private set; }
		public double Setpoint { get; set; }

		// Holds any device that implements IDevice
		private readonly List<IDevice> _devices = new();

		protected Zone(string id, string name, double setpoint)
		{
			ZoneId = id;
			Name = name;
			Setpoint = setpoint;
		}

		public void AddDevice(IDevice device)
		{
			_devices.Add(device);
		}

		public List<ISensor> GetSensors()
		{
			return _devices.OfType<ISensor>().ToList();
		}

		public List<IActuator> GetActuators()
		{
			return _devices.OfType<IActuator>().ToList();
		}
	}
}
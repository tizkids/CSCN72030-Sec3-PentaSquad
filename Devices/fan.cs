using System;
using ColdStorage.Framework;
using Scada.Core.Message;

namespace ColdStorage.Devices
{
	public class Fan : IActuator
	{
		public string Id { get; private set; }
		public string Name { get; private set; }
		public bool IsActive { get; private set; }

		// Optional: Connect to the Message Bus
		private readonly IMessageBus? _messageBus;

		public Fan(string id, string name, IMessageBus? messageBus = null)
		{
			Id = id;
			Name = name;
			IsActive = false;
			_messageBus = messageBus;
		}

		public void Start()
		{
			if (IsActive) return;

			IsActive = true;
			Console.WriteLine($"[{Name}] Fan is now running. Circulating air...");

			// Publish event to the system
			_messageBus?.Publish("FanStarted", new { FanId = Id });
		}

		public void Stop()
		{
			if (!IsActive) return;

			IsActive = false;
			Console.WriteLine($"[{Name}] Fan stopped.");

			// Publish event to the system
			_messageBus?.Publish("FanStopped", new { FanId = Id });
		}
	}
}
using System;
using ColdStorage.Framework;
using ColdStorage.Sensors;
using Scada.Core.Message;

namespace ColdStorage.Devices
{
    public class DoorLock : IActuator
    {
        private readonly DoorSensor _door;
        private readonly IMessageBus? _messageBus;

        public DoorLock(string id, string name, DoorSensor door, IMessageBus? messageBus = null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(id);
            ArgumentException.ThrowIfNullOrWhiteSpace(name);
            ArgumentNullException.ThrowIfNull(door);
            Id = id;
            Name = name;
            _door = door;
            _messageBus = messageBus;
            _door.ReadingChanged += OnDoorReadingChanged;
            _messageBus?.Subscribe("DoorCloseRequested", OnDoorCloseRequested);
        }

        public string Id { get; }
        public string Name { get; }
        public bool IsLocked { get; private set; }
        public bool IsActive => IsLocked;

        public event EventHandler? Locked;
        public event EventHandler? Unlocked;
        public event EventHandler? ForcedOpen;

        public bool Lock()
        {
            if (IsLocked) return true;

            bool doorIsOpen = _door.State == DoorState.Open;
            if (doorIsOpen)
            {
                _messageBus?.Publish("DoorLockFailed", this);
                return false;
            }

            IsLocked = true;
            _messageBus?.Publish("DoorLocked", this);
            Locked?.Invoke(this, EventArgs.Empty);
            return true;
        }

        public void Unlock()
        {
            if (!IsLocked) return;

            IsLocked = false;
            _messageBus?.Publish("DoorUnlocked", this);
            Unlocked?.Invoke(this, EventArgs.Empty);
        }

        public void Start() => Lock();

        public void Stop() => Unlock();

        // Closes this lock's own door when its sensor asks after 5 minutes open (US-3). It doesn't lock it.
        private void OnDoorCloseRequested(object data)
        {
            if (ReferenceEquals(data, _door)) _door.SetReading(DoorState.Closed);
        }

        private void OnDoorReadingChanged(object? sender, EventArgs e)
        {
            bool doorWasForced = IsLocked && _door.State == DoorState.Open;
            if (!doorWasForced) return;

            IsLocked = false;
            _messageBus?.Publish("DoorForcedOpen", this);
            ForcedOpen?.Invoke(this, EventArgs.Empty);
        }
    }
}

using System;
using ColdStorage.Framework;

namespace ColdStorage.Devices
{
    /// <summary>Shared identity and idempotent on/off control for actuators.</summary>
    public abstract class Actuator : global::Device, IActuator
    {
        protected Actuator(string id, string name)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(id);
            ArgumentException.ThrowIfNullOrWhiteSpace(name);
            Id = id;
            Name = name;
        }
        public string Id { get; }
        public string Name { get; }
        public bool IsActive { get; private set; }
        public void Start()
        {
            if (IsActive) return;
            OnStart();
            IsActive = true;
        }
        public void Stop()
        {
            if (!IsActive) return;
            OnStop();
            IsActive = false;
        }
        // Failed operations leave the last successful state unchanged.
        protected abstract void OnStart();
        protected abstract void OnStop();
    }
}

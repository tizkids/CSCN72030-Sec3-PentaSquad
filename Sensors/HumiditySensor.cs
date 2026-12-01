using System;
using System.Collections.Generic;
using ColdStorage.Framework;
using Scada.Core.Message;

namespace ColdStorage.Sensors
{
    /// <summary>Manual or looping simulated relative humidity, from 0 to 100 percent.</summary>
    public class HumiditySensor : global::Sensor, ISensor
    {
        private readonly LoopingReadings? _playback;
        private readonly IMessageBus? _messageBus;
        private bool _alarmRaised;

        /// <summary>Copies a nonempty sequence; the first sample is evaluated immediately.</summary>
        /// <remarks>Each Update advances and wraps. A null critical limit disables alarms.</remarks>
        public HumiditySensor(string id, string name, IEnumerable<double> readings,
            double? criticalLimit = null, IMessageBus? messageBus = null)
            : this(id, name, new LoopingReadings(readings, Validate), criticalLimit, messageBus) { }

        private HumiditySensor(string id, string name, LoopingReadings playback,
            double? criticalLimit, IMessageBus? messageBus)
            : this(id, name, playback.InitialValue, criticalLimit, messageBus)
        {
            _playback = playback;
        }

        /// <summary>Creates a manual sensor and evaluates its initial reading for an alarm.</summary>
        /// <param name="id">Nonblank sensor identifier.</param>
        /// <param name="name">Nonblank display name.</param>
        /// <param name="initialValue">Initial validated reading in the sensor's unit.</param>
        /// <param name="criticalLimit">Inclusive upper alarm limit; null disables alarms until room limits are agreed.</param>
        /// <param name="messageBus">Optional shared bus. Subscribe before construction to receive an initial alarm.</param>
        public HumiditySensor(string id, string name, double initialValue,
            double? criticalLimit = null, IMessageBus? messageBus = null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(id);
            ArgumentException.ThrowIfNullOrWhiteSpace(name);
            Validate(initialValue);
            if (criticalLimit is double limit) Validate(limit);
            Id = id;
            Name = name;
            CurrentValue = initialValue;
            CriticalLimit = criticalLimit;
            _messageBus = messageBus;
            EvaluateAlarm();
        }

        public string Id { get; }
        public string Name { get; }
        public double CurrentValue { get; private set; }
        public string Unit => "% RH";
        /// <summary>Inclusive upper limit in the same unit as CurrentValue, or null when alarms are disabled.</summary>
        public double? CriticalLimit { get; }
        public event EventHandler? ReadingChanged;

        /// <summary>Validates and evaluates a reading, notifying ReadingChanged only when its value changes.</summary>
        public void SetReading(double value)
        {
            Validate(value);
            bool changed = CurrentValue != value;
            CurrentValue = value;
            EvaluateAlarm();
            if (changed) ReadingChanged?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>Advances playback, or reevaluates the retained manual reading.</summary>
        public void Update()
        {
            if (_playback != null) SetReading(_playback.Next());
            else EvaluateAlarm();
        }

        private void EvaluateAlarm()
        {
            bool breached = CriticalLimit is double limit && CurrentValue >= limit;
            bool publish = breached && !_alarmRaised;
            // Rearm only below the limit; latch before publishing to prevent reentrant duplicates.
            _alarmRaised = breached;
            if (publish) _messageBus?.Publish("HumidityAlarmTriggered", this);
        }

        private static void Validate(double value)
        {
            if (!double.IsFinite(value) || value < 0 || value > 100)
                throw new ArgumentOutOfRangeException(nameof(value), "Relative humidity must be between 0 and 100.");
        }
    }
}

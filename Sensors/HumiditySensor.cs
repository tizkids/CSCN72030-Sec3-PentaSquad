using System;
using ColdStorage.Framework;
using System.Collections.Generic;

namespace ColdStorage.Sensors
{
    /// <summary>Manual or looping simulated relative humidity, from 0 to 100 percent.</summary>
    public class HumiditySensor : global::Sensor, ISensor
    {
        private readonly LoopingReadings? _playback;

        /// <summary>The first sample is initial; each Update advances and wraps.</summary>
        public HumiditySensor(string id, string name, IEnumerable<double> readings)
            : this(id, name, new LoopingReadings(readings, Validate)) { }

        private HumiditySensor(string id, string name, LoopingReadings playback)
            : this(id, name, playback.InitialValue)
        {
            _playback = playback;
        }

        public HumiditySensor(string id, string name, double initialValue)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(id);
            ArgumentException.ThrowIfNullOrWhiteSpace(name);
            Validate(initialValue);
            Id = id;
            Name = name;
            CurrentValue = initialValue;
        }
        public string Id { get; }
        public string Name { get; }
        public double CurrentValue { get; private set; }
        public string Unit => "% RH";
        public event EventHandler? ReadingChanged;
        public void SetReading(double value)
        {
            Validate(value);
            if (CurrentValue == value) return;
            CurrentValue = value;
            ReadingChanged?.Invoke(this, EventArgs.Empty);
        }
        /// <summary>Advances playback, or retains the last reading in manual mode.</summary>
        public void Update()
        {
            if (_playback != null) SetReading(_playback.Next());
        }
        private static void Validate(double value)
        {
            if (!double.IsFinite(value) || value < 0 || value > 100)
                throw new ArgumentOutOfRangeException(nameof(value), "Relative humidity must be between 0 and 100.");
        }
    }
}

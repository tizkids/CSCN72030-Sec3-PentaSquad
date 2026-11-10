using System;
using ColdStorage.Framework;
using System.Collections.Generic;

namespace ColdStorage.Sensors
{
    /// <summary>Manual or looping simulated temperature readings in degrees Celsius.</summary>
    public class TempSensor : global::Sensor, ISensor
    {
        private readonly LoopingReadings? _playback;

        /// <summary>The first sample is initial; each Update advances and wraps.</summary>
        public TempSensor(string id, string name, IEnumerable<double> readings)
            : this(id, name, new LoopingReadings(readings, Validate)) { }

        private TempSensor(string id, string name, LoopingReadings playback)
            : this(id, name, playback.InitialValue)
        {
            _playback = playback;
        }

        public TempSensor(string id, string name, double initialValue)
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
        public string Unit => "°C";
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
            if (!double.IsFinite(value))
                throw new ArgumentOutOfRangeException(nameof(value), "Temperature must be finite.");
        }
    }
}

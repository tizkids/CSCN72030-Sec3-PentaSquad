using System;
using System.Collections.Generic;
using System.Linq;
using ColdStorage.Framework;

namespace ColdStorage.Sensors
{
    /// <summary>Manual or looping simulated GPS and cargo locations.</summary>
    public class GPSSensor : global::Sensor, ISensor
    {
        private readonly GPSLocation[]? _playback;
        private int _index;

        public GPSSensor(string id, string name, GPSLocation initialLocation)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(id);
            ArgumentException.ThrowIfNullOrWhiteSpace(name);
            ArgumentNullException.ThrowIfNull(initialLocation);
            Id = id;
            Name = name;
            CurrentLocation = initialLocation;
        }

        /// <summary>The first sample is initial; each Update advances and wraps.</summary>
        public GPSSensor(string id, string name, IEnumerable<GPSLocation> readings)
            : this(id, name, Snapshot(readings)) { }

        private GPSSensor(string id, string name, GPSLocation[] readings)
            : this(id, name, readings[0])
        {
            _playback = readings;
        }

        public string Id { get; }
        public string Name { get; }
        public GPSLocation CurrentLocation { get; private set; }
        public double Latitude => CurrentLocation.Latitude;
        public double Longitude => CurrentLocation.Longitude;

        /// <summary>GPS has no scalar reading. NaN means not applicable; use CurrentLocation.</summary>
        public double CurrentValue => double.NaN;

        public event EventHandler? ReadingChanged;

        public void SetReading(GPSLocation location)
        {
            ArgumentNullException.ThrowIfNull(location);
            if (CurrentLocation == location) return;
            CurrentLocation = location;
            ReadingChanged?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>Advances playback, or retains the last location in manual mode.</summary>
        public void Update()
        {
            if (_playback == null) return;
            _index = _index == _playback.Length - 1 ? 0 : _index + 1;
            SetReading(_playback[_index]);
        }

        private static GPSLocation[] Snapshot(IEnumerable<GPSLocation> readings)
        {
            ArgumentNullException.ThrowIfNull(readings);
            GPSLocation[] values = readings.ToArray();
            if (values.Length == 0)
                throw new ArgumentException("Simulation requires at least one location.", nameof(readings));
            foreach (GPSLocation location in values) ArgumentNullException.ThrowIfNull(location);
            return values;
        }
    }
}

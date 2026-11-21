using System;
using System.Collections.Generic;
using System.Linq;
using ColdStorage.Framework;

namespace ColdStorage.Sensors
{
    /// <summary>Exposes a GPS position and optional cargo address from manual readings or looping simulation.</summary>
    /// <remarks>Locations use value equality, so an identical reading does not emit ReadingChanged.</remarks>
    public class GPSSensor : global::Sensor, ISensor
    {
        private readonly GPSLocation[]? _playback;
        private int _index;

        /// <summary>Creates a manual sensor that retains its initial location until SetReading is called.</summary>
        /// <param name="id">Nonblank sensor identifier.</param>
        /// <param name="name">Nonblank display name.</param>
        /// <param name="initialLocation">Validated initial position and optional cargo address.</param>
        public GPSSensor(string id, string name, GPSLocation initialLocation)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(id);
            ArgumentException.ThrowIfNullOrWhiteSpace(name);
            ArgumentNullException.ThrowIfNull(initialLocation);
            Id = id;
            Name = name;
            CurrentLocation = initialLocation;
        }

        /// <summary>Copies a nonempty sequence of locations for looping simulation.</summary>
        /// <remarks>The first sample is initial; each Update advances and wraps back to the first sample.</remarks>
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

        /// <summary>Replaces the location and notifies subscribers only when its value changes.</summary>
        /// <remarks>In playback mode this does not move the playback index; the next Update resumes the sequence.</remarks>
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

        // Materialize once to isolate playback from later changes to the source collection.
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

using System;
using System.Collections.Generic;
using ColdStorage.Framework;
using ScadaSystem.Core.Telemetry;

namespace ColdStorage.Sensors
{
    /// <summary>Canonical, case-sensitive SQLite metric names shared by writers and readers.</summary>
    public static class TelemetryMetrics
    {
        public const string Temperature = "temperature"; // Degrees Celsius.
        public const string Humidity = "humidity"; // Relative humidity, percent (0 to 100).
        public const string DoorState = "door_state"; // Closed = 0, open = 1.
        public const string Latitude = "latitude"; // Decimal degrees (-90 to 90).
        public const string Longitude = "longitude"; // Decimal degrees (-180 to 180).
        public const string Power = "power"; // Watts.
        public const string Voltage = "voltage"; // Volts.
        public const string Current = "current"; // Amperes.
        public const string SupplyStatus = "supply_status"; // Available = 0, outage = 1.
    }

    /// <summary>Converts supported sensors' current readings into rows for the update service to save.</summary>
    public static class SensorTelemetry
    {
        /// <summary>Returns one row per measured value, with a shared UTC capture timestamp.</summary>
        /// <param name="sensor">A temperature, humidity, door, GPS, or power sensor.</param>
        /// <param name="roomId">Stable room identifier; use the owning Zone.ZoneId when available.</param>
        /// <remarks>
        /// DeviceId is sensor.Id and RoomId is preserved exactly, including case. The caller owns
        /// stable ID assignment; display names are not substituted for IDs. Metric names come from
        /// TelemetryMetrics and must also be used by database queries. This method neither advances
        /// simulation nor saves data. Repeated calls capture the current state again; this model has
        /// no source-sample timestamp. Call from the same update loop that updates the sensors.
        /// An offline door returns no rows because its state is only a last-known value.
        /// </remarks>
        /// <exception cref="NotSupportedException">The sensor has no defined metric mapping.</exception>
        public static IReadOnlyList<TelemetryData> Read(ISensor sensor, string roomId)
        {
            ArgumentNullException.ThrowIfNull(sensor);
            ArgumentException.ThrowIfNullOrWhiteSpace(sensor.Id);
            ArgumentException.ThrowIfNullOrWhiteSpace(roomId);

            var values = new List<(string Metric, double Value)>();
            switch (sensor)
            {
                case TempSensor temperature:
                    values.Add((TelemetryMetrics.Temperature, temperature.CurrentValue));
                    break;
                case HumiditySensor humidity:
                    values.Add((TelemetryMetrics.Humidity, humidity.CurrentValue));
                    break;
                case DoorSensor door:
                    if (!door.IsConnected) return Array.Empty<TelemetryData>();
                    values.Add((TelemetryMetrics.DoorState, (double)door.State));
                    break;
                case GPSSensor gps:
                    // GPS CurrentValue is NaN. Capture the location once to keep coordinates paired.
                    GPSLocation location = gps.CurrentLocation;
                    values.Add((TelemetryMetrics.Latitude, location.Latitude));
                    values.Add((TelemetryMetrics.Longitude, location.Longitude));
                    break;
                case PowerSensor power:
                    PowerReading reading = power.CurrentReading;
                    values.Add((TelemetryMetrics.Power, reading.Watts));
                    values.Add((TelemetryMetrics.Voltage, reading.Voltage));
                    values.Add((TelemetryMetrics.Current, reading.Current));
                    values.Add((TelemetryMetrics.SupplyStatus, (double)reading.SupplyStatus));
                    break;
                default:
                    // Do not silently invent a metric or store an unsupported sensor's scalar value.
                    throw new NotSupportedException($"No telemetry mapping for {sensor.GetType().Name}.");
            }

            DateTime capturedAt = DateTime.UtcNow;
            var rows = new List<TelemetryData>(values.Count);
            foreach (var (metric, value) in values)
            {
                if (!double.IsFinite(value))
                    throw new InvalidOperationException($"Sensor {sensor.Id} has a non-finite {metric} reading.");
                rows.Add(new TelemetryData
                {
                    DeviceId = sensor.Id,
                    RoomId = roomId,
                    Metric = metric,
                    value = value,
                    Timestamp = capturedAt
                });
            }
            return rows;
        }
    }
}

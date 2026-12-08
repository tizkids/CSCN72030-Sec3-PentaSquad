using System;
using System.Collections.Generic;
using ColdStorage.Framework;
using ScadaSystem.Core.Telemetry;

namespace ColdStorage.Devices
{
    /// <summary>Case-sensitive SQLite metric names for actuators, in the same style as TelemetryMetrics.</summary>
    public static class ActuatorMetrics
    {
        public const string LockState = "lock_state"; // Unlocked = 0, locked = 1.
        public const string CompressorActive = "compressor_active"; // Stopped = 0, running = 1.
        public const string FanActive = "fan_active"; // Off = 0, on = 1.
        public const string DefrostActive = "defrost_active"; // Inactive = 0, active = 1.
    }

    /// <summary>Converts supported actuators' current state into rows for the update service to save.</summary>
    public static class ActuatorTelemetry
    {
        /// <summary>Returns one row per value, with a shared UTC timestamp. Owners add a case for their actuator.</summary>
        /// <param name="actuator">A door lock, compressor, fan or defrost heater.</param>
        /// <param name="roomId">Stable room identifier; use the owning Zone.ZoneId when available.</param>
        /// <exception cref="NotSupportedException">The actuator has no metric mapping yet.</exception>
        public static IReadOnlyList<TelemetryData> Read(IActuator actuator, string roomId)
        {
            ArgumentNullException.ThrowIfNull(actuator);
            ArgumentException.ThrowIfNullOrWhiteSpace(actuator.Id);
            ArgumentException.ThrowIfNullOrWhiteSpace(roomId);

            (string Metric, double Value)[] values = actuator switch
            {
                DoorLock doorLock => [(ActuatorMetrics.LockState, doorLock.IsLocked ? 1.0 : 0.0)],
                Compressor compressor => [(ActuatorMetrics.CompressorActive, compressor.IsActive ? 1.0 : 0.0)],
                Fan fan => [(ActuatorMetrics.FanActive, fan.IsActive ? 1.0 : 0.0)],
                Defrost defrost => [(ActuatorMetrics.DefrostActive, defrost.IsActive ? 1.0 : 0.0)],
                _ => throw new NotSupportedException($"No telemetry mapping for {actuator.GetType().Name}.")
            };

            DateTime capturedAt = DateTime.UtcNow;
            var rows = new List<TelemetryData>(values.Length);
            foreach (var (metric, value) in values)
            {
                rows.Add(new TelemetryData
                {
                    DeviceId = actuator.Id,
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

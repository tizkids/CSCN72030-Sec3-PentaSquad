using System;

namespace ScadaSystem.Core.Telemetry
{
    public class TelemetryData
    {
        public string DeviceId { get; set; }
        public string RoomId { get; set; }
        public string Metric {  get; set; }
        public double value { get; set; }
        public DateTime Timestamp { get; set; } = DateTime.UtcNow;
    }
} 
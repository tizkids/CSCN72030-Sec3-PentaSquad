using System;

namespace ColdStorage.Storage
{
    /// <summary>One logged event, such as an alarm or a door being locked (FR-008, US-13).</summary>
    public class EventRecord
    {
        public string EventType { get; set; } = string.Empty;
        public string Source { get; set; } = string.Empty;
        public string Details { get; set; } = string.Empty;
        public DateTime Timestamp { get; set; } = DateTime.UtcNow;
    }
}

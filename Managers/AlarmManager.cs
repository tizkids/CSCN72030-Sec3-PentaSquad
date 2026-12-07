using System.Linq;
using Scada.Core.Message;

namespace ColdStorage.Managers
{
    public class AlarmItem
    {
        public string AlarmId { get; set; } = Guid.NewGuid().ToString();
        public string Source { get; set; } = string.Empty;
        public object Details { get; set; } = string.Empty;
        public int Severity { get; set; } = 1; // 1: Low, 2: Medium, 3: High
        public DateTime Timestamp { get; set; } = DateTime.UtcNow;

        public bool IsAcknowledged { get; set; } = false;
        public DateTime? AcknowledgedAt { get; set; } = null;
    }
    public class AlarmManager
    {
        private readonly IMessageBus _messageBus;
        private readonly List<AlarmItem> _alarms = new();
        private readonly object _lock = new();
        public AlarmManager(IMessageBus messageBus)
        {
            ArgumentNullException.ThrowIfNull(messageBus);
            _messageBus = messageBus;
            _messageBus.Subscribe("GeneratorFaultAlarm", OnGeneratorFault);
        }

        public AlarmItem Raise(string source, string details, int severity)
        {
            var alarm = new AlarmItem
            {
                Source = source,
                Details = details,
                Severity = severity
            };
            lock (_lock)
            {
                _alarms.Add(alarm);
            }
            // Console.WriteLine($"[AlarmManager] Raising alarm: {alarm.AlarmId}");
            _messageBus.Publish("AlarmRaised", alarm);
            return alarm;
        }
        public bool Acknowledge(string alarmId)
        {
            lock (_lock)
            {
                var alarm = _alarms.FirstOrDefault(a => a.AlarmId == alarmId);
                if (alarm == null || alarm.IsAcknowledged)
                {
                    return false;
                }
                alarm.IsAcknowledged = true;
                alarm.AcknowledgedAt = DateTime.UtcNow;
                  
            }
            _messageBus.Publish("AlarmAcknowledged", alarmId);
            return true; 
        }
        public List<AlarmItem> GetActiveAlarmsBySeverity()
        {
            lock (_lock)
            {
                return _alarms
                    .Where(a => !a.IsAcknowledged)
                    .OrderByDescending(a => a.Severity)
                    .ThenBy(a => a.Timestamp)
                    .ToList();
            }
        }

        private void OnGeneratorFault(object data)
        {
            if (data is string message)
            {
                Raise("Generator", message, 3);
                return;
            }

            string source = ReadStringProperty(data, "GeneratorId") ?? "Generator";
            string details = ReadStringProperty(data, "Message") ?? "Generator fault";
            Raise(source, details, 3);
        }

        private static string? ReadStringProperty(object? data, string propertyName) =>
            data?.GetType().GetProperty(propertyName)?.GetValue(data) as string;
    }
}
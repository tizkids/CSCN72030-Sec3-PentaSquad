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
            _messageBus = messageBus;
            _messageBus.Subscribe("GeneratorFaultAlarm", data => Raise("Generator", data?.ToString() ?? "Generator fault", 3));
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
    }
}
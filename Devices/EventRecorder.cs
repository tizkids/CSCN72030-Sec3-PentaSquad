using System;
using System.Collections.Generic;
using System.Text.Json;
using ColdStorage.Framework;
using ColdStorage.Storage;
using Scada.Core.Message;

namespace ColdStorage.Devices
{
    /// <summary>Saves chosen message bus events to an event store (FR-008, US-13). Dispose it to stop recording.</summary>
    public sealed class EventRecorder : IDisposable
    {
        /// <summary>The events recorded by default, until the team agrees the list (decision 5).</summary>
        public static readonly IReadOnlyList<string> DefaultEvents =
        [
            "AlarmRaised", "AlarmAcknowledged",
            "DoorLocked", "DoorUnlocked", "DoorLockFailed", "DoorForcedOpen",
            "DoorAlarmTriggered", "DoorSensorOffline", "DoorSensorRecovered",
            "PowerAlarmTriggered", "TemperatureAlarmTriggered", "HumidityAlarmTriggered",
            "GeneratorStarted", "GeneratorStopped", "GeneratorFaultAlarm", "GeneratorFaultCleared",
            "LowStockAlarm"
        ];

        private readonly IMessageBus _bus;
        private readonly IEventStore _store;
        private readonly Dictionary<string, Action<object>> _handlers = new();

        public EventRecorder(IMessageBus bus, IEventStore store, IEnumerable<string>? eventTypes = null)
        {
            ArgumentNullException.ThrowIfNull(bus);
            ArgumentNullException.ThrowIfNull(store);
            _bus = bus;
            _store = store;
            foreach (string eventType in eventTypes ?? DefaultEvents)
            {
                if (_handlers.ContainsKey(eventType)) continue;
                Action<object> handler = data => Record(eventType, data);
                _handlers[eventType] = handler;
                _bus.Subscribe(eventType, handler);
            }
        }

        public void Dispose()
        {
            foreach (var (eventType, handler) in _handlers) _bus.Unsubscribe(eventType, handler);
            _handlers.Clear();
        }

        private void Record(string eventType, object data)
        {
            var (source, details) = Describe(data);
            _store.Save(new EventRecord { EventType = eventType, Source = source, Details = details, Timestamp = DateTime.UtcNow });
        }

        // Devices give their ID and name, text is kept as it is, and other objects (such as alarms) are saved as JSON.
        private static (string Source, string Details) Describe(object? data)
        {
            switch (data)
            {
                case null: return ("", "");
                case string text: return ("", text);
                case IDevice device: return (device.Id, device.Name);
            }
            try
            {
                JsonElement json = JsonSerializer.SerializeToElement(data);
                return (FindSource(json), json.GetRawText());
            }
            catch (Exception e) when (e is JsonException or NotSupportedException)
            {
                return ("", data.ToString() ?? "");
            }
        }

        // Uses a "Source" property if there is one, otherwise the first property ending in "Id".
        private static string FindSource(JsonElement json)
        {
            if (json.ValueKind != JsonValueKind.Object) return "";
            if (json.TryGetProperty("Source", out JsonElement source)) return source.ToString();
            foreach (JsonProperty property in json.EnumerateObject())
                if (property.Name.EndsWith("Id", StringComparison.Ordinal)) return property.Value.ToString();
            return "";
        }
    }
}

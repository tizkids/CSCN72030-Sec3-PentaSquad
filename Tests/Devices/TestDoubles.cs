using System;
using System.Collections.Generic;
using System.Linq;
using ColdStorage.Storage;
using ScadaSystem.Core.Telemetry;

/// <summary>Keeps saved readings in a list, so tests can check exactly what was saved.</summary>
internal sealed class MemoryTelemetryStore : ITelemetryStore
{
    public List<TelemetryData> Rows { get; } = new();
    public void Save(TelemetryData reading) => Rows.Add(reading);
    public TelemetryData? GetLatest(string deviceId, string metric) =>
        Rows.LastOrDefault(r => r.DeviceId == deviceId && r.Metric == metric);
    public List<TelemetryData> GetHistory(string deviceId, string metric, DateTime start, DateTime end) =>
        Rows.Where(r => r.DeviceId == deviceId && r.Metric == metric && r.Timestamp >= start && r.Timestamp <= end).ToList();
}

/// <summary>Keeps saved events in a list, so tests can check exactly what was saved.</summary>
internal sealed class MemoryEventStore : IEventStore
{
    public List<EventRecord> Rows { get; } = new();
    public void Save(EventRecord record) => Rows.Add(record);
    public List<EventRecord> GetRecent(int count) => Rows.AsEnumerable().Reverse().Take(count).ToList();
    public List<EventRecord> GetHistory(DateTime start, DateTime end) =>
        Rows.Where(r => r.Timestamp >= start && r.Timestamp <= end).Reverse().ToList();
}

/// <summary>A clock the test moves forward, so a door can be "open for 5 minutes" without waiting.</summary>
internal sealed class TestClock : TimeProvider
{
    private TimeSpan _elapsed;
    public override long TimestampFrequency => TimeSpan.TicksPerSecond;
    public override long GetTimestamp() => _elapsed.Ticks;
    public void Advance(TimeSpan time) => _elapsed += time;
}

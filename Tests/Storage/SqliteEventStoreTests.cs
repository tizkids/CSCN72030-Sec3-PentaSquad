using System;
using System.Linq;
using ColdStorage.Storage;
using ScadaSystem.Core.Telemetry;
using Xunit;

public sealed class SqliteEventStoreTests : IDisposable
{
    private static readonly DateTime Noon = new(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);

    private readonly TempDatabase _database = new();
    private readonly SqliteEventStore _store;

    public SqliteEventStoreTests() => _store = new SqliteEventStore(_database.FilePath);

    public void Dispose() => _database.Dispose();

    [Fact]
    public void EmptyStoreReturnsEmptyLists()
    {
        // US-13: with no events, Event History shows an empty list.
        Assert.Empty(_store.GetRecent(10));
        Assert.Empty(_store.GetHistory(Noon.AddDays(-1), Noon.AddDays(1)));
    }

    [Fact]
    public void SavedEventKeepsEveryField()
    {
        _store.Save(Event("DoorLocked", Noon.AddTicks(1234567)));

        EventRecord saved = Assert.Single(_store.GetRecent(10));

        Assert.Equal("DoorLocked", saved.EventType);
        Assert.Equal("lock-1", saved.Source);
        Assert.Equal("Dock lock", saved.Details);
        Assert.Equal(Noon.AddTicks(1234567), saved.Timestamp);
        Assert.Equal(DateTimeKind.Utc, saved.Timestamp.Kind);
    }

    [Fact]
    public void RecentIsNewestFirstAndLimitedToTheCount()
    {
        _store.Save(Event("A", Noon.AddMinutes(1)));
        _store.Save(Event("B", Noon.AddMinutes(4)));
        _store.Save(Event("C", Noon));
        _store.Save(Event("D", Noon.AddMinutes(3)));
        _store.Save(Event("E", Noon.AddMinutes(2)));

        Assert.Equal(["B", "D", "E"], _store.GetRecent(3).Select(e => e.EventType));
    }

    [Fact]
    public void HistoryIsNewestFirstAndIncludesBothEnds()
    {
        _store.Save(Event("Before", Noon.AddTicks(-1)));
        _store.Save(Event("Start", Noon));
        _store.Save(Event("Middle", Noon.AddMinutes(30)));
        _store.Save(Event("End", Noon.AddHours(1)));
        _store.Save(Event("After", Noon.AddHours(1).AddTicks(1)));

        var history = _store.GetHistory(Noon, Noon.AddHours(1));

        Assert.Equal(["End", "Middle", "Start"], history.Select(e => e.EventType));
    }

    [Fact]
    public void EventsSurviveReopeningAndCanShareAFileWithTelemetry()
    {
        var telemetry = new SqliteTelemetryStore(_database.FilePath);
        _store.Save(Event("DoorLocked", Noon));
        telemetry.Save(new TelemetryData { DeviceId = "lock-1", RoomId = "frozen", Metric = "lock_state", value = 1, Timestamp = Noon });

        var reopenedEvents = new SqliteEventStore(_database.FilePath);
        var reopenedTelemetry = new SqliteTelemetryStore(_database.FilePath);

        Assert.Equal("DoorLocked", Assert.Single(reopenedEvents.GetRecent(10)).EventType);
        Assert.Equal(1, reopenedTelemetry.GetLatest("lock-1", "lock_state")!.value);
    }

    [Fact]
    public void NullEventIsRejected()
    {
        Assert.Throws<ArgumentNullException>(() => _store.Save(null!));
    }

    private static EventRecord Event(string type, DateTime timestamp) => new()
    {
        EventType = type,
        Source = "lock-1",
        Details = "Dock lock",
        Timestamp = timestamp
    };
}

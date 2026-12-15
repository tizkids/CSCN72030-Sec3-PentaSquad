using System;
using System.Linq;
using System.Threading.Tasks;
using ColdStorage.Storage;
using ScadaSystem.Core.Telemetry;
using Xunit;

public sealed class SqliteTelemetryStoreTests : IDisposable
{
    private static readonly DateTime Noon = new(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);

    private readonly TempDatabase _database = new();
    private readonly SqliteTelemetryStore _store;

    public SqliteTelemetryStoreTests() => _store = new SqliteTelemetryStore(_database.FilePath);

    public void Dispose() => _database.Dispose();

    [Fact]
    public void HistoryIsOldestFirstAndIncludesBothEnds()
    {
        _store.Save(Reading(3, Noon.AddHours(2)));
        _store.Save(Reading(1, Noon));
        _store.Save(Reading(2, Noon.AddHours(1)));
        _store.Save(Reading(0, Noon.AddTicks(-1)));
        _store.Save(Reading(4, Noon.AddHours(2).AddTicks(1)));

        var history = _store.GetHistory("temp-1", "temperature", Noon, Noon.AddHours(2));

        Assert.Equal([1.0, 2.0, 3.0], history.Select(reading => reading.value));
    }

    [Fact]
    public void LatestIsTheNewestTimeThenTheLastSaved()
    {
        _store.Save(Reading(1, Noon));
        _store.Save(Reading(2, Noon));
        _store.Save(Reading(3, Noon.AddMinutes(-5)));

        Assert.Equal(2, _store.GetLatest("temp-1", "temperature")!.value);
    }

    [Fact]
    public void ReadingsSurviveReopeningTheFile()
    {
        DateTime preciseTime = Noon.AddTicks(1234567);
        _store.Save(Reading(-18.25, preciseTime));

        TelemetryData? latest = new SqliteTelemetryStore(_database.FilePath).GetLatest("temp-1", "temperature");

        Assert.NotNull(latest);
        Assert.Equal("temp-1", latest.DeviceId);
        Assert.Equal("frozen", latest.RoomId);
        Assert.Equal("temperature", latest.Metric);
        Assert.Equal(-18.25, latest.value);
        Assert.Equal(preciseTime, latest.Timestamp);
        Assert.Equal(DateTimeKind.Utc, latest.Timestamp.Kind);
    }

    [Fact]
    public void QueriesOnlyReturnTheRequestedDeviceAndMetric()
    {
        _store.Save(Reading(-18, Noon));
        _store.Save(Reading(-25, Noon, deviceId: "temp-2"));
        _store.Save(Reading(60, Noon, metric: "humidity"));

        TelemetryData only = Assert.Single(_store.GetHistory("temp-1", "temperature", Noon, Noon));
        Assert.Equal(-18, only.value);
        Assert.Equal(-25, _store.GetLatest("temp-2", "temperature")!.value);
        Assert.Equal(60, _store.GetLatest("temp-1", "humidity")!.value);
    }

    [Fact]
    public void LocalTimesAreStoredAndQueriedAsUtc()
    {
        DateTime localNoon = Noon.ToLocalTime();
        _store.Save(Reading(-18, localNoon));

        TelemetryData saved = Assert.Single(_store.GetHistory("temp-1", "temperature", localNoon, localNoon));

        Assert.Equal(Noon, saved.Timestamp);
        Assert.Equal(DateTimeKind.Utc, saved.Timestamp.Kind);
    }

    [Theory]
    [InlineData("not a number")]
    [InlineData("no device")]
    [InlineData("no room")]
    [InlineData("no metric")]
    public void InvalidReadingsAreRejectedAndNotSaved(string problem)
    {
        TelemetryData reading = Reading(-18, Noon);
        switch (problem)
        {
            case "not a number": reading.value = double.NaN; break;
            case "no device": reading.DeviceId = null!; break;
            case "no room": reading.RoomId = null!; break;
            case "no metric": reading.Metric = null!; break;
        }

        Assert.ThrowsAny<InvalidOperationException>(() => _store.Save(reading));
        Assert.Empty(_store.GetHistory("temp-1", "temperature", Noon, Noon));
    }

    [Fact]
    public void ThreadsCanSaveAtTheSameTime()
    {
        // The dashboard saves from the plant's update thread and the generator's thread at once.
        Parallel.For(0, 40, i => _store.Save(Reading(i, Noon.AddSeconds(i))));

        var history = _store.GetHistory("temp-1", "temperature", Noon, Noon.AddMinutes(1));

        Assert.Equal(Enumerable.Range(0, 40).Select(i => (double)i), history.Select(reading => reading.value));
    }

    [Fact]
    public void StartAfterEndReturnsNothing()
    {
        _store.Save(Reading(-18, Noon));

        Assert.Empty(_store.GetHistory("temp-1", "temperature", Noon.AddHours(1), Noon.AddHours(-1)));
    }

    private static TelemetryData Reading(double value, DateTime timestamp,
        string deviceId = "temp-1", string metric = "temperature") => new()
        {
            DeviceId = deviceId,
            RoomId = "frozen",
            Metric = metric,
            value = value,
            Timestamp = timestamp
        };
}

using System;
using System.Text.Json;
using ColdStorage.Devices;
using ColdStorage.Sensors;
using ColdStorage.Storage;
using Scada.Core.Message;
using Xunit;

public class EventRecorderTests
{
    private readonly MessageBus _bus = new();
    private readonly MemoryEventStore _store = new();

    [Fact]
    public void DeviceEventsAreSavedWithTheDeviceIdAndName()
    {
        using var recorder = new EventRecorder(_bus, _store);
        var doorLock = new DoorLock("lock-1", "Dock lock", new DoorSensor("door-1", "Dock door"), _bus);

        doorLock.Lock();

        EventRecord saved = Assert.Single(_store.Rows);
        Assert.Equal("DoorLocked", saved.EventType);
        Assert.Equal("lock-1", saved.Source);
        Assert.Equal("Dock lock", saved.Details);
        Assert.Equal(DateTimeKind.Utc, saved.Timestamp.Kind);
    }

    [Fact]
    public void TextEventsAreSavedAsTheDetails()
    {
        using var recorder = new EventRecorder(_bus, _store);

        _bus.Publish("LowStockAlarm", "frozen has 0 pallets (minimum 3).");

        EventRecord saved = Assert.Single(_store.Rows);
        Assert.Equal("", saved.Source);
        Assert.Equal("frozen has 0 pallets (minimum 3).", saved.Details);
    }

    [Fact]
    public void ObjectEventsAreSavedAsJsonWithTheirSource()
    {
        using var recorder = new EventRecorder(_bus, _store);

        // Shaped like an AlarmItem: "Source" is used even though "AlarmId" comes first.
        _bus.Publish("AlarmRaised", new { AlarmId = "alarm-1", Source = "frozen-temp", Details = "Too warm", Severity = 3 });
        // Shaped like the generator's events: no "Source", so the first "...Id" property is used.
        _bus.Publish("GeneratorFaultAlarm", new { GeneratorId = "gen-1", Message = "Backup generator ran out of fuel." });

        Assert.Equal(2, _store.Rows.Count);
        Assert.Equal("frozen-temp", _store.Rows[0].Source);
        using (JsonDocument alarm = JsonDocument.Parse(_store.Rows[0].Details))
        {
            Assert.Equal("alarm-1", alarm.RootElement.GetProperty("AlarmId").GetString());
            Assert.Equal(3, alarm.RootElement.GetProperty("Severity").GetInt32());
        }
        Assert.Equal("gen-1", _store.Rows[1].Source);
        using JsonDocument fault = JsonDocument.Parse(_store.Rows[1].Details);
        Assert.Equal("Backup generator ran out of fuel.", fault.RootElement.GetProperty("Message").GetString());
    }

    [Fact]
    public void OnlyListedEventsAreSaved()
    {
        using var recorder = new EventRecorder(_bus, _store, ["DoorLocked"]);

        _bus.Publish("DoorLocked", "listed");
        _bus.Publish("DoorUnlocked", "not listed");
        _bus.Publish("PalletAdded", "not listed");

        Assert.Equal("DoorLocked", Assert.Single(_store.Rows).EventType);
        Assert.DoesNotContain("PalletAdded", EventRecorder.DefaultEvents);
    }

    [Fact]
    public void NothingIsSavedAfterDispose()
    {
        var recorder = new EventRecorder(_bus, _store);
        _bus.Publish("DoorLocked", "before");

        recorder.Dispose();
        _bus.Publish("DoorLocked", "after");

        Assert.Equal("before", Assert.Single(_store.Rows).Details);
    }

    [Fact]
    public void AnEventListedTwiceIsSavedOnce()
    {
        using var recorder = new EventRecorder(_bus, _store, ["DoorLocked", "DoorLocked"]);

        _bus.Publish("DoorLocked", "once");

        Assert.Single(_store.Rows);
    }

    [Fact]
    public void MissingBusOrStoreIsRejected()
    {
        Assert.Throws<ArgumentNullException>(() => new EventRecorder(null!, _store));
        Assert.Throws<ArgumentNullException>(() => new EventRecorder(_bus, null!));
    }
}

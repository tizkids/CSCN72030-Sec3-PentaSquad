using System;
using System.Linq;
using ColdStorage.Devices;
using ColdStorage.Sensors;
using Scada.Core.Message;
using ScadaSystem.Core.Telemetry;
using Xunit;

public class TelemetryRecorderTests
{
    private readonly MemoryTelemetryStore _store = new();

    [Fact]
    public void InvalidDevicesAreRejectedWhenAdded()
    {
        var recorder = new TelemetryRecorder(_store);
        var temperature = new TempSensor("temp-1", "Frozen temperature", -18);
        recorder.Add("frozen", temperature);

        Assert.Throws<NotSupportedException>(() => recorder.Add("frozen", new UPS("ups-1", "Backup UPS")));
        Assert.Throws<ArgumentException>(() => recorder.Add("frozen", temperature));
        Assert.ThrowsAny<ArgumentException>(() => recorder.Add(" ", new TempSensor("temp-2", "Chilled temperature", 2)));
        Assert.Throws<ArgumentNullException>(() => recorder.Add("frozen", null!));

        // Only the valid sensor was added.
        Assert.Equal(1, recorder.Record());
    }

    [Fact]
    public void RecordSavesCurrentReadingsEachTimeAndReturnsTheCount()
    {
        var recorder = new TelemetryRecorder(_store);
        var doorLock = new DoorLock("lock-1", "Dock lock", new DoorSensor("door-1", "Dock door"));
        recorder.Add("frozen", new TempSensor("temp-1", "Frozen temperature", -18));
        recorder.Add("frozen", doorLock);

        Assert.Equal(2, recorder.Record());
        doorLock.Lock();
        Assert.Equal(2, recorder.Record());

        Assert.Equal(4, _store.Rows.Count);
        Assert.Equal([0.0, 1.0], _store.Rows.Where(r => r.Metric == ActuatorMetrics.LockState).Select(r => r.value));
        Assert.All(_store.Rows, row => Assert.Equal("frozen", row.RoomId));
    }

    [Fact]
    public void EmptyRecorderSavesNothing()
    {
        Assert.Equal(0, new TelemetryRecorder(_store).Record());
        Assert.Empty(_store.Rows);
    }

    [Fact]
    public void BusReadingsAreSavedUntilTheRecorderIsDisposed()
    {
        var bus = new MessageBus();
        var recorder = new TelemetryRecorder(_store, bus);

        bus.Publish("TelemetryRecorded", BusReading(5));
        recorder.Dispose();
        bus.Publish("TelemetryRecorded", BusReading(4));

        Assert.Equal(5, Assert.Single(_store.Rows).value);
    }

    [Fact]
    public void WrongBusPayloadIsNotSaved()
    {
        var bus = new MessageBus();
        using var recorder = new TelemetryRecorder(_store, bus);

        // The recorder rejects it; the bus logs the error instead of passing it to the sender.
        bus.Publish("TelemetryRecorded", "not a reading");

        Assert.Empty(_store.Rows);
    }

    private static TelemetryData BusReading(double fuel) => new()
    {
        DeviceId = "gen-1",
        RoomId = "utility",
        Metric = "fuel_percent",
        value = fuel,
        Timestamp = DateTime.UtcNow
    };
}

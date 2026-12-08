using System;
using System.Collections.Generic;
using System.Linq;
using ColdStorage.Devices;
using ColdStorage.Managers;
using ColdStorage.Sensors;
using ColdStorage.Storage;
using Dashboard.Services;
using Scada.Core.Message;
using ScadaSystem.Core.Telemetry;
using Xunit;

public class ColdStoragePlantTests
{
    private sealed class MemoryTelemetryStore : ITelemetryStore
    {
        public List<TelemetryData> Rows { get; } = new();
        public void Save(TelemetryData reading) => Rows.Add(reading);
        public TelemetryData? GetLatest(string deviceId, string metric) =>
            Rows.LastOrDefault(r => r.DeviceId == deviceId && r.Metric == metric);
        public List<TelemetryData> GetHistory(string deviceId, string metric, DateTime start, DateTime end) =>
            Rows.Where(r => r.DeviceId == deviceId && r.Metric == metric && r.Timestamp >= start && r.Timestamp <= end).ToList();
    }

    private sealed class MemoryEventStore : IEventStore
    {
        public List<EventRecord> Rows { get; } = new();
        public void Save(EventRecord record) => Rows.Add(record);
        public List<EventRecord> GetRecent(int count) => Rows.AsEnumerable().Reverse().Take(count).ToList();
        public List<EventRecord> GetHistory(DateTime start, DateTime end) =>
            Rows.Where(r => r.Timestamp >= start && r.Timestamp <= end).Reverse().ToList();
    }

    private readonly MessageBus _bus = new();
    private readonly MemoryTelemetryStore _telemetry = new();
    private readonly MemoryEventStore _events = new();
    private readonly AlarmManager _alarms;
    private readonly ColdStoragePlant _plant;

    public ColdStoragePlantTests()
    {
        _alarms = new AlarmManager(_bus);
        _plant = new ColdStoragePlant(_bus, _telemetry, _events, _alarms, random: new Random(1));
    }

    private RoomUnit Frozen => _plant.FindRoom("frozen")!;

    [Fact]
    public void CreatesThreeRoomsWithLockedDoorsAndRunningFans()
    {
        Assert.Equal(new[] { "frozen", "chilled", "deep-freeze" }, _plant.Rooms.Select(r => r.Settings.Id));
        Assert.All(_plant.Rooms, room =>
        {
            Assert.True(room.DoorLock.IsLocked);
            Assert.True(room.Fan.IsActive);
            Assert.Equal(7, room.Zone.GetSensors().Count + room.Zone.GetActuators().Count);
        });
    }

    [Fact]
    public void TickSavesEveryReadingWithRoomAndDeviceIds()
    {
        _plant.Tick();

        // 3 rooms x 7 devices, plus 4 power readings.
        Assert.Equal(25, _telemetry.Rows.Count);
        TelemetryData temperature = Assert.Single(_telemetry.Rows, r => r.DeviceId == "frozen-temp");
        Assert.Equal("frozen", temperature.RoomId);
        Assert.Equal(TelemetryMetrics.Temperature, temperature.Metric);
        Assert.Contains(_telemetry.Rows, r => r.DeviceId == "chilled-fan" && r.Metric == ActuatorMetrics.FanActive && r.value == 1);
        Assert.Contains(_telemetry.Rows, r => r.RoomId == ColdStoragePlant.FacilityId && r.Metric == TelemetryMetrics.Power);
    }

    [Fact]
    public void TickRaisesChanged()
    {
        int changes = 0;
        _plant.Changed += () => changes++;
        _plant.Tick();
        Assert.Equal(1, changes);
    }

    [Fact]
    public void BoostRunsTheCompressorAndCoolsTheRoom()
    {
        double before = Frozen.Temperature.CurrentValue;

        Assert.Null(_plant.Boost("frozen"));
        _plant.Tick();

        Assert.True(Frozen.Compressor.IsActive);
        Assert.True(Frozen.Temperature.CurrentValue < before - 0.4);
        Assert.Equal(ColdStoragePlant.BoostTicks - 1, Frozen.BoostTicksLeft);
    }

    [Fact]
    public void BoostEndsAfterFiveTicks()
    {
        _plant.Boost("frozen");
        for (int i = 0; i < ColdStoragePlant.BoostTicks; i++) _plant.Tick();
        Assert.False(Frozen.IsBoosting);
    }

    [Fact]
    public void FaultyCompressorCannotBoostAndRaisesAnAlarm()
    {
        _plant.SetCompressorFault("frozen", true);

        string? error = _plant.Boost("frozen");

        Assert.Equal("Cannot boost Frozen: compressor is faulty", error);
        Assert.False(Frozen.Compressor.IsActive);
        Assert.Contains(_alarms.GetActiveAlarmsBySeverity(), a => a.Source == "frozen-compressor" && a.Severity == 3);
    }

    [Fact]
    public void FaultyCompressorLetsTheRoomWarmUp()
    {
        _plant.SetCompressorFault("frozen", true);
        double before = Frozen.Temperature.CurrentValue;
        for (int i = 0; i < 10; i++) _plant.Tick();
        Assert.True(Frozen.Temperature.CurrentValue > before);
        Assert.False(Frozen.Compressor.IsActive);
    }

    [Fact]
    public void ReachingTheCriticalLimitRaisesATemperatureAlarm()
    {
        _plant.SetCompressorFault("frozen", true);
        _plant.SetDefrost("frozen", true);
        for (int i = 0; i < 20 && Frozen.Status != "critical"; i++) _plant.Tick();

        Assert.Equal("critical", Frozen.Status);
        Assert.Contains(_alarms.GetActiveAlarmsBySeverity(), a => a.Source == "frozen-temp");
        Assert.Contains(_events.Rows, e => e.EventType == "TemperatureAlarmTriggered" && e.Source == "frozen-temp");
    }

    [Fact]
    public void CannotLockAnOpenDoor()
    {
        _plant.SetDoorLocked("frozen", false);
        _plant.SetDoorOpen("frozen", true);

        Assert.Equal("Cannot lock Frozen: the door is open", _plant.SetDoorLocked("frozen", true));
        Assert.False(Frozen.DoorLock.IsLocked);
    }

    [Fact]
    public void FanIsOnOrOff()
    {
        _plant.SetFan("frozen", false);
        Assert.False(Frozen.Fan.IsActive);
        _plant.SetFan("frozen", true);
        Assert.True(Frozen.Fan.IsActive);
    }

    [Fact]
    public void PowerOutageStartsTheGeneratorAndRaisesAnAlarm()
    {
        _plant.SetPowerOutage(true);

        Assert.True(_plant.PowerOutage);
        Assert.True(_plant.Generator.IsActive);
        Assert.Contains(_alarms.GetActiveAlarmsBySeverity(), a => a.Source == ColdStoragePlant.PowerSensorId);
    }

    [Fact]
    public void OperatorActionsAreSavedWithAReadableMessage()
    {
        _plant.SetDefrost("chilled", true);

        EventRecord record = Assert.Single(_events.Rows, e => e.EventType == ColdStoragePlant.OperatorActionEvent);
        Assert.Equal("chilled-defrost", record.Source);
        Assert.Equal("Chilled defrost started", ColdStoragePlant.Describe(record));
    }

    [Fact]
    public void DescribeKeepsPlainTextDetails()
    {
        Assert.Equal("Backup generator fault",
            ColdStoragePlant.Describe(new EventRecord { Details = "Backup generator fault" }));
    }

    [Fact]
    public void UsesTheSharedGeneratorAndDoesNotSaveItsReadingsItself()
    {
        var bus = new MessageBus();
        var telemetry = new MemoryTelemetryStore();
        var generator = new Generator("Generator-01", "Backup generator", bus, roomId: "Utility");
        using var plant = new ColdStoragePlant(bus, telemetry, new MemoryEventStore(), new AlarmManager(bus), generator);

        plant.SetPowerOutage(true);

        Assert.Same(generator, plant.Generator);
        Assert.True(generator.IsActive);
        // Generator readings go on the bus for the TelemetryRecorder in Program.cs; the plant does not save them too.
        Assert.DoesNotContain(telemetry.Rows, r => r.DeviceId == "Generator-01");
    }

    [Fact]
    public void UnknownRoomThrows()
    {
        Assert.Throws<ArgumentException>(() => _plant.Boost("nowhere"));
    }

    [Fact]
    public void ActuatorTelemetryMapsCompressorFanAndDefrost()
    {
        var compressor = new Compressor("c", "Compressor");
        var fan = new Fan("f", "Fan");
        var defrost = new Defrost("d", "Defrost");
        compressor.Start();

        Assert.Equal(1, Assert.Single(ActuatorTelemetry.Read(compressor, "room")).value);
        Assert.Equal(ActuatorMetrics.FanActive, Assert.Single(ActuatorTelemetry.Read(fan, "room")).Metric);
        Assert.Equal(0, Assert.Single(ActuatorTelemetry.Read(defrost, "room")).value);
    }
}

using System;
using ColdStorage.Framework;
using ColdStorage.Sensors;
using Scada.Core.Message;
using Xunit;

public class DoorSensorTests
{
    private sealed class Clock : TimeProvider
    {
        private long _ticks;
        public override long TimestampFrequency => TimeSpan.TicksPerSecond;
        public override long GetTimestamp() => _ticks;
        public void Advance(TimeSpan duration) => _ticks += duration.Ticks;
    }

    [Fact]
    public void InitialStateIsClosedAndCompatibleWithExistingContracts()
    {
        var sensor = new DoorSensor("door-1", "Cargo door");
        ISensor contract = sensor;
        Assert.IsAssignableFrom<Sensor>(sensor);
        Assert.Equal("door-1", contract.Id);
        Assert.Equal("Cargo door", contract.Name);
        Assert.Equal(0, contract.CurrentValue);
        Assert.Equal(DoorState.Closed, sensor.State);
        Assert.Equal(TimeSpan.Zero, sensor.OpenDuration);
        Assert.True(sensor.IsConnected);
        Assert.Equal(DoorMonitoringStatus.Normal, sensor.MonitoringStatus);
        Assert.Equal("Green", sensor.MonitoringColor);
    }

    [Fact]
    public void OpeningAndClosingNotifyOnlyOnChangesAndResetDuration()
    {
        var clock = new Clock();
        var sensor = new DoorSensor("d", "Door", clock);
        int changes = 0;
        sensor.ReadingChanged += (sender, _) => { Assert.Same(sensor, sender); changes++; };
        sensor.SetReading(DoorState.Open);
        Assert.Equal(1, sensor.CurrentValue);
        clock.Advance(TimeSpan.FromSeconds(30));
        sensor.SetReading(DoorState.Open);
        Assert.Equal(TimeSpan.FromSeconds(30), sensor.OpenDuration);
        sensor.SetReading(DoorState.Closed);
        clock.Advance(TimeSpan.FromMinutes(10));
        sensor.Update();
        Assert.Equal(0, sensor.CurrentValue);
        Assert.Equal(TimeSpan.Zero, sensor.OpenDuration);
        Assert.Equal(DoorMonitoringStatus.Normal, sensor.MonitoringStatus);
        Assert.Equal(2, changes);
    }

    [Theory]
    [InlineData(59, DoorMonitoringStatus.Normal, "Green")]
    [InlineData(60, DoorMonitoringStatus.Warning, "Yellow")]
    [InlineData(299, DoorMonitoringStatus.Warning, "Yellow")]
    [InlineData(300, DoorMonitoringStatus.Critical, "Red")]
    public void ThresholdsAreInclusive(int seconds, DoorMonitoringStatus expected, string color)
    {
        var clock = new Clock();
        var sensor = new DoorSensor("d", "Door", clock);
        sensor.SetReading(DoorState.Open);
        clock.Advance(TimeSpan.FromSeconds(seconds));
        sensor.Update();
        Assert.Equal(expected, sensor.MonitoringStatus);
        Assert.Equal(color, sensor.MonitoringColor);
    }

    [Fact]
    public void CriticalAlarmsAndCloseRequestsOccurOncePerOpenEpisode()
    {
        var clock = new Clock();
        var bus = new MessageBus();
        var sensor = new DoorSensor("d", "Door", clock, bus);
        int alarms = 0, requests = 0, events = 0, statuses = 0;
        bus.Subscribe("DoorAlarmTriggered", data => { Assert.Same(sensor, data); alarms++; });
        bus.Subscribe("DoorCloseRequested", _ => requests++);
        bus.Subscribe("DoorMonitoringStatusChanged", _ => statuses++);
        sensor.AlarmTriggered += (_, _) => events++;
        sensor.SetReading(DoorState.Open);
        clock.Advance(TimeSpan.FromMinutes(5));
        sensor.Update();
        sensor.Update();
        sensor.SetReading(DoorState.Open);
        sensor.SetConnected(false);
        sensor.SetConnected(true);
        Assert.Equal(1, alarms);
        Assert.Equal(1, requests);
        Assert.Equal(1, events);
        Assert.Equal(3, statuses);
        sensor.SetReading(DoorState.Closed);
        sensor.SetReading(DoorState.Open);
        Assert.Equal(TimeSpan.Zero, sensor.OpenDuration);
        Assert.Equal(DoorMonitoringStatus.Normal, sensor.MonitoringStatus);
        clock.Advance(TimeSpan.FromMinutes(5));
        sensor.Update();
        Assert.Equal(2, alarms);
        Assert.Equal(2, requests);
    }

    [Fact]
    public void DisconnectionNotifiesOnceAndSuppressesAlarmsUntilRecovery()
    {
        var clock = new Clock();
        var bus = new MessageBus();
        var sensor = new DoorSensor("d", "Door", clock, bus);
        int offline = 0, recovered = 0, alarms = 0, statuses = 0;
        bus.Subscribe("DoorSensorOffline", _ => offline++);
        bus.Subscribe("DoorSensorRecovered", _ => recovered++);
        sensor.AlarmTriggered += (_, _) => alarms++;
        sensor.MonitoringStatusChanged += (_, _) => statuses++;
        sensor.SetReading(DoorState.Open);
        clock.Advance(TimeSpan.FromMinutes(1));
        sensor.Update();
        sensor.SetConnected(false);
        sensor.SetConnected(false);
        clock.Advance(TimeSpan.FromMinutes(4));
        sensor.Update();
        Assert.Equal(DoorMonitoringStatus.Offline, sensor.MonitoringStatus);
        Assert.Equal("Gray", sensor.MonitoringColor);
        Assert.Equal(0, alarms);
        Assert.Equal(1, offline);
        Assert.Throws<InvalidOperationException>(() => sensor.SetReading(DoorState.Closed));
        sensor.SetConnected(true);
        sensor.SetConnected(true);
        Assert.Equal(DoorMonitoringStatus.Critical, sensor.MonitoringStatus);
        Assert.Equal(TimeSpan.FromMinutes(5), sensor.OpenDuration);
        Assert.Equal(1, alarms);
        Assert.Equal(1, recovered);
        Assert.Equal(3, statuses);
    }

    [Fact]
    public void ClosedSensorRecoversToNormalWithoutAlarm()
    {
        var sensor = new DoorSensor("d", "Door");
        sensor.AlarmTriggered += (_, _) => Assert.Fail("Closed door must not alarm.");
        sensor.SetConnected(false);
        sensor.Update();
        sensor.SetConnected(true);
        Assert.Equal(DoorMonitoringStatus.Normal, sensor.MonitoringStatus);
    }

    [Theory]
    [InlineData(null, "Door")]
    [InlineData("", "Door")]
    [InlineData(" ", "Door")]
    [InlineData("d", null)]
    [InlineData("d", "")]
    [InlineData("d", " ")]
    public void IdentityMustNotBeBlank(string? id, string? name)
    {
        Assert.ThrowsAny<ArgumentException>(() => new DoorSensor(id!, name!));
    }

    [Fact]
    public void InvalidStateLeavesReadingAndDurationUnchanged()
    {
        var sensor = new DoorSensor("d", "Door");
        Assert.Throws<ArgumentOutOfRangeException>(() => sensor.SetReading((DoorState)2));
        Assert.Equal(DoorState.Closed, sensor.State);
        Assert.Equal(TimeSpan.Zero, sensor.OpenDuration);
    }
}

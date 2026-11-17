using System;
using ColdStorage.Framework;
using ColdStorage.Sensors;
using Scada.Core.Message;
using Xunit;

public class PowerSensorTests
{
    private static PowerReading Reading(double watts = 100, double voltage = 240, double current = 1,
        PowerSupplyStatus supply = PowerSupplyStatus.Available) => new(watts, voltage, current, supply);

    [Fact]
    public void InitialStateImplementsExistingContractsAndUsesWatts()
    {
        var sensor = new PowerSensor("p", "Power", 1000, Reading());
        ISensor contract = sensor;
        Assert.IsAssignableFrom<Sensor>(sensor);
        Assert.Equal("p", contract.Id);
        Assert.Equal("Power", contract.Name);
        Assert.Equal(100, contract.CurrentValue);
        Assert.Equal("W", sensor.Unit);
        Assert.Equal(240, sensor.Voltage);
        Assert.Equal(1, sensor.Current);
        Assert.Equal(1000, sensor.PeakPower);
        Assert.Equal(PowerMonitoringStatus.Normal, sensor.MonitoringStatus);
        Assert.Equal("Green", sensor.MonitoringColor);
        sensor.Update();
        Assert.Equal(100, sensor.CurrentValue);
    }

    [Theory]
    [InlineData(0, PowerMonitoringStatus.Normal)]
    [InlineData(899.99, PowerMonitoringStatus.Normal)]
    [InlineData(900, PowerMonitoringStatus.Normal)]
    [InlineData(900.01, PowerMonitoringStatus.Warning)]
    [InlineData(1000, PowerMonitoringStatus.Warning)]
    [InlineData(5000, PowerMonitoringStatus.Warning)]
    public void WarningIsStrictlyAboveNinetyPercentWithoutInventingCriticalThreshold(double watts, PowerMonitoringStatus status)
    {
        var sensor = new PowerSensor("p", "Power", 1000, Reading(watts));
        Assert.Equal(status, sensor.MonitoringStatus);
        Assert.Equal(status == PowerMonitoringStatus.Warning ? "Yellow" : "Green", sensor.MonitoringColor);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void InvalidMeasurementsPreservePreviousReadingAndEmitNoEvents(double invalid)
    {
        var initial = Reading();
        var sensor = new PowerSensor("p", "Power", 1000, initial);
        sensor.ReadingChanged += (_, _) => Assert.Fail("Invalid readings must not notify.");
        Assert.Throws<ArgumentOutOfRangeException>(() => sensor.SetReading(Reading(watts: invalid)));
        Assert.Throws<ArgumentOutOfRangeException>(() => sensor.SetReading(Reading(voltage: invalid)));
        Assert.Throws<ArgumentOutOfRangeException>(() => sensor.SetReading(Reading(current: invalid)));
        Assert.Same(initial, sensor.CurrentReading);
        Assert.Equal(PowerMonitoringStatus.Normal, sensor.MonitoringStatus);
    }

    [Fact]
    public void AllReadingFieldsParticipateInChangeNotifications()
    {
        var sensor = new PowerSensor("p", "Power", 1000, Reading());
        int changes = 0;
        sensor.ReadingChanged += (sender, _) => { Assert.Same(sensor, sender); changes++; };
        sensor.SetReading(Reading());
        Assert.Equal(0, changes);
        sensor.SetReading(Reading(voltage: 230));
        Assert.Equal(230, sensor.Voltage);
        sensor.SetReading(Reading(voltage: 230, current: 2));
        Assert.Equal(2, sensor.Current);
        sensor.SetReading(Reading(200, 230, 2));
        Assert.Equal(200, sensor.CurrentValue);
        sensor.SetReading(Reading(200, 230, 2, PowerSupplyStatus.Outage));
        Assert.Equal(4, changes);
    }

    [Fact]
    public void OutageOverridesWarningAndAlarmsOnceUntilRecovery()
    {
        var bus = new MessageBus();
        var sensor = new PowerSensor("p", "Power", 1000, Reading(), bus);
        int alarms = 0, busAlarms = 0, statuses = 0, busStatuses = 0;
        object? payload = null;
        bus.Subscribe("PowerAlarmTriggered", data => { payload = data; busAlarms++; });
        bus.Subscribe("PowerMonitoringStatusChanged", _ => busStatuses++);
        sensor.AlarmTriggered += (_, _) => alarms++;
        sensor.MonitoringStatusChanged += (_, _) => statuses++;
        sensor.SetReading(Reading(950));
        Assert.Equal(0, alarms);
        sensor.SetReading(Reading(950, supply: PowerSupplyStatus.Outage));
        Assert.Equal(PowerMonitoringStatus.Critical, sensor.MonitoringStatus);
        Assert.Equal("Red", sensor.MonitoringColor);
        sensor.Update();
        sensor.SetReading(Reading(0, 0, 0, PowerSupplyStatus.Outage));
        sensor.Update();
        Assert.Equal(1, alarms);
        Assert.Equal(1, busAlarms);
        Assert.Same(sensor, payload);
        sensor.SetReading(Reading(950));
        Assert.Equal(PowerMonitoringStatus.Warning, sensor.MonitoringStatus);
        sensor.SetReading(Reading(0, 0, 0));
        Assert.Equal(PowerMonitoringStatus.Normal, sensor.MonitoringStatus);
        sensor.SetReading(Reading(0, 0, 0, PowerSupplyStatus.Outage));
        Assert.Equal(2, alarms);
        Assert.Equal(2, busAlarms);
        Assert.Equal(5, statuses);
        Assert.Equal(5, busStatuses);
    }

    [Fact]
    public void InitialOutageIsCriticalAndNotifiesOnFirstUpdateOnly()
    {
        var sensor = new PowerSensor("p", "Power", 1000, Reading(supply: PowerSupplyStatus.Outage));
        int alarms = 0;
        sensor.AlarmTriggered += (_, _) => alarms++;
        Assert.Equal(PowerMonitoringStatus.Critical, sensor.MonitoringStatus);
        sensor.Update();
        sensor.Update();
        Assert.Equal(1, alarms);
    }

    [Fact]
    public void SimulationSnapshotsAdvancesAndWrapsIncludingInitialOutage()
    {
        var outage = Reading(0, 0, 0, PowerSupplyStatus.Outage);
        var normal = Reading();
        var readings = new[] { outage, normal };
        var sensor = new PowerSensor("p", "Power", 1000, readings);
        readings[1] = Reading(950);
        int alarms = 0;
        sensor.AlarmTriggered += (_, _) => alarms++;
        Assert.Same(outage, sensor.CurrentReading);
        sensor.Update();
        Assert.Equal(1, alarms);
        Assert.Same(normal, sensor.CurrentReading);
        sensor.Update();
        Assert.Same(outage, sensor.CurrentReading);
        Assert.Equal(2, alarms);
        sensor.Update();
        Assert.Same(normal, sensor.CurrentReading);
    }

    [Fact]
    public void SingleSamplePlaybackDoesNotRepeatReadingOrAlarmNotifications()
    {
        var sensor = new PowerSensor("p", "Power", 1000, new[] { Reading(supply: PowerSupplyStatus.Outage) });
        int alarms = 0;
        sensor.AlarmTriggered += (_, _) => alarms++;
        sensor.ReadingChanged += (_, _) => Assert.Fail("Same reading must not notify.");
        sensor.Update();
        sensor.Update();
        Assert.Equal(1, alarms);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void PeakPowerMustBeFiniteAndPositive(double peak)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new PowerSensor("p", "Power", peak, Reading()));
    }

    [Theory]
    [InlineData(null, "Power")]
    [InlineData("", "Power")]
    [InlineData(" ", "Power")]
    [InlineData("p", null)]
    [InlineData("p", "")]
    [InlineData("p", " ")]
    public void IdentityMustNotBeBlank(string? id, string? name)
    {
        Assert.ThrowsAny<ArgumentException>(() => new PowerSensor(id!, name!, 1000, Reading()));
    }

    [Fact]
    public void NullReadingsInvalidSupplyAndInvalidSimulationsAreRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Reading(supply: (PowerSupplyStatus)2));
        Assert.Throws<ArgumentNullException>(() => new PowerSensor("p", "Power", 1000, (PowerReading)null!));
        Assert.Throws<ArgumentNullException>(() => new PowerSensor("p", "Power", 1000, (PowerReading[])null!));
        Assert.Throws<ArgumentException>(() => new PowerSensor("p", "Power", 1000, Array.Empty<PowerReading>()));
        Assert.Throws<ArgumentNullException>(() => new PowerSensor("p", "Power", 1000, new[] { Reading(), null! }));
        var initial = Reading();
        var sensor = new PowerSensor("p", "Power", 1000, initial);
        Assert.Throws<ArgumentNullException>(() => sensor.SetReading(null!));
        Assert.Same(initial, sensor.CurrentReading);
    }
}

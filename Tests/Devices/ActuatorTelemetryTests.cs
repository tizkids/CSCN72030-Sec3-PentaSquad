using System;
using ColdStorage.Devices;
using ColdStorage.Framework;
using ColdStorage.Sensors;
using ScadaSystem.Core.Telemetry;
using Xunit;

public class ActuatorTelemetryTests
{
    [Theory]
    [InlineData(true, 1.0)]
    [InlineData(false, 0.0)]
    public void DoorLockReportsItsLockState(bool locked, double expected)
    {
        var doorLock = new DoorLock("lock-1", "Dock lock", new DoorSensor("door-1", "Dock door"));
        if (locked) doorLock.Lock();

        TelemetryData reading = Assert.Single(ActuatorTelemetry.Read(doorLock, "frozen"));

        Assert.Equal("lock-1", reading.DeviceId);
        Assert.Equal("frozen", reading.RoomId);
        Assert.Equal(ActuatorMetrics.LockState, reading.Metric);
        Assert.Equal(expected, reading.value);
        Assert.Equal(DateTimeKind.Utc, reading.Timestamp.Kind);
    }

    [Theory]
    [InlineData("UPS")]
    [InlineData("Generator")]
    public void ActuatorsWithoutAMappingAreRejected(string kind)
    {
        IActuator actuator = kind == "UPS"
            ? new UPS("ups-1", "Backup UPS")
            : new Generator("gen-1", "Backup generator");

        var error = Assert.Throws<NotSupportedException>(() => ActuatorTelemetry.Read(actuator, "frozen"));

        Assert.Contains(actuator.GetType().Name, error.Message);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public void BlankRoomIsRejected(string? roomId)
    {
        var doorLock = new DoorLock("lock-1", "Dock lock", new DoorSensor("door-1", "Dock door"));

        Assert.ThrowsAny<ArgumentException>(() => ActuatorTelemetry.Read(doorLock, roomId!));
    }

    [Fact]
    public void MissingActuatorIsRejected()
    {
        Assert.Throws<ArgumentNullException>(() => ActuatorTelemetry.Read(null!, "frozen"));
    }
}

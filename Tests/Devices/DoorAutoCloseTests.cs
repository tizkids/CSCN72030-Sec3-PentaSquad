using System;
using ColdStorage.Devices;
using ColdStorage.Sensors;
using Scada.Core.Message;
using Xunit;

/// <summary>K2 (US-3): a door left open for 5 minutes is closed by its own lock.</summary>
public class DoorAutoCloseTests
{
    private readonly MessageBus _bus = new();
    private readonly TestClock _clock = new();

    [Fact]
    public void DoorClosesAfterFiveMinutesOpenAndStaysUnlocked()
    {
        var door = new DoorSensor("door-1", "Dock door", _clock, _bus);
        var doorLock = new DoorLock("lock-1", "Dock lock", door, _bus);
        door.SetReading(DoorState.Open);

        _clock.Advance(TimeSpan.FromMinutes(5) - TimeSpan.FromSeconds(1));
        door.Update();
        Assert.Equal(DoorState.Open, door.State);

        _clock.Advance(TimeSpan.FromSeconds(1));
        door.Update();
        Assert.Equal(DoorState.Closed, door.State);
        Assert.Equal(DoorMonitoringStatus.Normal, door.MonitoringStatus);
        Assert.False(doorLock.IsLocked);
    }

    [Fact]
    public void OnlyItsOwnDoorIsClosed()
    {
        var dockDoor = new DoorSensor("door-1", "Dock door", _clock, _bus);
        var dockLock = new DoorLock("lock-1", "Dock lock", dockDoor, _bus);
        var backDoor = new DoorSensor("door-2", "Back door", _clock, _bus);
        var backLock = new DoorLock("lock-2", "Back lock", backDoor, _bus);

        dockDoor.SetReading(DoorState.Open);
        _clock.Advance(TimeSpan.FromMinutes(2));
        backDoor.SetReading(DoorState.Open);
        _clock.Advance(TimeSpan.FromMinutes(3));
        dockDoor.Update();
        backDoor.Update();

        Assert.Equal(DoorState.Closed, dockDoor.State);
        Assert.Equal(DoorState.Open, backDoor.State);
        Assert.Equal(DoorMonitoringStatus.Warning, backDoor.MonitoringStatus);
    }

    [Fact]
    public void WithoutAMessageBusTheDoorStaysOpen()
    {
        var door = new DoorSensor("door-1", "Dock door", _clock);
        var doorLock = new DoorLock("lock-1", "Dock lock", door);
        door.SetReading(DoorState.Open);

        _clock.Advance(TimeSpan.FromMinutes(6));
        door.Update();

        Assert.Equal(DoorState.Open, door.State);
        Assert.Equal(DoorMonitoringStatus.Critical, door.MonitoringStatus);
        Assert.False(doorLock.IsLocked);
    }
}

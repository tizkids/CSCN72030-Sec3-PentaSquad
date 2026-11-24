using System;
using ColdStorage.Devices;
using ColdStorage.Framework;
using ColdStorage.Sensors;
using Scada.Core.Message;
using Xunit;

public class DoorLockTests
{
    [Fact]
    public void NewLockStartsUnlocked()
    {
        var door = new DoorSensor("door-1", "Cargo door");
        var doorLock = new DoorLock("lock-1", "Cargo lock", door);
        IActuator actuator = doorLock;

        Assert.Equal("lock-1", actuator.Id);
        Assert.Equal("Cargo lock", actuator.Name);
        Assert.False(doorLock.IsLocked);
        Assert.False(actuator.IsActive);
    }

    [Fact]
    public void LockAndUnlockWhenDoorIsClosed()
    {
        var bus = new MessageBus();
        var door = new DoorSensor("door-1", "Cargo door");
        var doorLock = new DoorLock("lock-1", "Cargo lock", door, bus);
        int lockedMessages = 0, unlockedMessages = 0;
        bus.Subscribe("DoorLocked", _ => lockedMessages++);
        bus.Subscribe("DoorUnlocked", _ => unlockedMessages++);

        Assert.True(doorLock.Lock());
        Assert.True(doorLock.Lock());
        Assert.True(doorLock.IsLocked);

        doorLock.Unlock();
        doorLock.Unlock();
        Assert.False(doorLock.IsLocked);

        Assert.Equal(1, lockedMessages);
        Assert.Equal(1, unlockedMessages);
    }

    [Fact]
    public void CannotLockWhileDoorIsOpen()
    {
        var bus = new MessageBus();
        var door = new DoorSensor("door-1", "Cargo door");
        var doorLock = new DoorLock("lock-1", "Cargo lock", door, bus);
        int failedMessages = 0;
        bus.Subscribe("DoorLockFailed", _ => failedMessages++);

        door.SetReading(DoorState.Open);

        Assert.False(doorLock.Lock());
        Assert.False(doorLock.IsLocked);
        Assert.Equal(1, failedMessages);
    }

    [Fact]
    public void StartLocksAndStopUnlocks()
    {
        var door = new DoorSensor("door-1", "Cargo door");
        IActuator doorLock = new DoorLock("lock-1", "Cargo lock", door);

        doorLock.Start();
        Assert.True(doorLock.IsActive);

        doorLock.Stop();
        Assert.False(doorLock.IsActive);
    }

    [Fact]
    public void OpeningLockedDoorRaisesForcedOpen()
    {
        var bus = new MessageBus();
        var door = new DoorSensor("door-1", "Cargo door");
        var doorLock = new DoorLock("lock-1", "Cargo lock", door, bus);
        int forcedMessages = 0, forcedEvents = 0;
        bus.Subscribe("DoorForcedOpen", data => { Assert.Same(doorLock, data); forcedMessages++; });
        doorLock.ForcedOpen += (_, _) => forcedEvents++;

        doorLock.Lock();
        door.SetReading(DoorState.Open);

        Assert.False(doorLock.IsLocked);
        Assert.Equal(1, forcedMessages);
        Assert.Equal(1, forcedEvents);
    }

    [Fact]
    public void OpeningUnlockedDoorIsNotForced()
    {
        var door = new DoorSensor("door-1", "Cargo door");
        var doorLock = new DoorLock("lock-1", "Cargo lock", door);
        doorLock.ForcedOpen += (_, _) => Assert.Fail("An unlocked door was opened normally.");

        door.SetReading(DoorState.Open);
        door.SetReading(DoorState.Closed);

        Assert.True(doorLock.Lock());
    }

    [Theory]
    [InlineData(null, "Lock")]
    [InlineData("", "Lock")]
    [InlineData(" ", "Lock")]
    [InlineData("lock-1", null)]
    [InlineData("lock-1", "")]
    [InlineData("lock-1", " ")]
    public void IdAndNameMustNotBeBlank(string? id, string? name)
    {
        var door = new DoorSensor("door-1", "Cargo door");
        Assert.ThrowsAny<ArgumentException>(() => new DoorLock(id!, name!, door));
    }

    [Fact]
    public void DoorSensorIsRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new DoorLock("lock-1", "Cargo lock", null!));
    }
}

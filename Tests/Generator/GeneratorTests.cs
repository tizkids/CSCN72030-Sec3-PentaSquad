using ColdStorage.Devices;
using Scada.Core.Message;
using Xunit;

public class GeneratorTests
{
    [Fact]
    public void PowerAlarmStartsGenerator()
    {
        var bus = new MessageBus();
        var generator = new Generator("generator-1", "Backup generator", bus);
        int started = 0;
        bus.Subscribe("GeneratorStarted", _ => started++);

        bus.Publish("PowerAlarmTriggered", new object());

        Assert.True(generator.IsActive);
        Assert.Equal(1, started);
    }

    [Fact]
    public void FuelExhaustionStopsGeneratorAndRaisesOneFaultAlarm()
    {
        var bus = new MessageBus();
        var generator = new Generator("generator-1", "Backup generator", bus, initialFuel: 5);
        int stopped = 0;
        int alarms = 0;
        object? alarm = null;
        bus.Subscribe("GeneratorStopped", _ => stopped++);
        bus.Subscribe("GeneratorFaultAlarm", data => { alarms++; alarm = data; });

        generator.Start();
        generator.UpdateTick(1);

        Assert.Equal(0, generator.Fuel);
        Assert.False(generator.IsActive);
        Assert.True(generator.IsFaulty);
        Assert.Equal(1, stopped);
        Assert.Equal(1, alarms);
        Assert.Equal("Backup generator ran out of fuel.", GetMessage(alarm));
    }

    [Fact]
    public void FailedStartRaisesOneFaultAlarmWithoutPublishingStop()
    {
        var bus = new MessageBus();
        var generator = new Generator("generator-1", "Backup generator", bus, initialFuel: 0);
        int stopped = 0;
        int alarms = 0;
        object? alarm = null;
        bus.Subscribe("GeneratorStopped", _ => stopped++);
        bus.Subscribe("GeneratorFaultAlarm", data => { alarms++; alarm = data; });

        generator.Start();

        Assert.False(generator.IsActive);
        Assert.True(generator.IsFaulty);
        Assert.Equal(0, stopped);
        Assert.Equal(1, alarms);
        Assert.Equal("Backup generator failed to start (faulty or 0% fuel).", GetMessage(alarm));
    }

    [Fact]
    public void ManualFaultStopsRunningGeneratorAndRaisesOneAlarm()
    {
        var bus = new MessageBus();
        var generator = new Generator("generator-1", "Backup generator", bus);
        int stopped = 0;
        int alarms = 0;
        object? alarm = null;
        bus.Subscribe("GeneratorStopped", _ => stopped++);
        bus.Subscribe("GeneratorFaultAlarm", data => { alarms++; alarm = data; });

        generator.Start();
        generator.SetFault(true);

        Assert.False(generator.IsActive);
        Assert.True(generator.IsFaulty);
        Assert.Equal(1, stopped);
        Assert.Equal(1, alarms);
        Assert.Equal("Backup generator is marked as faulty.", GetMessage(alarm));
    }

    [Fact]
    public void ClearingFaultKeepsExistingClearEvent()
    {
        var bus = new MessageBus();
        var generator = new Generator("generator-1", "Backup generator", bus);
        int cleared = 0;
        bus.Subscribe("GeneratorFaultCleared", _ => cleared++);

        generator.SetFault(true);
        generator.SetFault(false);

        Assert.False(generator.IsFaulty);
        Assert.Equal(1, cleared);
    }

    private static string? GetMessage(object? payload) =>
        payload?.GetType().GetProperty("Message")?.GetValue(payload) as string;
}

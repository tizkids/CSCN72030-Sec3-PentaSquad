using System;
using System.Collections.Generic;
using ColdStorage.Framework;
using ColdStorage.Sensors;
using Scada.Core.Message;
using Xunit;

public class EnvironmentSensorTests
{
    // Run the same alarm contract against both sensors, using their own units and event names.
    private static double Limit(bool humidity) => humidity ? 85 : -14;
    private static string EventName(bool humidity) => humidity
        ? "HumidityAlarmTriggered" : "TemperatureAlarmTriggered";

    private sealed record Controls(ISensor Sensor, Action<double> SetReading, Action Update);

    private static Controls Create(bool humidity, double initial, double? limit = null, IMessageBus? bus = null)
    {
        if (humidity)
        {
            var sensor = new HumiditySensor("h", "Humidity", initial, limit, bus);
            return new(sensor, sensor.SetReading, sensor.Update);
        }
        var temperature = new TempSensor("t", "Temperature", initial, limit, bus);
        return new(temperature, temperature.SetReading, temperature.Update);
    }

    private static Controls Playback(bool humidity, double[] readings, IMessageBus bus)
    {
        if (humidity)
        {
            var sensor = new HumiditySensor("h", "Humidity", readings, Limit(humidity), bus);
            return new(sensor, sensor.SetReading, sensor.Update);
        }
        var temperature = new TempSensor("t", "Temperature", readings, Limit(humidity), bus);
        return new(temperature, temperature.SetReading, temperature.Update);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void InclusiveLimitPublishesSensorOncePerBreach(bool humidity)
    {
        var bus = new MessageBus();
        var alarms = new List<object>();
        bus.Subscribe(EventName(humidity), alarms.Add);
        double limit = Limit(humidity);
        var controls = Create(humidity, limit - 0.1, limit, bus);
        Assert.Empty(alarms);
        controls.SetReading(limit);
        Assert.Same(controls.Sensor, Assert.Single(alarms));
        controls.SetReading(limit);
        controls.SetReading(limit + 1);
        controls.Update();
        Assert.Single(alarms);
        controls.SetReading(limit - 0.1);
        controls.SetReading(limit);
        Assert.Equal(2, alarms.Count);
        Assert.All(alarms, alarm => Assert.Same(controls.Sensor, alarm));
    }

    [Theory]
    [InlineData(false, 0)]
    [InlineData(false, 1)]
    [InlineData(true, 0)]
    [InlineData(true, 1)]
    public void InitialBreachPublishesImmediatelyAndDoesNotRepeat(bool humidity, double excess)
    {
        var bus = new MessageBus();
        var alarms = new List<object>();
        bus.Subscribe(EventName(humidity), alarms.Add);
        var controls = Create(humidity, Limit(humidity) + excess, Limit(humidity), bus);
        Assert.Same(controls.Sensor, Assert.Single(alarms));
        controls.Update();
        controls.SetReading(Limit(humidity));
        Assert.Single(alarms);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PlaybackIncludesInitialBreachAndRearmsAfterRecovery(bool humidity)
    {
        var bus = new MessageBus();
        var alarms = new List<object>();
        bus.Subscribe(EventName(humidity), alarms.Add);
        double limit = Limit(humidity);
        var controls = Playback(humidity, new[] { limit, limit, limit - 1 }, bus);
        Assert.Single(alarms);
        controls.Update();
        Assert.Single(alarms);
        controls.Update();
        Assert.Equal(limit - 1, controls.Sensor.CurrentValue);
        controls.Update();
        Assert.Equal(2, alarms.Count);
        Assert.All(alarms, alarm => Assert.Same(controls.Sensor, alarm));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ExistingConstructorsRemainUsableWithoutBusOrLimit(bool humidity)
    {
        var bus = new MessageBus();
        var alarms = new List<object>();
        bus.Subscribe(EventName(humidity), alarms.Add);
        var disabled = Create(humidity, Limit(humidity), bus: bus);
        disabled.SetReading(Limit(humidity) + 1);
        disabled.Update();
        Assert.Empty(alarms);
        var noBus = Create(humidity, Limit(humidity), Limit(humidity));
        noBus.SetReading(Limit(humidity) + 1);
        noBus.Update();
        ISensor legacy = humidity
            ? new HumiditySensor("h", "Humidity", new[] { 80.0, 85.0 })
            : new TempSensor("t", "Temperature", new[] { -15.0, -14.0 });
        legacy.Update();
        Assert.Equal(Limit(humidity), legacy.CurrentValue);
    }

    [Theory]
    [InlineData(false, double.NaN)]
    [InlineData(false, double.PositiveInfinity)]
    [InlineData(false, double.NegativeInfinity)]
    [InlineData(true, double.NaN)]
    [InlineData(true, double.PositiveInfinity)]
    [InlineData(true, double.NegativeInfinity)]
    [InlineData(true, -1)]
    [InlineData(true, 101)]
    public void InvalidLimitsAreRejectedForManualAndPlaybackSensors(bool humidity, double invalid)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Create(humidity, Limit(humidity), invalid));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
        {
            if (humidity) new HumiditySensor("h", "Humidity", new[] { 80.0 }, invalid);
            else new TempSensor("t", "Temperature", new[] { -15.0 }, invalid);
        });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void InvalidReadingsPreserveValueAndAlarmLatch(bool humidity)
    {
        var bus = new MessageBus();
        var alarms = new List<object>();
        bus.Subscribe(EventName(humidity), alarms.Add);
        var controls = Create(humidity, Limit(humidity), Limit(humidity), bus);
        Assert.Throws<ArgumentOutOfRangeException>(() => controls.SetReading(double.NaN));
        Assert.Equal(Limit(humidity), controls.Sensor.CurrentValue);
        controls.SetReading(Limit(humidity));
        Assert.Single(alarms);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReentrantEvaluationDoesNotRepeatAlarmAndReadingChangesStayAccurate(bool humidity)
    {
        var bus = new MessageBus();
        var controls = Create(humidity, Limit(humidity) - 1, Limit(humidity), bus);
        int alarms = 0;
        bus.Subscribe(EventName(humidity), _ => { alarms++; controls.Update(); });
        int changes = 0;
        if (controls.Sensor is HumiditySensor h) h.ReadingChanged += (_, _) => changes++;
        else ((TempSensor)controls.Sensor).ReadingChanged += (_, _) => changes++;
        controls.SetReading(Limit(humidity));
        controls.SetReading(Limit(humidity));
        Assert.Equal(1, alarms);
        Assert.Equal(1, changes);
    }
}

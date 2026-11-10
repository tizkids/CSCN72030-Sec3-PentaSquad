using System;
using ColdStorage.Devices;
using ColdStorage.Framework;
using ColdStorage.Sensors;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ColdStorage.Tests;

[TestClass]
public class Sprint1Tests
{
    private sealed class TestActuator : Actuator
    {
        public TestActuator(string id = "a1", string name = "Test") : base(id, name) { }
        public int Starts { get; private set; }
        public int Stops { get; private set; }
        public bool Fail { get; set; }
        protected override void OnStart()
        {
            if (Fail) throw new InvalidOperationException();
            Starts++;
        }
        protected override void OnStop()
        {
            if (Fail) throw new InvalidOperationException();
            Stops++;
        }
    }

    [TestMethod]
    public void ActuatorTransitionsAreIdempotent()
    {
        var actuator = new TestActuator();
        Assert.IsInstanceOfType<Device>(actuator);
        IActuator control = actuator;
        Assert.AreEqual("a1", control.Id);
        Assert.AreEqual("Test", control.Name);
        Assert.IsFalse(control.IsActive);
        control.Stop();
        control.Start();
        control.Start();
        Assert.IsTrue(control.IsActive);
        control.Stop();
        control.Stop();
        Assert.IsFalse(control.IsActive);
        Assert.AreEqual(1, actuator.Starts);
        Assert.AreEqual(1, actuator.Stops);
    }

    [TestMethod]
    public void FailedControlPreservesState()
    {
        var actuator = new TestActuator { Fail = true };
        Assert.ThrowsException<InvalidOperationException>(() => actuator.Start());
        Assert.IsFalse(actuator.IsActive);
        actuator.Fail = false;
        actuator.Start();
        actuator.Fail = true;
        Assert.ThrowsException<InvalidOperationException>(() => actuator.Stop());
        Assert.IsTrue(actuator.IsActive);
    }

    [DataTestMethod]
    [DataRow(-20.0)]
    [DataRow(-16.0)]
    [DataRow(-14.0)]
    [DataRow(0.0)]
    public void TemperatureReadingsNotifyAfterChange(double value)
    {
        var sensor = new TempSensor("t1", "Temperature", 10);
        int events = 0;
        sensor.ReadingChanged += (sender, args) =>
        {
            Assert.AreSame(sensor, sender);
            Assert.AreEqual(value, sensor.CurrentValue);
            events++;
        };
        sensor.SetReading(value);
        sensor.SetReading(value);
        ISensor readable = sensor;
        readable.Update();
        Assert.AreEqual(value, readable.CurrentValue);
        Assert.AreEqual(1, events);
        Assert.AreEqual("°C", sensor.Unit);
        Assert.IsInstanceOfType<Sensor>(sensor);
    }

    [DataTestMethod]
    [DataRow(0.0)]
    [DataRow(65.0)]
    [DataRow(85.0)]
    [DataRow(100.0)]
    public void HumidityReadingsNotifyAfterChange(double value)
    {
        var sensor = new HumiditySensor("h1", "Humidity", 50);
        int events = 0;
        sensor.ReadingChanged += (sender, args) =>
        {
            Assert.AreSame(sensor, sender);
            Assert.AreEqual(value, sensor.CurrentValue);
            events++;
        };
        sensor.SetReading(value);
        sensor.SetReading(value);
        ISensor readable = sensor;
        readable.Update();
        Assert.AreEqual(value, readable.CurrentValue);
        Assert.AreEqual(1, events);
        Assert.AreEqual("% RH", sensor.Unit);
        Assert.IsInstanceOfType<Sensor>(sensor);
    }

    [DataTestMethod]
    [DataRow(double.NaN)]
    [DataRow(double.PositiveInfinity)]
    [DataRow(double.NegativeInfinity)]
    public void TemperatureRejectsNonFiniteValues(double value)
    {
        Assert.ThrowsException<ArgumentOutOfRangeException>(() => new TempSensor("t", "T", value));
        var sensor = new TempSensor("t", "T", -20);
        int events = 0;
        sensor.ReadingChanged += (_, _) => events++;
        Assert.ThrowsException<ArgumentOutOfRangeException>(() => sensor.SetReading(value));
        Assert.AreEqual(-20.0, sensor.CurrentValue);
        Assert.AreEqual(0, events);
    }

    [DataTestMethod]
    [DataRow(double.NaN)]
    [DataRow(double.PositiveInfinity)]
    [DataRow(double.NegativeInfinity)]
    [DataRow(-0.01)]
    [DataRow(100.01)]
    public void HumidityRejectsInvalidValues(double value)
    {
        Assert.ThrowsException<ArgumentOutOfRangeException>(() => new HumiditySensor("h", "H", value));
        var sensor = new HumiditySensor("h", "H", 65);
        int events = 0;
        sensor.ReadingChanged += (_, _) => events++;
        Assert.ThrowsException<ArgumentOutOfRangeException>(() => sensor.SetReading(value));
        Assert.AreEqual(65.0, sensor.CurrentValue);
        Assert.AreEqual(0, events);
    }

    [DataTestMethod]
    [DataRow("")]
    [DataRow("  ")]
    public void DeviceIdentityMustBePresent(string? value)
    {
        Assert.ThrowsException<ArgumentException>(() => new TestActuator(value!, "A"));
        Assert.ThrowsException<ArgumentException>(() => new TestActuator("a", value!));
        Assert.ThrowsException<ArgumentException>(() => new TempSensor(value!, "T", -20));
        Assert.ThrowsException<ArgumentException>(() => new TempSensor("t", value!, -20));
        Assert.ThrowsException<ArgumentException>(() => new HumiditySensor(value!, "H", 65));
        Assert.ThrowsException<ArgumentException>(() => new HumiditySensor("h", value!, 65));
    }

    [TestMethod]
    public void NullIdentityIsRejected()
    {
        Assert.ThrowsException<ArgumentNullException>(() => new TestActuator(null!, "A"));
        Assert.ThrowsException<ArgumentNullException>(() => new TestActuator("a", null!));
        Assert.ThrowsException<ArgumentNullException>(() => new TempSensor(null!, "T", -20));
        Assert.ThrowsException<ArgumentNullException>(() => new TempSensor("t", null!, -20));
        Assert.ThrowsException<ArgumentNullException>(() => new HumiditySensor(null!, "H", 65));
        Assert.ThrowsException<ArgumentNullException>(() => new HumiditySensor("h", null!, 65));
    }

    [TestMethod]
    public void TemperatureSequencePreservesEveryReading()
    {
        var sensor = new TempSensor("t", "Temperature", -20);
        var observed = new System.Collections.Generic.List<double>();
        sensor.ReadingChanged += (_, _) => observed.Add(sensor.CurrentValue);

        sensor.SetReading(-16);
        sensor.Update();
        sensor.SetReading(-14);

        Assert.AreEqual(-14.0, sensor.CurrentValue);
        CollectionAssert.AreEqual(new[] { -16.0, -14.0 }, observed);
    }

    [TestMethod]
    public void HumidityCanRiseAndReturnToInitialReading()
    {
        var sensor = new HumiditySensor("h", "Humidity", 65);
        var observed = new System.Collections.Generic.List<double>();
        sensor.ReadingChanged += (_, _) => observed.Add(sensor.CurrentValue);

        sensor.SetReading(85);
        sensor.Update();
        sensor.SetReading(65);

        Assert.AreEqual(65.0, sensor.CurrentValue);
        CollectionAssert.AreEqual(new[] { 85.0, 65.0 }, observed);
    }

    [TestMethod]
    public void SensorsExposeIdentityThroughExistingInterfaces()
    {
        ISensor temperature = new TempSensor("t", "T", -20);
        ISensor humidity = new HumiditySensor("h", "H", 65);
        Assert.AreEqual("t", temperature.Id);
        Assert.AreEqual("T", temperature.Name);
        Assert.AreEqual("h", humidity.Id);
        Assert.AreEqual("H", humidity.Name);
    }
}

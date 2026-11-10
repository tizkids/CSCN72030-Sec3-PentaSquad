using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using ColdStorage.Framework;
using ColdStorage.Sensors;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ColdStorage.Tests;

[TestClass]
public class PlaybackTests
{
    [TestMethod]
    public void TemperatureLoopsFromFileWithoutDuplicateEvents()
    {
        string path = Path.GetTempFileName();
        try
        {
            File.WriteAllLines(path, new[] { "-20", "-16", "-16", "-14" });
            var sensor = new TempSensor("t", "T", File.ReadLines(path)
                .Select(line => double.Parse(line, CultureInfo.InvariantCulture)));
            File.Delete(path); // Playback owns a snapshot, not an open file.
            Assert.AreEqual(-20.0, sensor.CurrentValue);
            var observed = new List<double>();
            sensor.ReadingChanged += (_, _) => observed.Add(sensor.CurrentValue);
            ISensor pollable = sensor;
            for (int i = 0; i < 8; i++) pollable.Update();
            CollectionAssert.AreEqual(new[] { -16.0, -14.0, -20.0, -16.0, -14.0, -20.0 }, observed);
        }
        finally { File.Delete(path); }
    }

    [TestMethod]
    public void HumidityLoopsAndSnapshotsCallerData()
    {
        var values = new List<double> { 65, 85, 85 };
        var sensor = new HumiditySensor("h", "H", values);
        values[1] = 101;
        Assert.AreEqual(65.0, sensor.CurrentValue);
        var observed = new List<double>();
        sensor.ReadingChanged += (_, _) => observed.Add(sensor.CurrentValue);
        ISensor pollable = sensor;
        for (int i = 0; i < 6; i++) pollable.Update();
        CollectionAssert.AreEqual(new[] { 85.0, 65.0, 85.0, 65.0 }, observed);
    }

    [TestMethod]
    public void SingleSamplePlaybackDoesNotNotify()
    {
        var temperature = new TempSensor("t", "T", new[] { -20.0 });
        var humidity = new HumiditySensor("h", "H", new[] { 65.0 });
        int events = 0;
        temperature.ReadingChanged += (_, _) => events++;
        humidity.ReadingChanged += (_, _) => events++;
        for (int i = 0; i < 3; i++) { temperature.Update(); humidity.Update(); }
        Assert.AreEqual(-20.0, temperature.CurrentValue);
        Assert.AreEqual(65.0, humidity.CurrentValue);
        Assert.AreEqual(0, events);
    }

    [TestMethod]
    public void PlaybackRejectsNullEmptyAndInvalidLaterSamples()
    {
        Assert.ThrowsException<ArgumentNullException>(() => new TempSensor("t", "T", (IEnumerable<double>)null!));
        Assert.ThrowsException<ArgumentNullException>(() => new HumiditySensor("h", "H", (IEnumerable<double>)null!));
        Assert.ThrowsException<ArgumentException>(() => new TempSensor("t", "T", Array.Empty<double>()));
        Assert.ThrowsException<ArgumentException>(() => new HumiditySensor("h", "H", Array.Empty<double>()));
        foreach (double value in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity })
        {
            Assert.ThrowsException<ArgumentOutOfRangeException>(() => new TempSensor("t", "T", new[] { -20.0, value }));
            Assert.ThrowsException<ArgumentOutOfRangeException>(() => new HumiditySensor("h", "H", new[] { 65.0, value }));
        }
        foreach (double value in new[] { -0.01, 100.01 })
            Assert.ThrowsException<ArgumentOutOfRangeException>(() => new HumiditySensor("h", "H", new[] { 65.0, value }));
    }

    [TestMethod]
    public void ManualOverrideDoesNotResetPlaybackPosition()
    {
        var temperature = new TempSensor("t", "T", new[] { -20.0, -16.0, -14.0 });
        var humidity = new HumiditySensor("h", "H", new[] { 65.0, 85.0 });
        temperature.SetReading(-10);
        humidity.SetReading(50);
        temperature.Update();
        humidity.Update();
        Assert.AreEqual(-16.0, temperature.CurrentValue);
        Assert.AreEqual(85.0, humidity.CurrentValue);
    }

    [TestMethod]
    public void HumidityPlaybackIncludesBothPhysicalEndpoints()
    {
        var sensor = new HumiditySensor("h", "H", new[] { 0.0, 100.0 });
        Assert.AreEqual(0.0, sensor.CurrentValue);
        sensor.Update();
        Assert.AreEqual(100.0, sensor.CurrentValue);
        sensor.Update();
        Assert.AreEqual(0.0, sensor.CurrentValue);
    }
}

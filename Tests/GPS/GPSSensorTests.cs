using System;
using ColdStorage.Framework;
using ColdStorage.Sensors;
using Xunit;

public class GPSSensorTests
{
    [Fact]
    public void ManualSensorPreservesLocationAndImplementsExistingContracts()
    {
        var location = new GPSLocation(43.4, -80.5, "Frozen", "A", "12");
        var sensor = new GPSSensor("gps-1", "Cargo GPS", location);
        ISensor contract = sensor;
        Assert.IsAssignableFrom<Sensor>(sensor);
        Assert.Equal("gps-1", contract.Id);
        Assert.Equal("Cargo GPS", contract.Name);
        Assert.True(double.IsNaN(contract.CurrentValue));
        contract.Update();
        Assert.Same(location, sensor.CurrentLocation);
        Assert.Equal(43.4, sensor.Latitude);
        Assert.Equal(-80.5, sensor.Longitude);
    }

    [Theory]
    [InlineData(-90, -180)]
    [InlineData(90, 180)]
    [InlineData(0, 0)]
    public void CoordinateBoundariesAreValid(double latitude, double longitude)
    {
        var location = new GPSLocation(latitude, longitude);
        Assert.Equal(latitude, location.Latitude);
        Assert.Equal(longitude, location.Longitude);
        Assert.Null(location.Zone);
    }

    [Theory]
    [InlineData(-90.1, 0)]
    [InlineData(90.1, 0)]
    [InlineData(0, -180.1)]
    [InlineData(0, 180.1)]
    [InlineData(double.NaN, 0)]
    [InlineData(0, double.NaN)]
    [InlineData(double.PositiveInfinity, 0)]
    [InlineData(double.NegativeInfinity, 0)]
    [InlineData(0, double.PositiveInfinity)]
    [InlineData(0, double.NegativeInfinity)]
    public void InvalidCoordinatesCannotReplaceLastValidLocation(double latitude, double longitude)
    {
        var initial = new GPSLocation(1, 2);
        var sensor = new GPSSensor("gps", "GPS", initial);
        int notifications = 0;
        sensor.ReadingChanged += (_, _) => notifications++;
        Assert.Throws<ArgumentOutOfRangeException>(() => sensor.SetReading(new GPSLocation(latitude, longitude)));
        Assert.Same(initial, sensor.CurrentLocation);
        Assert.Equal(0, notifications);
    }

    [Theory]
    [InlineData("Z", null, null)]
    [InlineData(null, "A", "B")]
    [InlineData("Z", " ", "B")]
    [InlineData("Z", "A", "")]
    public void CargoAddressMustBeComplete(string? zone, string? aisle, string? bin)
    {
        Assert.ThrowsAny<ArgumentException>(() => new GPSLocation(1, 2, zone, aisle, bin));
    }

    [Fact]
    public void EventsFollowCoordinateAndCargoChangesOnly()
    {
        var sensor = new GPSSensor("gps", "GPS", new GPSLocation(1, 2, "Z", "A", "B"));
        int notifications = 0;
        sensor.ReadingChanged += (sender, _) =>
        {
            Assert.Same(sensor, sender);
            notifications++;
        };
        sensor.SetReading(new GPSLocation(1, 2, "Z", "A", "B"));
        Assert.Equal(0, notifications);
        sensor.SetReading(new GPSLocation(1, 2, "Z", "A", "C"));
        Assert.Equal("C", sensor.CurrentLocation.Bin);
        sensor.SetReading(new GPSLocation(3, 4));
        Assert.Equal(2, notifications);
        Assert.Equal(3, sensor.Latitude);
    }

    [Fact]
    public void PlaybackSnapshotsAdvancesAndWrapsAfterManualUpdate()
    {
        var first = new GPSLocation(1, 2);
        var second = new GPSLocation(3, 4);
        var readings = new[] { first, second };
        var sensor = new GPSSensor("gps", "GPS", readings);
        readings[1] = new GPSLocation(5, 6);
        Assert.Equal(first, sensor.CurrentLocation);
        sensor.Update();
        Assert.Equal(second, sensor.CurrentLocation);
        sensor.SetReading(new GPSLocation(7, 8));
        sensor.Update();
        Assert.Equal(first, sensor.CurrentLocation);
        sensor.Update();
        Assert.Equal(second, sensor.CurrentLocation);
    }

    [Fact]
    public void SingleSamplePlaybackDoesNotNotify()
    {
        var sensor = new GPSSensor("gps", "GPS", new[] { new GPSLocation(1, 2) });
        sensor.ReadingChanged += (_, _) => Assert.Fail("Unchanged playback must not notify.");
        sensor.Update();
        sensor.Update();
    }

    [Fact]
    public void InvalidConstructionAndNullUpdatesAreRejected()
    {
        var location = new GPSLocation(1, 2);
        Assert.ThrowsAny<ArgumentException>(() => new GPSSensor(" ", "GPS", location));
        Assert.ThrowsAny<ArgumentException>(() => new GPSSensor("gps", "", location));
        Assert.Throws<ArgumentNullException>(() => new GPSSensor("gps", "GPS", (GPSLocation)null!));
        Assert.Throws<ArgumentNullException>(() => new GPSSensor("gps", "GPS", (GPSLocation[])null!));
        Assert.Throws<ArgumentException>(() => new GPSSensor("gps", "GPS", Array.Empty<GPSLocation>()));
        Assert.Throws<ArgumentNullException>(() => new GPSSensor("gps", "GPS", new[] { location, null! }));
        var sensor = new GPSSensor("gps", "GPS", location);
        Assert.Throws<ArgumentNullException>(() => sensor.SetReading(null!));
        Assert.Same(location, sensor.CurrentLocation);
    }
}

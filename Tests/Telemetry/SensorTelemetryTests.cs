using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ColdStorage.Devices;
using ColdStorage.Framework;
using ColdStorage.Sensors;
using ColdStorage.Storage;
using Microsoft.Data.Sqlite;
using Scada.Core.Message;
using ScadaSystem.Core.Telemetry;
using Xunit;

public class SensorTelemetryTests
{
    public static IEnumerable<object[]> Sensors()
    {
        // Literal metric names deliberately pin the case-sensitive persistence contract.
        yield return new object[] { new TempSensor("Temp-01", "Temperature", -14.1),
            new[] { "temperature" }, new[] { -14.1 } };
        yield return new object[] { new HumiditySensor("Humidity-01", "Humidity", 85),
            new[] { "humidity" }, new[] { 85.0 } };
        yield return new object[] { new DoorSensor("Door-01", "Door"),
            new[] { "door_state" }, new[] { 0.0 } };
        yield return new object[] { new GPSSensor("GPS-01", "GPS", new GPSLocation(43.4, -80.5)),
            new[] { "latitude", "longitude" }, new[] { 43.4, -80.5 } };
        yield return new object[] { new PowerSensor("Power-01", "Power", 1000,
            new PowerReading(240, 120, 2, PowerSupplyStatus.Available)),
            new[] { "power", "voltage", "current", "supply_status" }, new[] { 240.0, 120.0, 2.0, 0.0 } };
    }

    [Theory]
    [MemberData(nameof(Sensors))]
    public void EverySensorReturnsFiniteRowsWithExactIdsMetricsAndUtcTimestamp(
        ISensor sensor, string[] metrics, double[] values)
    {
        DateTime before = DateTime.UtcNow;
        var rows = SensorTelemetry.Read(sensor, "Room-Frozen-01");
        DateTime after = DateTime.UtcNow;
        Assert.Equal(metrics, rows.Select(row => row.Metric));
        Assert.Equal(values, rows.Select(row => row.value));
        Assert.All(rows, row =>
        {
            Assert.Equal(sensor.Id, row.DeviceId);
            Assert.Equal("Room-Frozen-01", row.RoomId);
            Assert.True(double.IsFinite(row.value));
            Assert.Equal(DateTimeKind.Utc, row.Timestamp.Kind);
            Assert.InRange(row.Timestamp, before, after);
            Assert.Equal(rows[0].Timestamp, row.Timestamp);
        });
    }

    [Fact]
    public void OfflineDoorProducesNoRowsUntilReconnected()
    {
        var door = new DoorSensor("door-1", "Door");
        door.SetReading(DoorState.Open);
        Assert.Equal(1, Assert.Single(SensorTelemetry.Read(door, "Frozen")).value);
        door.SetConnected(false);
        Assert.Empty(SensorTelemetry.Read(door, "Frozen"));
        Assert.Equal(DoorState.Open, door.State);
        door.SetConnected(true);
        Assert.Equal(1, Assert.Single(SensorTelemetry.Read(door, "Frozen")).value);
        door.SetReading(DoorState.Closed);
        Assert.Equal(0, Assert.Single(SensorTelemetry.Read(door, "Frozen")).value);
    }

    [Fact]
    public void ReadDoesNotAdvancePlaybackAndRowsDoNotChangeWithSensor()
    {
        var sensor = new GPSSensor("gps", "GPS", new[] { new GPSLocation(1, 2), new GPSLocation(3, 4) });
        var first = SensorTelemetry.Read(sensor, "Frozen");
        var repeated = SensorTelemetry.Read(sensor, "Frozen");
        Assert.Equal(new[] { 1.0, 2.0 }, repeated.Select(row => row.value));
        Assert.True(double.IsNaN(sensor.CurrentValue));
        sensor.Update();
        Assert.Equal(new[] { 3.0, 4.0 }, SensorTelemetry.Read(sensor, "Frozen").Select(row => row.value));
        Assert.Equal(new[] { 1.0, 2.0 }, first.Select(row => row.value));
    }

    [Fact]
    public void OutageIsExplicitEvenWhenElectricalReadingsAreZero()
    {
        var sensor = new PowerSensor("p", "Power", 1000, new PowerReading(0, 0, 0, PowerSupplyStatus.Outage));
        var rows = SensorTelemetry.Read(sensor, "Frozen");
        Assert.Equal(1, rows.Single(row => row.Metric == "supply_status").value);
        Assert.Equal(0, rows.Single(row => row.Metric == "power").value);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public void MissingRoomIdIsRejected(string? roomId)
    {
        Assert.ThrowsAny<ArgumentException>(() => SensorTelemetry.Read(new TempSensor("t", "Temp", -15), roomId!));
    }

    private sealed class UnknownSensor : ISensor
    {
        public string Id { get; init; } = "unknown";
        public string Name => "Unknown";
        public double CurrentValue => double.NaN;
        public void Update() => throw new Exception("Conversion must not update sensors.");
    }

    [Fact]
    public void NullAndUnknownSensorsAreRejectedRatherThanCreatingInvalidRows()
    {
        Assert.Throws<ArgumentNullException>(() => SensorTelemetry.Read(null!, "Frozen"));
        Assert.Throws<NotSupportedException>(() => SensorTelemetry.Read(new UnknownSensor(), "Frozen"));
        Assert.ThrowsAny<ArgumentException>(() => SensorTelemetry.Read(new UnknownSensor { Id = " " }, "Frozen"));
    }

    [Fact]
    public void AllSensorMetricsRoundTripThroughSqliteWithCaseSensitiveNames()
    {
        string path = Path.Combine(Path.GetTempPath(), $"sensor-telemetry-{Guid.NewGuid():N}.db");
        try
        {
            var store = new SqliteTelemetryStore(path);
            foreach (object[] example in Sensors())
            {
                var sensor = (ISensor)example[0];
                foreach (var row in SensorTelemetry.Read(sensor, "Frozen"))
                {
                    store.Save(row);
                    var latest = store.GetLatest(row.DeviceId, row.Metric);
                    Assert.NotNull(latest);
                    Assert.Equal(row.DeviceId, latest.DeviceId);
                    Assert.Equal(row.RoomId, latest.RoomId);
                    Assert.Equal(row.Metric, latest.Metric);
                    Assert.Equal(row.value, latest.value);
                    Assert.Equal(row.Timestamp, latest.Timestamp);
                    Assert.Null(store.GetLatest(row.DeviceId, row.Metric.ToUpperInvariant()));
                    var history = store.GetHistory(row.DeviceId, row.Metric,
                        row.Timestamp.AddSeconds(-1), row.Timestamp.AddSeconds(1));
                    Assert.Equal(row.value, Assert.Single(history).value);
                }
            }
        }
        finally
        {
            // SQLite pools connections; release file handles before deleting this test's database.
            SqliteConnection.ClearAllPools();
            File.Delete(path);
        }
    }

    [Fact]
    public void GeneratorTelemetryBusEventsAreSavedToSqlite()
    {
        string path = Path.Combine(Path.GetTempPath(), $"generator-telemetry-{Guid.NewGuid():N}.db");
        try
        {
            var bus = new MessageBus();
            var store = new SqliteTelemetryStore(path);
            using var recorder = new TelemetryRecorder(store, bus);
            var generator = new Generator("generator-1", "Backup generator", bus, initialFuel: 5, roomId: "Frozen");

            generator.Start();
            generator.UpdateTick(1);

            Assert.Equal(0, store.GetLatest(generator.Id, "fuel_percent")?.value);
            Assert.Equal(1, store.GetLatest(generator.Id, "runtime_hours")?.value);
            Assert.Equal(0, store.GetLatest(generator.Id, "generator_active")?.value);
            Assert.Equal(1, store.GetLatest(generator.Id, "generator_faulted")?.value);
            Assert.All(
                new[] { "fuel_percent", "runtime_hours", "generator_active", "generator_faulted" },
                metric => Assert.Equal("Frozen", store.GetLatest(generator.Id, metric)?.RoomId));
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            File.Delete(path);
        }
    }
}

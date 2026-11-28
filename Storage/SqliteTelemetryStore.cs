using System;
using System.Collections.Generic;
using System.Globalization;
using Microsoft.Data.Sqlite;
using ScadaSystem.Core.Telemetry;

namespace ColdStorage.Storage
{
    /// <summary>Saves readings to a SQLite file and recalls them by device and metric.</summary>
    public class SqliteTelemetryStore : ITelemetryStore
    {
        private readonly string _connectionString;

        public SqliteTelemetryStore(string filePath)
        {
            _connectionString = new SqliteConnectionStringBuilder { DataSource = filePath }.ToString();
            Run("""
                CREATE TABLE IF NOT EXISTS Telemetry (
                    Id INTEGER PRIMARY KEY, DeviceId TEXT NOT NULL, RoomId TEXT NOT NULL,
                    Metric TEXT NOT NULL, Value REAL NOT NULL, Timestamp TEXT NOT NULL);
                CREATE INDEX IF NOT EXISTS IX_Telemetry ON Telemetry (DeviceId, Metric, Timestamp);
                """);
        }

        public void Save(TelemetryData reading) => Run(
            "INSERT INTO Telemetry (DeviceId, RoomId, Metric, Value, Timestamp) VALUES ($device, $room, $metric, $value, $time)",
            ("$device", reading.DeviceId), ("$room", reading.RoomId), ("$metric", reading.Metric),
            ("$value", reading.value), ("$time", ToText(reading.Timestamp)));

        /// <summary>Returns the newest reading, or null if there are none.</summary>
        public TelemetryData? GetLatest(string deviceId, string metric)
        {
            var rows = Run("""
                SELECT DeviceId, RoomId, Metric, Value, Timestamp FROM Telemetry
                WHERE DeviceId = $device AND Metric = $metric ORDER BY Timestamp DESC, Id DESC LIMIT 1
                """, ("$device", deviceId), ("$metric", metric));
            return rows.Count > 0 ? rows[0] : null;
        }

        /// <summary>Returns readings from start to end, oldest first.</summary>
        public List<TelemetryData> GetHistory(string deviceId, string metric, DateTime start, DateTime end) => Run("""
            SELECT DeviceId, RoomId, Metric, Value, Timestamp FROM Telemetry
            WHERE DeviceId = $device AND Metric = $metric AND Timestamp BETWEEN $start AND $end
            ORDER BY Timestamp, Id
            """, ("$device", deviceId), ("$metric", metric), ("$start", ToText(start)), ("$end", ToText(end)));

        // Runs a command on its own connection and returns any rows it finds.
        private List<TelemetryData> Run(string sql, params (string Name, object Value)[] parameters)
        {
            using var connection = new SqliteConnection(_connectionString);
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = sql;
            foreach (var (name, value) in parameters) command.Parameters.AddWithValue(name, value);

            var rows = new List<TelemetryData>();
            using var reader = command.ExecuteReader();
            while (reader.Read())
                rows.Add(new TelemetryData
                {
                    DeviceId = reader.GetString(0),
                    RoomId = reader.GetString(1),
                    Metric = reader.GetString(2),
                    value = reader.GetDouble(3),
                    Timestamp = DateTime.Parse(reader.GetString(4), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind)
                });
            return rows;
        }

        // UTC text in this format sorts in time order.
        private static string ToText(DateTime time) => time.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture);
    }
}

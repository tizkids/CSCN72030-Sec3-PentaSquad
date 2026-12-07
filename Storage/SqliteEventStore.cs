using System;
using System.Collections.Generic;
using System.Globalization;
using Microsoft.Data.Sqlite;

namespace ColdStorage.Storage
{
    /// <summary>Saves events to a SQLite file. It can share a file with SqliteTelemetryStore.</summary>
    public class SqliteEventStore : IEventStore
    {
        private const string Columns = "EventType, Source, Details, Timestamp";
        private readonly string _connectionString;

        public SqliteEventStore(string filePath)
        {
            _connectionString = new SqliteConnectionStringBuilder { DataSource = filePath }.ToString();
            Run("""
                CREATE TABLE IF NOT EXISTS Events (
                    Id INTEGER PRIMARY KEY, EventType TEXT NOT NULL, Source TEXT NOT NULL,
                    Details TEXT NOT NULL, Timestamp TEXT NOT NULL);
                CREATE INDEX IF NOT EXISTS IX_Events_Timestamp ON Events (Timestamp);
                """);
        }

        public void Save(EventRecord record)
        {
            ArgumentNullException.ThrowIfNull(record);
            Run($"INSERT INTO Events ({Columns}) VALUES ($type, $source, $details, $time)",
                ("$type", record.EventType), ("$source", record.Source),
                ("$details", record.Details), ("$time", ToText(record.Timestamp)));
        }

        public List<EventRecord> GetRecent(int count) => Run(
            $"SELECT {Columns} FROM Events ORDER BY Timestamp DESC, Id DESC LIMIT $count",
            ("$count", count));

        public List<EventRecord> GetHistory(DateTime start, DateTime end) => Run(
            $"SELECT {Columns} FROM Events WHERE Timestamp BETWEEN $start AND $end ORDER BY Timestamp DESC, Id DESC",
            ("$start", ToText(start)), ("$end", ToText(end)));

        // Runs a command on its own connection and returns any rows it finds.
        private List<EventRecord> Run(string sql, params (string Name, object Value)[] parameters)
        {
            using var connection = new SqliteConnection(_connectionString);
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = sql;
            foreach (var (name, value) in parameters) command.Parameters.AddWithValue(name, value);

            var rows = new List<EventRecord>();
            using var reader = command.ExecuteReader();
            while (reader.Read())
                rows.Add(new EventRecord
                {
                    EventType = reader.GetString(0),
                    Source = reader.GetString(1),
                    Details = reader.GetString(2),
                    Timestamp = DateTime.Parse(reader.GetString(3), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind)
                });
            return rows;
        }

        // UTC text in this format sorts in time order.
        private static string ToText(DateTime time) => time.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture);
    }
}

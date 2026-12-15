using System;
using System.IO;
using Microsoft.Data.Sqlite;

/// <summary>A database file in its own temporary folder. The folder is deleted when the test ends, pass or fail.</summary>
internal sealed class TempDatabase : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"coldstorage-tests-{Guid.NewGuid():N}");

    public TempDatabase() => Directory.CreateDirectory(_folder);

    public string FilePath => Path.Combine(_folder, "test.db");

    public void Dispose()
    {
        // Pooled connections keep the file open, which stops Windows from deleting it.
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(_folder)) Directory.Delete(_folder, recursive: true);
    }
}

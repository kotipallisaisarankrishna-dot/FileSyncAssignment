using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Options;
using FileSync.Api.Options;

namespace FileSync.Api.Services;

public sealed class DatabaseBootstrapper(IOptions<FileSyncOptions> options, ILogger<DatabaseBootstrapper> logger)
{
    public void EnsureCreated()
    {
        var cs = options.Value.ConnectionString;
        using var conn = new SqliteConnection(cs);
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE IF NOT EXISTS Files (
                Id TEXT NOT NULL PRIMARY KEY,
                Name TEXT NOT NULL,
                SizeBytes INTEGER NOT NULL,
                S3Key TEXT NOT NULL,
                Status TEXT NOT NULL,
                CreatedUtc TEXT NOT NULL,
                UpdatedUtc TEXT NOT NULL
            );
            """;
        cmd.ExecuteNonQuery();
        logger.LogInformation("SQLite schema verified at {Connection}", cs);
    }
}

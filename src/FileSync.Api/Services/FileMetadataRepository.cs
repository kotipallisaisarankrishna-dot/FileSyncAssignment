using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Options;
using FileSync.Api.Models;
using FileSync.Api.Options;

namespace FileSync.Api.Services;

public sealed class FileMetadataRepository(IOptions<FileSyncOptions> options, ILogger<FileMetadataRepository> logger)
{
    private string ConnectionString => options.Value.ConnectionString;

    public async Task<IReadOnlyList<StoredFileRecord>> ListAsync(CancellationToken ct)
    {
        await using var conn = new SqliteConnection(ConnectionString);
        await conn.OpenAsync(ct);
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT Id, Name, SizeBytes, S3Key, Status, CreatedUtc, UpdatedUtc
            FROM Files
            ORDER BY UpdatedUtc DESC;
            """;
        var list = new List<StoredFileRecord>();
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            list.Add(new StoredFileRecord
            {
                Id = Guid.Parse(reader.GetString(0)),
                Name = reader.GetString(1),
                SizeBytes = reader.GetInt64(2),
                S3Key = reader.GetString(3),
                Status = reader.GetString(4),
                CreatedUtc = DateTimeOffset.Parse(reader.GetString(5)),
                UpdatedUtc = DateTimeOffset.Parse(reader.GetString(6))
            });
        }

        return list;
    }

    public async Task<StoredFileRecord?> GetAsync(Guid id, CancellationToken ct)
    {
        await using var conn = new SqliteConnection(ConnectionString);
        await conn.OpenAsync(ct);
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT Id, Name, SizeBytes, S3Key, Status, CreatedUtc, UpdatedUtc
            FROM Files WHERE Id = $id LIMIT 1;
            """;
        cmd.Parameters.AddWithValue("$id", id.ToString());
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        if (!await reader.ReadAsync(ct))
            return null;

        return new StoredFileRecord
        {
            Id = Guid.Parse(reader.GetString(0)),
            Name = reader.GetString(1),
            SizeBytes = reader.GetInt64(2),
            S3Key = reader.GetString(3),
            Status = reader.GetString(4),
            CreatedUtc = DateTimeOffset.Parse(reader.GetString(5)),
            UpdatedUtc = DateTimeOffset.Parse(reader.GetString(6))
        };
    }

    public async Task InsertAsync(StoredFileRecord record, CancellationToken ct)
    {
        await using var conn = new SqliteConnection(ConnectionString);
        await conn.OpenAsync(ct);
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO Files (Id, Name, SizeBytes, S3Key, Status, CreatedUtc, UpdatedUtc)
            VALUES ($id, $name, $size, $s3, $status, $created, $updated);
            """;
        cmd.Parameters.AddWithValue("$id", record.Id.ToString());
        cmd.Parameters.AddWithValue("$name", record.Name);
        cmd.Parameters.AddWithValue("$size", record.SizeBytes);
        cmd.Parameters.AddWithValue("$s3", record.S3Key);
        cmd.Parameters.AddWithValue("$status", record.Status);
        cmd.Parameters.AddWithValue("$created", record.CreatedUtc.ToString("O"));
        cmd.Parameters.AddWithValue("$updated", record.UpdatedUtc.ToString("O"));
        var rows = await cmd.ExecuteNonQueryAsync(ct);
        if (rows != 1)
            logger.LogWarning("Insert affected {Rows} rows for {Id}", rows, record.Id);
    }

    public async Task UpdateStatusAsync(Guid id, string status, CancellationToken ct)
    {
        await using var conn = new SqliteConnection(ConnectionString);
        await conn.OpenAsync(ct);
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            UPDATE Files SET Status = $status, UpdatedUtc = $updated WHERE Id = $id;
            """;
        cmd.Parameters.AddWithValue("$status", status);
        cmd.Parameters.AddWithValue("$updated", DateTimeOffset.UtcNow.ToString("O"));
        cmd.Parameters.AddWithValue("$id", id.ToString());
        await cmd.ExecuteNonQueryAsync(ct);
    }
}

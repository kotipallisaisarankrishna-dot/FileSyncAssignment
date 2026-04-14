namespace FileSync.Api.Models;

public sealed class StoredFileRecord
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public long SizeBytes { get; set; }
    public string S3Key { get; set; } = "";
    public string Status { get; set; } = FileStatuses.Pending;
    public DateTimeOffset CreatedUtc { get; set; }
    public DateTimeOffset UpdatedUtc { get; set; }
}

public static class FileStatuses
{
    public const string Pending = "Pending";
    public const string Synced = "Synced";
    public const string Downloaded = "Downloaded";
    public const string Placeholder = "Placeholder";
}

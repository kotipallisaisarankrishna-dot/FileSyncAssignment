using System.ComponentModel.DataAnnotations;

namespace FileSync.Api.Models;

public sealed class HealthResponse
{
    public string Status { get; set; } = "ok";
    public DateTimeOffset Utc { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class FileListItemResponse
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public long SizeBytes { get; set; }
    public string Status { get; set; } = "";
    public DateTimeOffset UpdatedUtc { get; set; }
}

public sealed class RegisterSyncRootRequest
{
    [Required]
    public string Path { get; set; } = "";
}

public sealed class SetStagingRequest
{
    [Required]
    public string Path { get; set; } = "";
}

public sealed class CreatePlaceholderRequest
{
    [Required]
    public Guid FileId { get; set; }

    /// <summary>Path relative to the sync root, e.g. "Documents\\report.pdf".</summary>
    [Required]
    public string RelativePath { get; set; } = "";
}

public sealed class NativeInteropResultResponse
{
    public int HResult { get; set; }
    public string? Message { get; set; }
}

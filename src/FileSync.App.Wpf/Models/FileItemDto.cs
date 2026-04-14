namespace FileSync.App.Wpf.Models;

public sealed class FileItemDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public long SizeBytes { get; set; }
    public string Status { get; set; } = "";
    public DateTimeOffset UpdatedUtc { get; set; }
}

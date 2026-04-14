using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using FileSync.Api.Models;
using FileSync.Api.Options;
using FileSync.Api.Services;

namespace FileSync.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class FilesController(
    S3StorageService s3,
    FileMetadataRepository repo,
    IOptions<FileSyncOptions> options,
    ILogger<FilesController> logger) : ControllerBase
{
    /// <summary>Lists files tracked locally (metadata) with sync status.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<FileListItemResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<FileListItemResponse>>> List(CancellationToken ct)
    {
        var rows = await repo.ListAsync(ct);
        var dto = rows.Select(r => new FileListItemResponse
        {
            Id = r.Id,
            Name = r.Name,
            SizeBytes = r.SizeBytes,
            Status = r.Status,
            UpdatedUtc = r.UpdatedUtc
        }).ToList();

        return Ok(dto);
    }

    /// <summary>Uploads a file to LocalStack S3 and stores metadata in SQLite.</summary>
    [HttpPost("upload")]
    [Consumes("multipart/form-data")]
    [ProducesResponseType(typeof(FileListItemResponse), StatusCodes.Status200OK)]
    [RequestSizeLimit(200_000_000)]
    public async Task<ActionResult<FileListItemResponse>> Upload(IFormFile file, CancellationToken ct)
    {
        if (file.Length == 0)
            return BadRequest("Empty file.");

        var id = Guid.NewGuid();
        var key = s3.BuildObjectKey(id, file.FileName);
        await using var stream = file.OpenReadStream();
        await s3.PutObjectAsync(key, stream, file.ContentType ?? "application/octet-stream", ct);

        var now = DateTimeOffset.UtcNow;
        var record = new StoredFileRecord
        {
            Id = id,
            Name = file.FileName,
            SizeBytes = file.Length,
            S3Key = key,
            Status = FileStatuses.Synced,
            CreatedUtc = now,
            UpdatedUtc = now
        };
        await repo.InsertAsync(record, ct);
        logger.LogInformation("Uploaded {Name} to {Key}", file.FileName, key);

        return Ok(new FileListItemResponse
        {
            Id = record.Id,
            Name = record.Name,
            SizeBytes = record.SizeBytes,
            Status = record.Status,
            UpdatedUtc = record.UpdatedUtc
        });
    }

    /// <summary>Downloads the object bytes from S3 (used by clients and for manual verification).</summary>
    [HttpGet("{id:guid}/download")]
    public async Task<IActionResult> Download(Guid id, CancellationToken ct)
    {
        var record = await repo.GetAsync(id, ct);
        if (record is null)
            return NotFound();

        var obj = await s3.GetObjectAsync(record.S3Key, ct);
        await repo.UpdateStatusAsync(id, FileStatuses.Downloaded, ct);
        return File(obj.ResponseStream, obj.Headers.ContentType ?? "application/octet-stream", record.Name);
    }

    /// <summary>
    /// Writes the S3 object to the hydration staging file expected by the native CFAPI fetch callback (<c>{id:N}.bin</c>).
    /// Call this before opening a placeholder in Explorer for on-demand hydration demos.
    /// </summary>
    [HttpPost("{id:guid}/stage-hydration")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> StageHydration(Guid id, CancellationToken ct)
    {
        var record = await repo.GetAsync(id, ct);
        if (record is null)
            return NotFound();

        var stagingRoot = options.Value.HydrationStagingPath;
        Directory.CreateDirectory(stagingRoot);
        var target = Path.Combine(stagingRoot, $"{id:N}.bin");

        await using var outFs = System.IO.File.Create(target);
        var obj = await s3.GetObjectAsync(record.S3Key, ct);
        await obj.ResponseStream.CopyToAsync(outFs, ct);

        await repo.UpdateStatusAsync(id, FileStatuses.Downloaded, ct);
        logger.LogInformation("Staged hydration payload for {Id} at {Path}", id, target);
        return NoContent();
    }
}

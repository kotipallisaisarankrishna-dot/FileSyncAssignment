using Microsoft.AspNetCore.Mvc;
using FileSync.Api.Models;
using FileSync.Api.Services;

namespace FileSync.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class SyncController(NativeSyncBridge native, ILogger<SyncController> logger) : ControllerBase
{
    /// <summary>Registers the Windows Cloud Files sync root via the native CFAPI engine (may require elevation).</summary>
    [HttpPost("register-root")]
    [ProducesResponseType(typeof(NativeInteropResultResponse), StatusCodes.Status200OK)]
    public ActionResult<NativeInteropResultResponse> RegisterRoot([FromBody] RegisterSyncRootRequest request)
    {
        logger.LogInformation("Register sync root requested for {Path}", request.Path);
        return Ok(native.TryRegisterSyncRoot(request.Path));
    }

    /// <summary>Configures the on-disk staging folder used by the native hydration callback.</summary>
    [HttpPost("staging")]
    [ProducesResponseType(typeof(NativeInteropResultResponse), StatusCodes.Status200OK)]
    public ActionResult<NativeInteropResultResponse> Staging([FromBody] SetStagingRequest request)
    {
        logger.LogInformation("Hydration staging path set to {Path}", request.Path);
        return Ok(native.TrySetStagingRoot(request.Path));
    }

    /// <summary>Creates a cloud-backed placeholder under the sync root for an uploaded file record.</summary>
    [HttpPost("placeholder")]
    [ProducesResponseType(typeof(NativeInteropResultResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<NativeInteropResultResponse>> Placeholder(
        [FromBody] CreatePlaceholderRequest request,
        [FromServices] FileMetadataRepository repo,
        CancellationToken ct)
    {
        var record = await repo.GetAsync(request.FileId, ct);
        if (record is null)
            return NotFound();

        var result = native.TryCreatePlaceholder(request.RelativePath, record.SizeBytes, record.Id);
        if (result.HResult == 0)
            await repo.UpdateStatusAsync(record.Id, FileStatuses.Placeholder, ct);

        return Ok(result);
    }
}

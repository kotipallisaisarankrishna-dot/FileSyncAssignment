using Microsoft.AspNetCore.Mvc;
using FileSync.Api.Models;
using FileSync.Api.Services;

namespace FileSync.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class HealthController(NativeSyncBridge native) : ControllerBase
{
    /// <summary>Liveness probe for the API and a quick native bridge sanity check.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(HealthResponse), StatusCodes.Status200OK)]
    public ActionResult<HealthResponse> Get() => Ok(new HealthResponse());

    /// <summary>Returns whether <c>FileSync.Native.dll</c> loads and exports a version.</summary>
    [HttpGet("native")]
    [ProducesResponseType(typeof(NativeInteropResultResponse), StatusCodes.Status200OK)]
    public ActionResult<NativeInteropResultResponse> Native() => Ok(native.TryGetVersion());
}

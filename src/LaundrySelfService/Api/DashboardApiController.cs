using LaundrySelfService.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LaundrySelfService.Api;

[ApiController]
[Authorize]
[Route("api/v1/dashboard")]
public class DashboardApiController(DashboardService dashboard) : ControllerBase
{
    /// <summary>Ringkasan dashboard untuk auto-refresh dan notifikasi mesin selesai.</summary>
    [HttpGet("summary")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Summary(CancellationToken ct)
    {
        var data = await dashboard.GetAsync(ct);
        return Ok(data);
    }
}

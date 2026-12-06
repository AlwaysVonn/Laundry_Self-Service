using LaundrySelfService.Models;
using LaundrySelfService.Services;
using LaundrySelfService.ViewModels;
using LaundrySelfService.ViewModels.Api;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace LaundrySelfService.Controllers.Api;

/// <summary>Public availability board data, safe to expose without authentication.</summary>
[Route("api/v1/availability")]
[AllowAnonymous]
[EnableRateLimiting("public-read")]
public class AvailabilityApiController(AvailabilityService availability) : ApiControllerBase
{
    [HttpGet]
    public async Task<ActionResult<AvailabilityDto>> Get(MachineType? type, CancellationToken ct)
    {
        var model = await availability.GetAsync(type, ct);
        return Ok(ToDto(model));
    }

    private static AvailabilityDto ToDto(AvailabilityViewModel model) => new(
        model.UpdatedAt,
        model.FilterType?.ToString(),
        model.Machines
            .Select(m => new AvailabilityMachineDto(
                m.MachineId,
                m.MachineCode,
                m.Type.ToString(),
                Labels.MachineTypeLabel(m.Type),
                m.Status.ToString(),
                Labels.MachineStatusLabel(m.Status),
                m.CapacityKg,
                m.EstimatedAvailableAt,
                m.RemainingMinutes,
                m.IsOverdue))
            .ToList(),
        model.TypeSummaries
            .Select(s => new TypeAvailabilityDto(
                s.Type.ToString(),
                Labels.MachineTypeLabel(s.Type),
                s.MachineCount,
                s.AvailableNow,
                s.EarliestAvailableAt,
                s.IsOverdue))
            .ToList(),
        model.AvailableCount,
        model.InUseCount,
        model.OutOfServiceCount);
}

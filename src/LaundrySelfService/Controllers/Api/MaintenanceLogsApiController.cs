using LaundrySelfService.Data;
using LaundrySelfService.Models;
using LaundrySelfService.Services;
using LaundrySelfService.ViewModels.Api;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LaundrySelfService.Controllers.Api;

[Route("api/v1/maintenance-logs")]
public class MaintenanceLogsApiController(MachineService machines, AppDbContext db) : ApiControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResponse<MaintenanceLogDto>>> List(
        MaintenanceStatus? status,
        int? machineId,
        string? sort,
        int page = 1,
        int pageSize = 25,
        CancellationToken ct = default)
    {
        var query = db.MaintenanceLogs.AsNoTracking()
            .Include(l => l.Machine)
            .AsQueryable();

        if (status.HasValue)
        {
            query = query.Where(l => l.Status == status.Value);
        }

        if (machineId.HasValue)
        {
            query = query.Where(l => l.MachineId == machineId.Value);
        }

        query = sort switch
        {
            "date_asc" => query.OrderBy(l => l.MaintenanceDate).ThenBy(l => l.LogId),
            "machine_asc" => query.OrderBy(l => l.Machine.MachineCode).ThenByDescending(l => l.MaintenanceDate),
            _ => query.OrderByDescending(l => l.MaintenanceDate).ThenByDescending(l => l.LogId)
        };

        var (currentPage, size, skip) = Paging(page, pageSize);
        var total = await query.CountAsync(ct);
        var items = await query
            .Skip(skip)
            .Take(size)
            .ToListAsync(ct);

        return Ok(PagedResponse<MaintenanceLogDto>.Create(
            items.Select(ToDto).ToList(),
            currentPage,
            size,
            total));
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<MaintenanceLogDto>> Get(int id, CancellationToken ct)
    {
        var log = await db.MaintenanceLogs.AsNoTracking()
            .Include(l => l.Machine)
            .FirstOrDefaultAsync(l => l.LogId == id, ct);

        return log is null ? NotFound() : Ok(ToDto(log));
    }

    [HttpPost]
    public async Task<ActionResult<MaintenanceLogDto>> Create(
        MaintenanceLogCreateRequest request,
        CancellationToken ct)
    {
        var log = await machines.OpenMaintenanceAsync(
            request.MachineId,
            request.MaintenanceDate,
            request.Description.Trim(),
            request.Cost,
            ct);

        log.Machine = await db.Machines.AsNoTracking()
            .FirstAsync(m => m.MachineId == log.MachineId, ct);

        return CreatedAtAction(nameof(Get), new { id = log.LogId }, ToDto(log));
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, MaintenanceLogUpdateRequest request, CancellationToken ct)
    {
        var exists = await db.MaintenanceLogs.AnyAsync(l => l.LogId == id, ct);
        if (!exists)
        {
            throw new KeyNotFoundException("Log maintenance tidak ditemukan.");
        }

        await machines.UpdateMaintenanceAsync(
            id,
            request.MaintenanceDate,
            request.Description.Trim(),
            request.Cost,
            request.Status,
            ct);

        return NoContent();
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var exists = await db.MaintenanceLogs.AnyAsync(l => l.LogId == id, ct);
        if (!exists)
        {
            throw new KeyNotFoundException("Log maintenance tidak ditemukan.");
        }

        await machines.DeleteMaintenanceAsync(id, ct);
        return NoContent();
    }

    private static MaintenanceLogDto ToDto(MaintenanceLog log) => new(
        log.LogId,
        log.MachineId,
        log.Machine.MachineCode,
        log.MaintenanceDate,
        log.Description,
        log.Cost,
        log.Status.ToString(),
        Labels.MaintenanceStatusLabel(log.Status));
}

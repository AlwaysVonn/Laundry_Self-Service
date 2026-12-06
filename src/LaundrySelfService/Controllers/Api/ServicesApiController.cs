using LaundrySelfService.Data;
using LaundrySelfService.Models;
using LaundrySelfService.ViewModels.Api;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LaundrySelfService.Controllers.Api;

[Route("api/v1/services")]
[Authorize(Roles = "Admin")]
public class ServicesApiController(AppDbContext db) : ApiControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResponse<ServiceDto>>> List(
        string? q,
        MachineType? type,
        string? sort,
        int page = 1,
        int pageSize = 25,
        CancellationToken ct = default)
    {
        var query = db.Services.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim().ToLowerInvariant();
            query = query.Where(s => s.Name.ToLower().Contains(term));
        }

        if (type.HasValue)
        {
            query = query.Where(s => s.MachineType == type.Value);
        }

        query = sort switch
        {
            "name_desc" => query.OrderByDescending(s => s.Name),
            "price_asc" => query.OrderBy(s => s.Price).ThenBy(s => s.Name),
            "price_desc" => query.OrderByDescending(s => s.Price).ThenBy(s => s.Name),
            "duration_asc" => query.OrderBy(s => s.DurationMinutes).ThenBy(s => s.Name),
            "duration_desc" => query.OrderByDescending(s => s.DurationMinutes).ThenBy(s => s.Name),
            _ => query.OrderBy(s => s.Name)
        };

        var (currentPage, size, skip) = Paging(page, pageSize);
        var total = await query.CountAsync(ct);
        var items = await query
            .Skip(skip)
            .Take(size)
            .ToListAsync(ct);

        return Ok(PagedResponse<ServiceDto>.Create(
            items.Select(ToDto).ToList(),
            currentPage,
            size,
            total));
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<ServiceDto>> Get(int id, CancellationToken ct)
    {
        var service = await db.Services.AsNoTracking().FirstOrDefaultAsync(s => s.ServiceId == id, ct);
        return service is null ? NotFound() : Ok(ToDto(service));
    }

    [HttpPost]
    public async Task<ActionResult<ServiceDto>> Create(ServiceRequest request, CancellationToken ct)
    {
        var service = new Service
        {
            Name = request.Name.Trim(),
            MachineType = request.MachineType,
            DurationMinutes = request.DurationMinutes,
            Price = request.Price
        };

        db.Services.Add(service);
        await db.SaveChangesAsync(ct);

        return CreatedAtAction(nameof(Get), new { id = service.ServiceId }, ToDto(service));
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, ServiceRequest request, CancellationToken ct)
    {
        var service = await db.Services.FirstOrDefaultAsync(s => s.ServiceId == id, ct)
            ?? throw new KeyNotFoundException("Layanan tidak ditemukan.");

        service.Name = request.Name.Trim();
        service.MachineType = request.MachineType;
        service.DurationMinutes = request.DurationMinutes;
        service.Price = request.Price;

        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var service = await db.Services.FirstOrDefaultAsync(s => s.ServiceId == id, ct)
            ?? throw new KeyNotFoundException("Layanan tidak ditemukan.");

        if (await db.Transactions.AnyAsync(t => t.ServiceId == id, ct))
        {
            throw new BusinessRuleException(
                $"Layanan {service.Name} tidak dapat dihapus karena sudah dipakai pada transaksi.");
        }

        db.Services.Remove(service);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    private static ServiceDto ToDto(Service service) => new(
        service.ServiceId,
        service.Name,
        service.MachineType.ToString(),
        Labels.MachineTypeLabel(service.MachineType),
        service.DurationMinutes,
        service.Price);
}

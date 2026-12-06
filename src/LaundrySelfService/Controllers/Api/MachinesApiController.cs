using LaundrySelfService.Data;
using LaundrySelfService.Models;
using LaundrySelfService.ViewModels.Api;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LaundrySelfService.Controllers.Api;

[Route("api/v1/machines")]
[Authorize(Roles = "Admin")]
public class MachinesApiController(AppDbContext db) : ApiControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResponse<MachineDto>>> List(
        string? q,
        MachineType? type,
        MachineStatus? status,
        string? sort,
        int page = 1,
        int pageSize = 25,
        CancellationToken ct = default)
    {
        var query = db.Machines.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim().ToLowerInvariant();
            query = query.Where(m => m.MachineCode.ToLower().Contains(term));
        }

        if (type.HasValue)
        {
            query = query.Where(m => m.Type == type.Value);
        }

        if (status.HasValue)
        {
            query = query.Where(m => m.Status == status.Value);
        }

        query = sort switch
        {
            "code_desc" => query.OrderByDescending(m => m.MachineCode),
            "capacity_asc" => query.OrderBy(m => m.CapacityKg).ThenBy(m => m.MachineCode),
            "capacity_desc" => query.OrderByDescending(m => m.CapacityKg).ThenBy(m => m.MachineCode),
            "status_asc" => query.OrderBy(m => m.Status).ThenBy(m => m.MachineCode),
            _ => query.OrderBy(m => m.MachineCode)
        };

        var (currentPage, size, skip) = Paging(page, pageSize);
        var total = await query.CountAsync(ct);
        var items = await query
            .Skip(skip)
            .Take(size)
            .ToListAsync(ct);

        return Ok(PagedResponse<MachineDto>.Create(
            items.Select(ToDto).ToList(),
            currentPage,
            size,
            total));
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<MachineDto>> Get(int id, CancellationToken ct)
    {
        var machine = await db.Machines.AsNoTracking().FirstOrDefaultAsync(m => m.MachineId == id, ct);
        return machine is null ? NotFound() : Ok(ToDto(machine));
    }

    [HttpPost]
    public async Task<ActionResult<MachineDto>> Create(MachineCreateRequest request, CancellationToken ct)
    {
        var code = NormalizeCode(request.Code);

        if (await db.Machines.AnyAsync(m => m.MachineCode == code, ct))
        {
            throw new BusinessRuleException("Kode mesin sudah digunakan.");
        }

        var machine = new Machine
        {
            MachineCode = code,
            Type = request.Type,
            CapacityKg = request.CapacityKg,
            Status = MachineStatus.Available
        };

        db.Machines.Add(machine);
        await db.SaveChangesAsync(ct);

        return CreatedAtAction(nameof(Get), new { id = machine.MachineId }, ToDto(machine));
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, MachineUpdateRequest request, CancellationToken ct)
    {
        var machine = await db.Machines.FirstOrDefaultAsync(m => m.MachineId == id, ct)
            ?? throw new KeyNotFoundException("Mesin tidak ditemukan.");

        var code = NormalizeCode(request.Code);

        if (await db.Machines.AnyAsync(m => m.MachineCode == code && m.MachineId != id, ct))
        {
            throw new BusinessRuleException("Kode mesin sudah digunakan.");
        }

        if (machine.Status != MachineStatus.InUse && request.Status == MachineStatus.InUse)
        {
            throw new BusinessRuleException("Status Dipakai dikelola otomatis oleh sistem.");
        }

        machine.MachineCode = code;
        machine.Type = request.Type;
        machine.CapacityKg = request.CapacityKg;

        if (machine.Status != MachineStatus.InUse)
        {
            machine.Status = request.Status;
        }

        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var machine = await db.Machines.FirstOrDefaultAsync(m => m.MachineId == id, ct)
            ?? throw new KeyNotFoundException("Mesin tidak ditemukan.");

        if (await db.Transactions.AnyAsync(t => t.MachineId == id, ct) ||
            await db.MaintenanceLogs.AnyAsync(l => l.MachineId == id, ct))
        {
            throw new BusinessRuleException(
                $"Mesin {machine.MachineCode} tidak dapat dihapus karena sudah memiliki riwayat transaksi atau maintenance.");
        }

        db.Machines.Remove(machine);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    private static string NormalizeCode(string code) => code.Trim().ToUpperInvariant();

    private static MachineDto ToDto(Machine machine) => new(
        machine.MachineId,
        machine.MachineCode,
        machine.Type.ToString(),
        Labels.MachineTypeLabel(machine.Type),
        machine.CapacityKg,
        machine.Status.ToString(),
        Labels.MachineStatusLabel(machine.Status));
}

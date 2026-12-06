using LaundrySelfService.Data;
using LaundrySelfService.Models;
using LaundrySelfService.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LaundrySelfService.Controllers;

[Authorize(Roles = "Admin")]
public class MesinController(AppDbContext db) : Controller
{
    public async Task<IActionResult> Index(
        string? q,
        MachineType? type,
        MachineStatus? status,
        string? sort,
        int page = 1,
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

        var sortKey = NormalizeSort(sort);
        query = sortKey switch
        {
            "code_desc" => query.OrderByDescending(m => m.MachineCode),
            "capacity_asc" => query.OrderBy(m => m.CapacityKg).ThenBy(m => m.MachineCode),
            "capacity_desc" => query.OrderByDescending(m => m.CapacityKg).ThenBy(m => m.MachineCode),
            "status_asc" => query.OrderBy(m => m.Status).ThenBy(m => m.MachineCode),
            _ => query.OrderBy(m => m.MachineCode)
        };

        ViewData["Title"] = "Mesin";
        ViewBag.Query = q;
        ViewBag.Type = type?.ToString();
        ViewBag.Status = status?.ToString();
        ViewBag.Sort = sortKey;

        var machines = await query.ToPagedResultAsync(page, QueryableExtensions.DefaultPageSize, ct);
        return View(machines);
    }

    [HttpGet]
    public IActionResult Create()
    {
        ViewData["Title"] = "Tambah Mesin";
        return View(new MachineFormViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(MachineFormViewModel vm, CancellationToken ct)
    {
        ViewData["Title"] = "Tambah Mesin";
        Normalise(vm);

        if (await db.Machines.AnyAsync(m => m.MachineCode == vm.MachineCode, ct))
        {
            ModelState.AddModelError(nameof(vm.MachineCode), "Kode mesin sudah digunakan.");
        }

        if (!ModelState.IsValid)
        {
            return View(vm);
        }

        db.Machines.Add(new Machine
        {
            MachineCode = vm.MachineCode,
            Type = vm.Type,
            CapacityKg = vm.CapacityKg,
            Status = MachineStatus.Available
        });

        await db.SaveChangesAsync(ct);
        TempData["Success"] = $"Mesin {vm.MachineCode} berhasil ditambahkan.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken ct)
    {
        var machine = await db.Machines.AsNoTracking().FirstOrDefaultAsync(m => m.MachineId == id, ct);
        if (machine is null)
        {
            return NotFound();
        }

        ViewData["Title"] = "Edit Mesin";
        ViewBag.IsInUse = machine.Status == MachineStatus.InUse;
        return View(ToForm(machine));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, MachineFormViewModel vm, CancellationToken ct)
    {
        if (id != vm.MachineId)
        {
            return NotFound();
        }

        var machine = await db.Machines.FirstOrDefaultAsync(m => m.MachineId == id, ct);
        if (machine is null)
        {
            return NotFound();
        }

        ViewData["Title"] = "Edit Mesin";
        ViewBag.IsInUse = machine.Status == MachineStatus.InUse;
        Normalise(vm);

        if (await db.Machines.AnyAsync(m => m.MachineCode == vm.MachineCode && m.MachineId != id, ct))
        {
            ModelState.AddModelError(nameof(vm.MachineCode), "Kode mesin sudah digunakan.");
        }

        if (machine.Status != MachineStatus.InUse && vm.Status == MachineStatus.InUse)
        {
            ModelState.AddModelError(nameof(vm.Status), "Status Dipakai dikelola otomatis oleh sistem.");
        }

        if (!ModelState.IsValid)
        {
            return View(vm);
        }

        machine.MachineCode = vm.MachineCode;
        machine.Type = vm.Type;
        machine.CapacityKg = vm.CapacityKg;

        if (machine.Status != MachineStatus.InUse)
        {
            machine.Status = vm.Status;
        }

        await db.SaveChangesAsync(ct);
        TempData["Success"] = $"Mesin {machine.MachineCode} berhasil diperbarui.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var machine = await db.Machines.AsNoTracking().FirstOrDefaultAsync(m => m.MachineId == id, ct);
        if (machine is null)
        {
            return NotFound();
        }

        ViewData["Title"] = "Hapus Mesin";
        ViewBag.HasTransactions = await db.Transactions.AnyAsync(t => t.MachineId == id, ct);
        ViewBag.HasMaintenance = await db.MaintenanceLogs.AnyAsync(l => l.MachineId == id, ct);
        return View(machine);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id, CancellationToken ct)
    {
        var machine = await db.Machines.FirstOrDefaultAsync(m => m.MachineId == id, ct);
        if (machine is null)
        {
            return NotFound();
        }

        if (await db.Transactions.AnyAsync(t => t.MachineId == id, ct) ||
            await db.MaintenanceLogs.AnyAsync(l => l.MachineId == id, ct))
        {
            TempData["Error"] = $"Mesin {machine.MachineCode} tidak dapat dihapus karena sudah memiliki riwayat transaksi atau maintenance.";
            return RedirectToAction(nameof(Index));
        }

        db.Machines.Remove(machine);
        await db.SaveChangesAsync(ct);
        TempData["Success"] = $"Mesin {machine.MachineCode} berhasil dihapus.";
        return RedirectToAction(nameof(Index));
    }

    private static string NormalizeSort(string? sort) =>
        sort?.Trim().ToLowerInvariant() switch
        {
            "code_desc" => "code_desc",
            "capacity_asc" => "capacity_asc",
            "capacity_desc" => "capacity_desc",
            "status_asc" => "status_asc",
            _ => "code_asc"
        };

    private static void Normalise(MachineFormViewModel vm)
    {
        vm.MachineCode = vm.MachineCode.Trim().ToUpperInvariant();
    }

    private static MachineFormViewModel ToForm(Machine machine) => new()
    {
        MachineId = machine.MachineId,
        MachineCode = machine.MachineCode,
        Type = machine.Type,
        CapacityKg = machine.CapacityKg,
        Status = machine.Status
    };
}

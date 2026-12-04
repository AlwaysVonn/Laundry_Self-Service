using LaundrySelfService.Data;
using LaundrySelfService.Models;
using LaundrySelfService.Services;
using LaundrySelfService.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LaundrySelfService.Controllers;

[Authorize]
public class MaintenanceController(MachineService machines, AppDbContext db, IClock clock) : Controller
{
    public async Task<IActionResult> Index(MaintenanceStatus? status, int? machineId, CancellationToken ct)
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

        ViewData["Title"] = "Maintenance";
        ViewBag.Status = status?.ToString();
        ViewBag.MachineId = machineId;
        ViewBag.Machines = await db.Machines.AsNoTracking()
            .OrderBy(m => m.MachineCode)
            .ToListAsync(ct);

        var logs = await query
            .OrderByDescending(l => l.MaintenanceDate)
            .ThenByDescending(l => l.LogId)
            .ToListAsync(ct);

        return View(logs);
    }

    [HttpGet]
    public async Task<IActionResult> Create(CancellationToken ct)
    {
        ViewData["Title"] = "Tambah Maintenance";
        ViewBag.IsEdit = false;
        ViewBag.Machines = await LoadAvailableMachinesAsync(ct);
        return View(new MaintenanceFormViewModel
        {
            MaintenanceDate = DateOnly.FromDateTime(clock.Now)
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(MaintenanceFormViewModel vm, CancellationToken ct)
    {
        ViewData["Title"] = "Tambah Maintenance";
        ViewBag.IsEdit = false;
        ViewBag.Machines = await LoadAvailableMachinesAsync(ct);
        vm.Description = (vm.Description ?? string.Empty).Trim();

        if (!ModelState.IsValid)
        {
            return View(vm);
        }

        try
        {
            var log = await machines.OpenMaintenanceAsync(
                vm.MachineId,
                vm.MaintenanceDate,
                vm.Description,
                vm.Cost,
                ct);

            TempData["Success"] = "Log maintenance berhasil dibuka. Mesin ditandai dalam perbaikan.";
            return RedirectToAction(nameof(Edit), new { id = log.LogId });
        }
        catch (BusinessRuleException ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            return View(vm);
        }
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken ct)
    {
        var log = await db.MaintenanceLogs.AsNoTracking()
            .Include(l => l.Machine)
            .FirstOrDefaultAsync(l => l.LogId == id, ct);

        if (log is null)
        {
            return NotFound();
        }

        ViewData["Title"] = "Edit Maintenance";
        PopulateEditLookups(log.Machine);
        return View(ToForm(log));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, MaintenanceFormViewModel vm, CancellationToken ct)
    {
        if (id != vm.LogId)
        {
            return NotFound();
        }

        var log = await db.MaintenanceLogs.AsNoTracking()
            .Include(l => l.Machine)
            .FirstOrDefaultAsync(l => l.LogId == id, ct);

        if (log is null)
        {
            return NotFound();
        }

        ViewData["Title"] = "Edit Maintenance";
        PopulateEditLookups(log.Machine);
        vm.MachineId = log.MachineId;
        vm.Description = (vm.Description ?? string.Empty).Trim();

        if (!ModelState.IsValid)
        {
            return View(vm);
        }

        try
        {
            await machines.UpdateMaintenanceAsync(
                id,
                vm.MaintenanceDate,
                vm.Description,
                vm.Cost,
                vm.Status,
                ct);

            TempData["Success"] = "Log maintenance berhasil diperbarui.";
            return RedirectToAction(nameof(Index));
        }
        catch (BusinessRuleException ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            return View(vm);
        }
    }

    [HttpGet]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var log = await db.MaintenanceLogs.AsNoTracking()
            .Include(l => l.Machine)
            .FirstOrDefaultAsync(l => l.LogId == id, ct);

        if (log is null)
        {
            return NotFound();
        }

        ViewData["Title"] = "Hapus Maintenance";
        return View(log);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id, CancellationToken ct)
    {
        try
        {
            await machines.DeleteMaintenanceAsync(id, ct);
            TempData["Success"] = "Log maintenance berhasil dihapus.";
        }
        catch (BusinessRuleException ex)
        {
            TempData["Error"] = ex.Message;
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Close(int id, CancellationToken ct)
    {
        try
        {
            await machines.CloseMaintenanceAsync(id, ct);
            TempData["Success"] = "Log maintenance ditutup. Mesin kembali tersedia bila tidak ada perbaikan lain.";
        }
        catch (BusinessRuleException ex)
        {
            TempData["Error"] = ex.Message;
        }

        return RedirectToAction(nameof(Index));
    }

    private Task<List<Machine>> LoadAvailableMachinesAsync(CancellationToken ct) =>
        db.Machines.AsNoTracking()
            .Where(m => m.Status == MachineStatus.Available)
            .OrderBy(m => m.MachineCode)
            .ToListAsync(ct);

    private void PopulateEditLookups(Machine machine)
    {
        ViewBag.IsEdit = true;
        ViewBag.MachineLabel = $"{machine.MachineCode} - {Labels.MachineTypeLabel(machine.Type)}";
    }

    private static MaintenanceFormViewModel ToForm(MaintenanceLog log) => new()
    {
        LogId = log.LogId,
        MachineId = log.MachineId,
        MaintenanceDate = log.MaintenanceDate,
        Description = log.Description,
        Cost = log.Cost,
        Status = log.Status
    };
}

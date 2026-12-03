using LaundrySelfService.Data;
using LaundrySelfService.Models;
using LaundrySelfService.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LaundrySelfService.Controllers;

[Authorize(Roles = "Admin")]
public class LayananController(AppDbContext db) : Controller
{
    public async Task<IActionResult> Index(string? q, MachineType? type, CancellationToken ct)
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

        ViewData["Title"] = "Layanan";
        ViewBag.Query = q;
        ViewBag.Type = type?.ToString();

        var services = await query.OrderBy(s => s.Name).ToListAsync(ct);
        return View(services);
    }

    [HttpGet]
    public IActionResult Create()
    {
        ViewData["Title"] = "Tambah Layanan";
        return View(new ServiceFormViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(ServiceFormViewModel vm, CancellationToken ct)
    {
        ViewData["Title"] = "Tambah Layanan";
        Normalise(vm);

        if (!ModelState.IsValid)
        {
            return View(vm);
        }

        db.Services.Add(new Service
        {
            Name = vm.Name,
            MachineType = vm.MachineType,
            DurationMinutes = vm.DurationMinutes,
            Price = vm.Price
        });

        await db.SaveChangesAsync(ct);
        TempData["Success"] = $"Layanan {vm.Name} berhasil ditambahkan.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken ct)
    {
        var service = await db.Services.AsNoTracking().FirstOrDefaultAsync(s => s.ServiceId == id, ct);
        if (service is null)
        {
            return NotFound();
        }

        ViewData["Title"] = "Edit Layanan";
        return View(ToForm(service));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, ServiceFormViewModel vm, CancellationToken ct)
    {
        if (id != vm.ServiceId)
        {
            return NotFound();
        }

        var service = await db.Services.FirstOrDefaultAsync(s => s.ServiceId == id, ct);
        if (service is null)
        {
            return NotFound();
        }

        ViewData["Title"] = "Edit Layanan";
        Normalise(vm);

        if (!ModelState.IsValid)
        {
            return View(vm);
        }

        service.Name = vm.Name;
        service.MachineType = vm.MachineType;
        service.DurationMinutes = vm.DurationMinutes;
        service.Price = vm.Price;

        await db.SaveChangesAsync(ct);
        TempData["Success"] = $"Layanan {service.Name} berhasil diperbarui.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var service = await db.Services.AsNoTracking().FirstOrDefaultAsync(s => s.ServiceId == id, ct);
        if (service is null)
        {
            return NotFound();
        }

        ViewData["Title"] = "Hapus Layanan";
        ViewBag.HasTransactions = await db.Transactions.AnyAsync(t => t.ServiceId == id, ct);
        return View(service);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id, CancellationToken ct)
    {
        var service = await db.Services.FirstOrDefaultAsync(s => s.ServiceId == id, ct);
        if (service is null)
        {
            return NotFound();
        }

        if (await db.Transactions.AnyAsync(t => t.ServiceId == id, ct))
        {
            TempData["Error"] = $"Layanan {service.Name} tidak dapat dihapus karena sudah dipakai pada transaksi.";
            return RedirectToAction(nameof(Index));
        }

        db.Services.Remove(service);
        await db.SaveChangesAsync(ct);
        TempData["Success"] = $"Layanan {service.Name} berhasil dihapus.";
        return RedirectToAction(nameof(Index));
    }

    private static void Normalise(ServiceFormViewModel vm)
    {
        vm.Name = vm.Name.Trim();
    }

    private static ServiceFormViewModel ToForm(Service service) => new()
    {
        ServiceId = service.ServiceId,
        Name = service.Name,
        MachineType = service.MachineType,
        DurationMinutes = service.DurationMinutes,
        Price = service.Price
    };
}

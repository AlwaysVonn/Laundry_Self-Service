using LaundrySelfService.Data;
using LaundrySelfService.Models;
using LaundrySelfService.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LaundrySelfService.Controllers;

[Authorize]
public class PelangganController(AppDbContext db) : Controller
{
    private const int HistoryLimit = 20;

    public async Task<IActionResult> Index(
        string? q,
        string? sort,
        int page = 1,
        CancellationToken ct = default)
    {
        var query = db.Customers.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim().ToLowerInvariant();
            query = query.Where(c =>
                c.FullName.ToLower().Contains(term) ||
                c.Phone.Contains(term));
        }

        var sortKey = NormalizeSort(sort);
        query = sortKey switch
        {
            "name_desc" => query.OrderByDescending(c => c.FullName).ThenBy(c => c.CustomerId),
            "phone_asc" => query.OrderBy(c => c.Phone).ThenBy(c => c.FullName),
            "phone_desc" => query.OrderByDescending(c => c.Phone).ThenBy(c => c.FullName),
            _ => query.OrderBy(c => c.FullName).ThenBy(c => c.CustomerId)
        };

        ViewData["Title"] = "Pelanggan";
        ViewBag.Query = q;
        ViewBag.Sort = sortKey;

        var customers = await query.ToPagedResultAsync(page, QueryableExtensions.DefaultPageSize, ct);
        return View(customers);
    }

    [HttpGet]
    public IActionResult Create()
    {
        ViewData["Title"] = "Tambah Pelanggan";
        return View(new CustomerFormViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CustomerFormViewModel vm, CancellationToken ct)
    {
        ViewData["Title"] = "Tambah Pelanggan";
        Normalise(vm);

        if (!ModelState.IsValid)
        {
            return View(vm);
        }

        db.Customers.Add(new Customer
        {
            FullName = vm.FullName,
            Phone = vm.Phone,
            Email = string.IsNullOrWhiteSpace(vm.Email) ? null : vm.Email
        });

        await db.SaveChangesAsync(ct);
        TempData["Success"] = $"Pelanggan {vm.FullName} berhasil ditambahkan.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken ct)
    {
        var customer = await db.Customers.AsNoTracking().FirstOrDefaultAsync(c => c.CustomerId == id, ct);
        if (customer is null)
        {
            return NotFound();
        }

        ViewData["Title"] = "Edit Pelanggan";
        var vm = ToForm(customer);
        vm.History = await LoadHistoryAsync(id, ct);
        return View(vm);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, CustomerFormViewModel vm, CancellationToken ct)
    {
        if (id != vm.CustomerId)
        {
            return NotFound();
        }

        var customer = await db.Customers.FirstOrDefaultAsync(c => c.CustomerId == id, ct);
        if (customer is null)
        {
            return NotFound();
        }

        ViewData["Title"] = "Edit Pelanggan";
        Normalise(vm);

        if (!ModelState.IsValid)
        {
            vm.History = await LoadHistoryAsync(id, ct);
            return View(vm);
        }

        customer.FullName = vm.FullName;
        customer.Phone = vm.Phone;
        customer.Email = string.IsNullOrWhiteSpace(vm.Email) ? null : vm.Email;

        await db.SaveChangesAsync(ct);
        TempData["Success"] = $"Pelanggan {customer.FullName} berhasil diperbarui.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var customer = await db.Customers.AsNoTracking().FirstOrDefaultAsync(c => c.CustomerId == id, ct);
        if (customer is null)
        {
            return NotFound();
        }

        ViewData["Title"] = "Hapus Pelanggan";
        ViewBag.IsGuest = IsGuest(customer);
        ViewBag.HasTransactions = await db.Transactions.AnyAsync(t => t.CustomerId == id, ct);
        return View(customer);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id, CancellationToken ct)
    {
        var customer = await db.Customers.FirstOrDefaultAsync(c => c.CustomerId == id, ct);
        if (customer is null)
        {
            return NotFound();
        }

        if (IsGuest(customer))
        {
            TempData["Error"] = "Pelanggan Guest adalah data sistem dan tidak dapat dihapus.";
            return RedirectToAction(nameof(Index));
        }

        if (await db.Transactions.AnyAsync(t => t.CustomerId == id, ct))
        {
            TempData["Error"] = $"Pelanggan {customer.FullName} tidak dapat dihapus karena sudah memiliki riwayat transaksi.";
            return RedirectToAction(nameof(Index));
        }

        db.Customers.Remove(customer);
        await db.SaveChangesAsync(ct);
        TempData["Success"] = $"Pelanggan {customer.FullName} berhasil dihapus.";
        return RedirectToAction(nameof(Index));
    }

    private async Task<IReadOnlyList<Transaction>> LoadHistoryAsync(int customerId, CancellationToken ct)
        => await db.Transactions
            .AsNoTracking()
            .Include(t => t.Service)
            .Include(t => t.Machine)
            .Where(t => t.CustomerId == customerId)
            .OrderByDescending(t => t.StartTime)
            .Take(HistoryLimit)
            .ToListAsync(ct);

    private static string NormalizeSort(string? sort) =>
        sort?.Trim().ToLowerInvariant() switch
        {
            "name_desc" => "name_desc",
            "phone_asc" => "phone_asc",
            "phone_desc" => "phone_desc",
            _ => "name_asc"
        };

    // The seeded Guest record is what walk-in transactions attach to, so it must survive.
    private static bool IsGuest(Customer customer) =>
        customer.Phone == "-" ||
        string.Equals(customer.FullName, "Guest", StringComparison.OrdinalIgnoreCase);

    private static void Normalise(CustomerFormViewModel vm)
    {
        vm.FullName = vm.FullName.Trim();
        vm.Phone = vm.Phone.Trim();
        vm.Email = vm.Email?.Trim();
    }

    private static CustomerFormViewModel ToForm(Customer customer) => new()
    {
        CustomerId = customer.CustomerId,
        FullName = customer.FullName,
        Phone = customer.Phone,
        Email = customer.Email
    };
}

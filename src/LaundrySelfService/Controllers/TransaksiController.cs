using System.Security.Claims;
using LaundrySelfService.Data;
using LaundrySelfService.Models;
using LaundrySelfService.Services;
using LaundrySelfService.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LaundrySelfService.Controllers;

[Authorize]
public class TransaksiController(AppDbContext db, TransactionService transactions) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Create(CancellationToken ct)
    {
        ViewData["Title"] = "Transaksi Baru";
        return View(await PopulateAsync(new NewTransactionViewModel(), ct));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(NewTransactionViewModel form, CancellationToken ct)
    {
        ViewData["Title"] = "Transaksi Baru";

        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
        {
            return Redirect("/login");
        }

        if (form.CustomerId is null)
        {
            ModelState.AddModelError(nameof(form.CustomerId), "Pelanggan wajib dipilih.");
        }
        else if (!await db.Customers.AnyAsync(c => c.CustomerId == form.CustomerId, ct))
        {
            ModelState.AddModelError(nameof(form.CustomerId), "Pelanggan tidak ditemukan.");
        }

        if (form.MachineId is null)
        {
            ModelState.AddModelError(nameof(form.MachineId), "Mesin wajib dipilih.");
        }

        if (form.ServiceId is null)
        {
            ModelState.AddModelError(nameof(form.ServiceId), "Layanan wajib dipilih.");
        }

        if (!ModelState.IsValid)
        {
            return View(await PopulateAsync(form, ct));
        }

        try
        {
            var items = form.Items
                .Where(i => i.ProductId > 0)
                .Select(i => new NewTransactionItem(i.ProductId, i.Quantity))
                .ToList();

            var payment = form.PaymentAmount is > 0
                ? new PaymentInput(form.PaymentMethod, form.PaymentAmount.Value)
                : null;

            var result = await transactions.CreateAsync(new NewTransactionRequest(
                form.CustomerId!.Value,
                form.MachineId!.Value,
                form.ServiceId!.Value,
                userId,
                items,
                payment), ct);

            TempData["Success"] = $"Transaksi {result.Code} berhasil dibuat.";
            return RedirectToAction(nameof(Details), new { id = result.TransactionId });
        }
        catch (BusinessRuleException ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            return View(await PopulateAsync(form, ct));
        }
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id, CancellationToken ct)
    {
        var transaction = await db.Transactions
            .AsNoTracking()
            .AsSplitQuery()
            .Include(t => t.Customer)
            .Include(t => t.Machine)
            .Include(t => t.Service)
            .Include(t => t.User)
            .Include(t => t.Items).ThenInclude(i => i.Product)
            .Include(t => t.Payments)
            .SingleOrDefaultAsync(t => t.TransactionId == id, ct);

        if (transaction is null)
        {
            return NotFound();
        }

        ViewData["Title"] = $"Transaksi {transaction.TransactionCode}";
        return View(new TransactionDetailViewModel { Transaction = transaction });
    }

    [HttpGet("/transaksi/{id:int}/struk")]
    public async Task<IActionResult> Receipt(int id, CancellationToken ct)
    {
        var transaction = await db.Transactions
            .AsNoTracking()
            .AsSplitQuery()
            .Include(t => t.Customer)
            .Include(t => t.Machine)
            .Include(t => t.Service)
            .Include(t => t.User)
            .Include(t => t.Items).ThenInclude(i => i.Product)
            .Include(t => t.Payments)
            .SingleOrDefaultAsync(t => t.TransactionId == id, ct);

        if (transaction is null)
        {
            return NotFound();
        }

        ViewData["Title"] = $"Struk {transaction.TransactionCode}";
        return View(new TransactionDetailViewModel { Transaction = transaction });
    }

    private async Task<NewTransactionViewModel> PopulateAsync(NewTransactionViewModel vm, CancellationToken ct)
    {
        vm.Customers = await db.Customers.AsNoTracking()
            .OrderBy(c => c.FullName)
            .Select(c => new CustomerOption(c.CustomerId, c.FullName, c.Phone))
            .ToListAsync(ct);

        var machines = await db.Machines.AsNoTracking()
            .Where(m => m.Status == MachineStatus.Available)
            .OrderBy(m => m.MachineCode)
            .ToListAsync(ct);
        vm.Machines = machines
            .Select(m => new MachineOption(m.MachineId, m.MachineCode, m.Type.ToString(), Labels.MachineTypeLabel(m.Type)))
            .ToList();

        var services = await db.Services.AsNoTracking().OrderBy(s => s.Name).ToListAsync(ct);
        vm.Services = services
            .Select(s => new ServiceOption(
                s.ServiceId, s.Name, s.MachineType.ToString(), s.DurationMinutes, s.Price))
            .ToList();

        var products = await db.Products.AsNoTracking()
            .Where(p => p.StockQty > 0)
            .OrderBy(p => p.Name)
            .ToListAsync(ct);
        vm.Products = products
            .Select(p => new ProductOption(p.ProductId, p.Name, p.UnitPrice, p.StockQty))
            .ToList();

        return vm;
    }
}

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
public class TransaksiController(
    AppDbContext db,
    TransactionService transactions,
    PaymentService payments,
    IQrCodeService qrCodes,
    IConfiguration configuration) : Controller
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
    public async Task<IActionResult> Index(
        DateTime? from,
        DateTime? to,
        int? customerId,
        int? machineId,
        string? paymentStatus,
        TransactionStatus? status,
        string? sort,
        int page = 1,
        CancellationToken ct = default)
    {
        var vm = new TransactionListViewModel
        {
            From = from,
            To = to,
            CustomerId = customerId,
            MachineId = machineId,
            PaymentStatus = NormalizePaymentStatus(paymentStatus),
            Status = status,
            Sort = string.IsNullOrWhiteSpace(sort) ? "date_desc" : sort,
            Page = Math.Max(1, page)
        };

        var query = db.Transactions.AsNoTracking();

        if (vm.From.HasValue)
        {
            var start = vm.From.Value.Date;
            query = query.Where(t => t.StartTime >= start);
        }

        if (vm.To.HasValue)
        {
            var end = vm.To.Value.Date.AddDays(1);
            query = query.Where(t => t.StartTime < end);
        }

        if (vm.CustomerId.HasValue)
        {
            query = query.Where(t => t.CustomerId == vm.CustomerId.Value);
        }

        if (vm.MachineId.HasValue)
        {
            query = query.Where(t => t.MachineId == vm.MachineId.Value);
        }

        if (vm.Status.HasValue)
        {
            query = query.Where(t => t.Status == vm.Status.Value);
        }

        query = vm.PaymentStatus switch
        {
            "unpaid" => query.Where(t =>
                (t.Payments.Select(p => (decimal?)p.AmountPaid).Sum() ?? 0m) <= 0m),
            "partial" => query.Where(t =>
                (t.Payments.Select(p => (decimal?)p.AmountPaid).Sum() ?? 0m) > 0m
                && (t.Payments.Select(p => (decimal?)p.AmountPaid).Sum() ?? 0m) < t.TotalPrice),
            "paid" => query.Where(t =>
                (t.Payments.Select(p => (decimal?)p.AmountPaid).Sum() ?? 0m) > 0m
                && (t.Payments.Select(p => (decimal?)p.AmountPaid).Sum() ?? 0m) >= t.TotalPrice),
            _ => query
        };

        vm.TotalItems = await query.CountAsync(ct);
        vm.Page = Math.Min(vm.Page, vm.TotalPages);

        query = vm.Sort switch
        {
            "date_asc" => query.OrderBy(t => t.StartTime).ThenBy(t => t.TransactionId),
            "total_desc" => query.OrderByDescending(t => t.TotalPrice).ThenByDescending(t => t.TransactionId),
            "total_asc" => query.OrderBy(t => t.TotalPrice).ThenBy(t => t.TransactionId),
            _ => query.OrderByDescending(t => t.StartTime).ThenByDescending(t => t.TransactionId)
        };

        vm.Items = await query
            .Skip((vm.Page - 1) * vm.PageSize)
            .Take(vm.PageSize)
            .Select(t => new TransactionListItem(
                t.TransactionId,
                t.TransactionCode,
                t.StartTime,
                t.Customer.FullName,
                t.Machine.MachineCode,
                t.TotalPrice,
                t.Payments.Select(p => (decimal?)p.AmountPaid).Sum() ?? 0m,
                t.Status))
            .ToListAsync(ct);

        vm.Customers = await db.Customers.AsNoTracking()
            .OrderBy(c => c.FullName)
            .Select(c => new CustomerOption(c.CustomerId, c.FullName, c.Phone))
            .ToListAsync(ct);

        vm.Machines = await db.Machines.AsNoTracking()
            .OrderBy(m => m.MachineCode)
            .Select(m => new MachineOption(m.MachineId, m.MachineCode, m.Type.ToString(), Labels.MachineTypeLabel(m.Type)))
            .ToListAsync(ct);

        ViewData["Title"] = "Riwayat Transaksi";
        return View(vm);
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

        var configuredBase = configuration["Shop:PublicBaseUrl"];
        var baseUrl = string.IsNullOrWhiteSpace(configuredBase)
            ? $"{Request.Scheme}://{Request.Host}"
            : configuredBase.TrimEnd('/');
        var statusUrl = $"{baseUrl}/status/{Uri.EscapeDataString(transaction.TransactionCode)}";

        return View(new TransactionDetailViewModel
        {
            Transaction = transaction,
            StatusUrl = statusUrl,
            StatusQrDataUri = qrCodes.ToPngDataUri(statusUrl)
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Pay(int id, PaymentMethod method, decimal amount, CancellationToken ct)
    {
        try
        {
            var result = await payments.AddAsync(id, method, amount, ct);
            TempData["Success"] = result.Change > 0
                ? $"Pembayaran dicatat. Kembalian {Labels.Rupiah(result.Change)}. Status: {result.Status}."
                : $"Pembayaran dicatat. Status: {result.Status}.";
        }
        catch (BusinessRuleException ex)
        {
            TempData["Error"] = ex.Message;
        }

        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Finish(int id, CancellationToken ct)
    {
        try
        {
            await transactions.FinishAsync(id, ct);
            TempData["Success"] = "Transaksi ditandai selesai dan mesin kembali tersedia.";
        }
        catch (BusinessRuleException ex)
        {
            TempData["Error"] = ex.Message;
        }

        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(int id, CancellationToken ct)
    {
        try
        {
            await transactions.CancelAsync(id, ct);
            TempData["Success"] = "Transaksi dibatalkan, stok dan mesin dikembalikan.";
        }
        catch (BusinessRuleException ex)
        {
            TempData["Error"] = ex.Message;
        }

        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpGet]
    public async Task<IActionResult> EditItems(int id, CancellationToken ct)
    {
        var transaction = await db.Transactions
            .AsNoTracking()
            .Include(t => t.Service)
            .Include(t => t.Items)
            .SingleOrDefaultAsync(t => t.TransactionId == id, ct);

        if (transaction is null)
        {
            return NotFound();
        }

        if (transaction.Status != TransactionStatus.Running)
        {
            TempData["Error"] = "Add-on hanya dapat diubah pada transaksi berjalan.";
            return RedirectToAction(nameof(Details), new { id });
        }

        var vm = new EditTransactionItemsViewModel
        {
            TransactionId = transaction.TransactionId,
            Version = transaction.Version,
            Code = transaction.TransactionCode,
            ServicePrice = transaction.Service.Price,
            Items = transaction.Items
                .Select(i => new TransactionItemInput { ProductId = i.ProductId, Quantity = i.Quantity })
                .ToList()
        };

        await FillProductsAsync(vm, ct);
        ViewData["Title"] = $"Edit Add-on {vm.Code}";
        return View(vm);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditItems(EditTransactionItemsViewModel form, CancellationToken ct)
    {
        var transaction = await db.Transactions
            .AsNoTracking()
            .Include(t => t.Service)
            .SingleOrDefaultAsync(t => t.TransactionId == form.TransactionId, ct);

        if (transaction is null)
        {
            return NotFound();
        }

        form.Code = transaction.TransactionCode;
        form.ServicePrice = transaction.Service.Price;
        form.Items = form.Items.Where(i => i.ProductId > 0).ToList();

        try
        {
            await transactions.UpdateItemsAsync(
                form.TransactionId,
                form.Items.Select(i => new NewTransactionItem(i.ProductId, i.Quantity)).ToList(),
                form.Version,
                ct);

            TempData["Success"] = "Add-on transaksi berhasil diperbarui.";
            return RedirectToAction(nameof(Details), new { id = form.TransactionId });
        }
        catch (BusinessRuleException ex)
        {
            // On a concurrency clash the fresh token lets a retry succeed.
            form.Version = transaction.Version;
            ModelState.AddModelError(string.Empty, ex.Message);
            await FillProductsAsync(form, ct);
            ViewData["Title"] = $"Edit Add-on {form.Code}";
            return View(form);
        }
    }

    private static string NormalizePaymentStatus(string? value) =>
        value?.Trim().ToLowerInvariant() switch
        {
            "unpaid" => "unpaid",
            "partial" => "partial",
            "paid" => "paid",
            _ => "all"
        };

    private async Task FillProductsAsync(EditTransactionItemsViewModel vm, CancellationToken ct)
    {
        var products = await db.Products.AsNoTracking().OrderBy(p => p.Name).ToListAsync(ct);
        vm.Products = products
            .Select(p => new ProductOption(p.ProductId, p.Name, p.UnitPrice, p.StockQty))
            .ToList();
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

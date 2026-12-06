using LaundrySelfService.Data;
using LaundrySelfService.Models;
using LaundrySelfService.Services;
using LaundrySelfService.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace LaundrySelfService.Controllers;

[AllowAnonymous]
[EnableRateLimiting("public-read")]
public class StatusController(AppDbContext db, IClock clock) : Controller
{
    [HttpGet("/status")]
    public IActionResult Index(string? code)
    {
        if (!string.IsNullOrWhiteSpace(code))
        {
            return RedirectToAction(nameof(Details), new { code = Normalize(code) });
        }

        ViewData["Title"] = "Cek Status Transaksi";
        return View();
    }

    [HttpGet("/status/{code}")]
    public async Task<IActionResult> Details(string code, CancellationToken ct)
    {
        var normalized = Normalize(code);

        var transaction = await db.Transactions
            .AsNoTracking()
            .Include(t => t.Machine)
            .Include(t => t.Service)
            .Include(t => t.Payments)
            .SingleOrDefaultAsync(t => t.TransactionCode == normalized, ct);

        ViewData["Title"] = "Cek Status Transaksi";

        if (transaction is null)
        {
            ViewData["Code"] = normalized;
            ViewData["NotFound"] =
                "Kode transaksi tidak ditemukan. Periksa kembali kode yang tertera pada struk Anda.";
            return View("Index");
        }

        var now = clock.Now;
        var isRunning = transaction.Status == TransactionStatus.Running;
        var remainingMinutes = isRunning
            ? (int)Math.Ceiling((transaction.EndTime - now).TotalMinutes)
            : (int?)null;

        var paid = transaction.Payments.Sum(p => p.AmountPaid);

        return View(new PublicStatusViewModel
        {
            Code = transaction.TransactionCode,
            MachineCode = transaction.Machine.MachineCode,
            MachineType = transaction.Machine.Type,
            ServiceName = transaction.Service.Name,
            StartTime = transaction.StartTime,
            EndTime = transaction.EndTime,
            Status = transaction.Status,
            PaymentStatus = PaymentService.StatusFor(transaction.TotalPrice, paid),
            RemainingMinutes = remainingMinutes,
            IsOverdue = remainingMinutes < 0
        });
    }

    private static string Normalize(string? code) =>
        (code ?? string.Empty).Trim().ToUpperInvariant();
}

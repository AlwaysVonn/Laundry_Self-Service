using System.Globalization;
using System.Text;
using LaundrySelfService.Models;
using LaundrySelfService.Services;
using LaundrySelfService.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LaundrySelfService.Controllers;

[Authorize(Roles = "Admin")]
public class LaporanController(ReportService reports, IClock clock) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(DateOnly? from, DateOnly? to, CancellationToken ct)
    {
        var (start, end) = ResolveRange(from, to);
        ViewData["Title"] = "Laporan";
        return View(await reports.GetAsync(start, end, ct));
    }

    [HttpGet]
    public async Task<IActionResult> ExportRevenue(DateOnly? from, DateOnly? to, CancellationToken ct)
    {
        var (start, end) = ResolveRange(from, to);
        var report = await reports.GetAsync(start, end, ct);

        var rows = report.RevenueByDay
            .Select(r => new[]
            {
                r.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                r.TransactionCount.ToString(CultureInfo.InvariantCulture),
                r.Revenue.ToString("0.00", CultureInfo.InvariantCulture)
            })
            .ToList();

        return Csv(
            $"laporan-pendapatan-{start:yyyyMMdd}-{end:yyyyMMdd}.csv",
            new[] { "Tanggal", "Jumlah Transaksi", "Pendapatan" },
            rows);
    }

    [HttpGet]
    public async Task<IActionResult> ExportMachineUsage(DateOnly? from, DateOnly? to, CancellationToken ct)
    {
        var (start, end) = ResolveRange(from, to);
        var report = await reports.GetAsync(start, end, ct);

        var rows = report.MachineUsage
            .Select(r => new[]
            {
                r.MachineCode,
                r.MachineType,
                r.UsageCount.ToString(CultureInfo.InvariantCulture),
                r.Revenue.ToString("0.00", CultureInfo.InvariantCulture)
            })
            .ToList();

        return Csv(
            $"laporan-pemakaian-mesin-{start:yyyyMMdd}-{end:yyyyMMdd}.csv",
            new[] { "Mesin", "Tipe", "Jumlah Pemakaian", "Pendapatan" },
            rows);
    }

    [HttpGet]
    public async Task<IActionResult> ExportPaymentMethods(DateOnly? from, DateOnly? to, CancellationToken ct)
    {
        var (start, end) = ResolveRange(from, to);
        var report = await reports.GetAsync(start, end, ct);

        var rows = report.PaymentMethods
            .Select(r => new[]
            {
                Labels.PaymentMethodLabel(r.Method),
                r.PaymentCount.ToString(CultureInfo.InvariantCulture),
                r.Total.ToString("0.00", CultureInfo.InvariantCulture)
            })
            .ToList();

        return Csv(
            $"laporan-metode-bayar-{start:yyyyMMdd}-{end:yyyyMMdd}.csv",
            new[] { "Metode Bayar", "Jumlah Pembayaran", "Total" },
            rows);
    }

    [HttpGet]
    public async Task<IActionResult> ExportCashiers(DateOnly? from, DateOnly? to, CancellationToken ct)
    {
        var (start, end) = ResolveRange(from, to);
        var report = await reports.GetAsync(start, end, ct);

        var rows = report.Cashiers
            .Select(r => new[]
            {
                r.FullName,
                r.Username,
                r.TransactionCount.ToString(CultureInfo.InvariantCulture),
                r.PaymentCount.ToString(CultureInfo.InvariantCulture),
                r.TotalCollected.ToString("0.00", CultureInfo.InvariantCulture)
            })
            .ToList();

        return Csv(
            $"laporan-kasir-{start:yyyyMMdd}-{end:yyyyMMdd}.csv",
            new[] { "Kasir", "Username", "Jumlah Transaksi", "Jumlah Pembayaran", "Total Diterima" },
            rows);
    }

    private (DateOnly From, DateOnly To) ResolveRange(DateOnly? from, DateOnly? to)
    {
        var today = DateOnly.FromDateTime(clock.Now);
        var start = from ?? new DateOnly(today.Year, today.Month, 1);
        var end = to ?? today;

        return start > end ? (end, start) : (start, end);
    }

    private static FileContentResult Csv(string fileName, string[] header, IReadOnlyList<string[]> rows)
    {
        var sb = new StringBuilder();
        sb.AppendLine(string.Join(',', header.Select(Escape)));
        foreach (var row in rows)
        {
            sb.AppendLine(string.Join(',', row.Select(Escape)));
        }

        var bytes = Encoding.UTF8.GetBytes("\uFEFF" + sb);
        return new FileContentResult(bytes, "text/csv; charset=utf-8")
        {
            FileDownloadName = fileName
        };
    }

    private static string Escape(string value)
    {
        if (!value.Contains(',') && !value.Contains('"') && !value.Contains('\n') && !value.Contains('\r'))
        {
            return value;
        }

        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }
}

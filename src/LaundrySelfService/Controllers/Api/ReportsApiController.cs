using LaundrySelfService.Models;
using LaundrySelfService.Services;
using LaundrySelfService.ViewModels;
using LaundrySelfService.ViewModels.Api;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LaundrySelfService.Controllers.Api;

/// <summary>
/// Read-only reporting endpoints. The default range is the current month up to
/// today; revenue and cashier figures only count Admin-facing financial data.
/// </summary>
[Route("api/v1/reports")]
[Authorize(Roles = "Admin")]
public class ReportsApiController(ReportService reports, IClock clock) : ApiControllerBase
{
    [HttpGet("revenue")]
    public async Task<ActionResult<RevenueReportDto>> Revenue(
        DateOnly? from,
        DateOnly? to,
        CancellationToken ct)
    {
        var (report, start, end) = await LoadAsync(from, to, ct);

        return Ok(new RevenueReportDto(
            start,
            end,
            report.RevenueByDay
                .Select(r => new RevenueReportRowDto(r.Date, r.TransactionCount, r.Revenue))
                .ToList(),
            report.RevenueByDay.Sum(r => r.Revenue),
            report.RevenueByDay.Sum(r => r.TransactionCount)));
    }

    [HttpGet("machine-usage")]
    public async Task<ActionResult<MachineUsageReportDto>> MachineUsage(
        DateOnly? from,
        DateOnly? to,
        CancellationToken ct)
    {
        var (report, start, end) = await LoadAsync(from, to, ct);

        return Ok(new MachineUsageReportDto(
            start,
            end,
            report.MachineUsage
                .Select(r => new MachineUsageReportRowDto(
                    r.MachineCode,
                    r.MachineType,
                    r.UsageCount,
                    r.Revenue))
                .ToList(),
            report.MachineUsage.Sum(r => r.UsageCount)));
    }

    [HttpGet("payment-methods")]
    public async Task<ActionResult<PaymentMethodReportDto>> PaymentMethods(
        DateOnly? from,
        DateOnly? to,
        CancellationToken ct)
    {
        var (report, start, end) = await LoadAsync(from, to, ct);

        return Ok(new PaymentMethodReportDto(
            start,
            end,
            report.PaymentMethods
                .Select(r => new PaymentMethodReportRowDto(
                    r.Method.ToString(),
                    Labels.PaymentMethodLabel(r.Method),
                    r.PaymentCount,
                    r.Total))
                .ToList(),
            report.PaymentMethods.Sum(r => r.Total),
            report.PaymentMethods.Sum(r => r.PaymentCount)));
    }

    [HttpGet("cashier-summary")]
    public async Task<ActionResult<CashierSummaryReportDto>> CashierSummary(
        DateOnly? from,
        DateOnly? to,
        CancellationToken ct)
    {
        var (report, start, end) = await LoadAsync(from, to, ct);

        return Ok(new CashierSummaryReportDto(
            start,
            end,
            report.Cashiers
                .Select(r => new CashierReportRowDto(
                    r.UserId,
                    r.FullName,
                    r.Username,
                    r.TransactionCount,
                    r.PaymentCount,
                    r.TotalCollected))
                .ToList()));
    }

    private async Task<(ReportViewModel Report, DateOnly From, DateOnly To)> LoadAsync(
        DateOnly? from,
        DateOnly? to,
        CancellationToken ct)
    {
        var (start, end) = ResolveRange(from, to);
        var report = await reports.GetAsync(start, end, ct);
        return (report, start, end);
    }

    private (DateOnly From, DateOnly To) ResolveRange(DateOnly? from, DateOnly? to)
    {
        var today = DateOnly.FromDateTime(clock.Now);
        var start = from ?? new DateOnly(today.Year, today.Month, 1);
        var end = to ?? today;

        return end < start ? (end, start) : (start, end);
    }
}

using LaundrySelfService.Services;
using LaundrySelfService.ViewModels;
using LaundrySelfService.ViewModels.Api;
using Microsoft.AspNetCore.Mvc;

namespace LaundrySelfService.Controllers.Api;

/// <summary>Read-only dashboard summary consumed by the auto-refreshing dashboard page.</summary>
[Route("api/v1/dashboard")]
public class DashboardApiController(DashboardService dashboard) : ApiControllerBase
{
    [HttpGet("summary")]
    public async Task<ActionResult<DashboardSummaryDto>> Summary(CancellationToken ct)
    {
        var model = await dashboard.GetAsync(ct);
        return Ok(ToDto(model));
    }

    private static DashboardSummaryDto ToDto(DashboardViewModel model) => new(
        model.AvailableMachines,
        model.InUseMachines,
        model.OutOfServiceMachines,
        model.TodayTransactions,
        model.TodayRevenue,
        model.Running
            .Select(r => new RunningTransactionDto(
                r.TransactionId,
                r.Code,
                r.CustomerName,
                r.MachineCode,
                r.EndTime,
                r.RemainingMinutes,
                r.IsOverdue))
            .ToList(),
        model.LowStock
            .Select(p => new LowStockDto(p.ProductId, p.Name, p.StockQty, p.MinStock))
            .ToList(),
        model.ServiceReminders
            .Select(r => new ServiceReminderDto(
                r.MachineId,
                r.MachineCode,
                r.LastServiceDate,
                r.DaysSinceService))
            .ToList(),
        model.RevenueLast7Days
            .Select(r => new DailyRevenuePointDto(r.Date, r.Revenue))
            .ToList(),
        model.TopMachinesLast30Days
            .Select(m => new MachineUsagePointDto(m.MachineCode, m.UsageCount))
            .ToList());
}

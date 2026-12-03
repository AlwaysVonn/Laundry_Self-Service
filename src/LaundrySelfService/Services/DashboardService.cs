using LaundrySelfService.Data;
using LaundrySelfService.Models;
using LaundrySelfService.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace LaundrySelfService.Services;

public class DashboardService(AppDbContext db, IClock clock)
{
    public async Task<DashboardViewModel> GetAsync(CancellationToken ct)
    {
        var now = clock.Now;
        var startOfDay = now.Date;
        var startOfTomorrow = startOfDay.AddDays(1);

        var machines = await db.Machines.AsNoTracking().ToListAsync(ct);

        var todayTransactions = await db.Transactions.AsNoTracking()
            .CountAsync(t => t.Status != TransactionStatus.Cancelled
                && t.StartTime >= startOfDay
                && t.StartTime < startOfTomorrow, ct);

        var todayRevenue = await db.Payments.AsNoTracking()
            .Where(p => p.PaidAt >= startOfDay && p.PaidAt < startOfTomorrow)
            .SumAsync(p => (decimal?)p.AmountPaid, ct) ?? 0m;

        var revenueStart = startOfDay.AddDays(-6);
        var revenueRows = await db.Payments.AsNoTracking()
            .Where(p => p.PaidAt >= revenueStart && p.PaidAt < startOfTomorrow)
            .Select(p => new { p.PaidAt, p.AmountPaid })
            .ToListAsync(ct);

        var revenueByDay = revenueRows
            .GroupBy(p => DateOnly.FromDateTime(p.PaidAt))
            .ToDictionary(g => g.Key, g => g.Sum(p => p.AmountPaid));

        var revenueLast7Days = Enumerable.Range(0, 7)
            .Select(offset =>
            {
                var date = DateOnly.FromDateTime(revenueStart).AddDays(offset);
                var amount = revenueByDay.TryGetValue(date, out var value) ? value : 0m;
                return new DailyRevenuePoint(date, amount);
            })
            .ToList();

        var usageStart = startOfDay.AddDays(-30);
        var topMachineRows = await db.Transactions.AsNoTracking()
            .Where(t => t.Status != TransactionStatus.Cancelled
                && t.StartTime >= usageStart
                && t.StartTime < startOfTomorrow)
            .GroupBy(t => t.Machine.MachineCode)
            .Select(g => new { MachineCode = g.Key, UsageCount = g.Count() })
            .OrderByDescending(x => x.UsageCount)
            .ThenBy(x => x.MachineCode)
            .Take(5)
            .ToListAsync(ct);

        var topMachines = topMachineRows
            .Select(x => new MachineUsagePoint(x.MachineCode, x.UsageCount))
            .ToList();

        var runningRows = await db.Transactions.AsNoTracking()
            .Where(t => t.Status == TransactionStatus.Running)
            .Include(t => t.Customer)
            .Include(t => t.Machine)
            .OrderBy(t => t.EndTime)
            .ToListAsync(ct);

        var running = runningRows
            .Select(t =>
            {
                var remaining = (int)Math.Ceiling((t.EndTime - now).TotalMinutes);
                return new RunningTransactionItem(
                    t.TransactionId,
                    t.TransactionCode,
                    t.Customer.FullName,
                    t.Machine.MachineCode,
                    t.EndTime,
                    Math.Max(0, remaining),
                    remaining < 0);
            })
            .ToList();

        var lowStock = await db.Products.AsNoTracking()
            .Where(p => p.StockQty < p.MinStock)
            .OrderBy(p => p.StockQty)
            .Select(p => new LowStockItem(p.ProductId, p.Name, p.StockQty, p.MinStock))
            .ToListAsync(ct);

        var lastDone = await db.MaintenanceLogs.AsNoTracking()
            .Where(l => l.Status == MaintenanceStatus.Done)
            .GroupBy(l => l.MachineId)
            .Select(g => new { MachineId = g.Key, LastDate = g.Max(l => l.MaintenanceDate) })
            .ToDictionaryAsync(x => x.MachineId, x => x.LastDate, ct);

        var today = DateOnly.FromDateTime(now);
        var reminders = machines
            .Select(m =>
            {
                var hasDate = lastDone.TryGetValue(m.MachineId, out var last);
                var days = hasDate ? today.DayNumber - last.DayNumber : (int?)null;
                return new ServiceReminderItem(m.MachineId, m.MachineCode, hasDate ? last : null, days);
            })
            .Where(r => r.DaysSinceService is null || r.DaysSinceService >= 30)
            .OrderByDescending(r => r.DaysSinceService ?? int.MaxValue)
            .ToList();

        return new DashboardViewModel
        {
            AvailableMachines = machines.Count(m => m.Status == MachineStatus.Available),
            InUseMachines = machines.Count(m => m.Status == MachineStatus.InUse),
            OutOfServiceMachines = machines.Count(m => m.Status == MachineStatus.OutOfService),
            TodayTransactions = todayTransactions,
            TodayRevenue = todayRevenue,
            Running = running,
            LowStock = lowStock,
            ServiceReminders = reminders,
            RevenueLast7Days = revenueLast7Days,
            TopMachinesLast30Days = topMachines
        };
    }
}

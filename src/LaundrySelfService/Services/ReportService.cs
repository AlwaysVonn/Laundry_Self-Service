using LaundrySelfService.Data;
using LaundrySelfService.Models;
using LaundrySelfService.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace LaundrySelfService.Services;

public class ReportService(AppDbContext db)
{
    public async Task<ReportViewModel> GetAsync(DateOnly from, DateOnly to, CancellationToken ct)
    {
        var start = from.ToDateTime(TimeOnly.MinValue);
        var end = to.AddDays(1).ToDateTime(TimeOnly.MinValue);

        var payments = await db.Payments.AsNoTracking()
            .Where(p => p.PaidAt >= start && p.PaidAt < end)
            .Select(p => new { p.PaidAt, p.AmountPaid })
            .ToListAsync(ct);

        var revenueByDate = payments
            .GroupBy(p => DateOnly.FromDateTime(p.PaidAt))
            .ToDictionary(g => g.Key, g => g.Sum(p => p.AmountPaid));

        var transactionStarts = await db.Transactions.AsNoTracking()
            .Where(t => t.Status != TransactionStatus.Cancelled
                && t.StartTime >= start
                && t.StartTime < end)
            .Select(t => t.StartTime)
            .ToListAsync(ct);

        var transactionsByDate = transactionStarts
            .GroupBy(DateOnly.FromDateTime)
            .ToDictionary(g => g.Key, g => g.Count());

        var revenueByDay = new List<RevenueReportRow>();
        for (var date = from; date <= to; date = date.AddDays(1))
        {
            revenueByDay.Add(new RevenueReportRow(
                date,
                transactionsByDate.TryGetValue(date, out var count) ? count : 0,
                revenueByDate.TryGetValue(date, out var revenue) ? revenue : 0m));
        }

        var revenueByMachine = await db.Payments.AsNoTracking()
            .Where(p => p.PaidAt >= start && p.PaidAt < end)
            .GroupBy(p => p.Transaction.MachineId)
            .Select(g => new { MachineId = g.Key, Revenue = g.Sum(p => p.AmountPaid) })
            .ToDictionaryAsync(x => x.MachineId, x => x.Revenue, ct);

        var usageRows = await db.Transactions.AsNoTracking()
            .Where(t => t.Status != TransactionStatus.Cancelled
                && t.StartTime >= start
                && t.StartTime < end)
            .GroupBy(t => new { t.MachineId, t.Machine.MachineCode, t.Machine.Type })
            .Select(g => new
            {
                g.Key.MachineId,
                g.Key.MachineCode,
                g.Key.Type,
                UsageCount = g.Count()
            })
            .OrderByDescending(x => x.UsageCount)
            .ThenBy(x => x.MachineCode)
            .ToListAsync(ct);

        var machineUsage = usageRows
            .Select(x => new MachineUsageReportRow(
                x.MachineCode,
                Labels.MachineTypeLabel(x.Type),
                x.UsageCount,
                revenueByMachine.TryGetValue(x.MachineId, out var revenue) ? revenue : 0m))
            .ToList();

        var paymentMethods = await db.Payments.AsNoTracking()
            .Where(p => p.PaidAt >= start && p.PaidAt < end)
            .GroupBy(p => p.Method)
            .Select(g => new
            {
                Method = g.Key,
                PaymentCount = g.Count(),
                Total = g.Sum(p => p.AmountPaid)
            })
            .OrderByDescending(x => x.Total)
            .ThenBy(x => x.Method)
            .ToListAsync(ct);

        var paymentByUser = await db.Payments.AsNoTracking()
            .Where(p => p.PaidAt >= start && p.PaidAt < end)
            .GroupBy(p => p.Transaction.UserId)
            .Select(g => new
            {
                UserId = g.Key,
                PaymentCount = g.Count(),
                Total = g.Sum(p => p.AmountPaid)
            })
            .ToDictionaryAsync(x => x.UserId, ct);

        var transactionsByUser = await db.Transactions.AsNoTracking()
            .Where(t => t.StartTime >= start && t.StartTime < end)
            .GroupBy(t => t.UserId)
            .Select(g => new { UserId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.UserId, x => x.Count, ct);

        var cashierIds = paymentByUser.Keys.Union(transactionsByUser.Keys).ToList();
        var cashierUsers = await db.Users.AsNoTracking()
            .Where(u => cashierIds.Contains(u.UserId))
            .Select(u => new { u.UserId, u.FullName, u.Username })
            .ToListAsync(ct);

        var cashiers = cashierUsers
            .Select(u =>
            {
                paymentByUser.TryGetValue(u.UserId, out var payment);
                transactionsByUser.TryGetValue(u.UserId, out var transactionCount);
                return new CashierReportRow(
                    u.UserId,
                    u.FullName,
                    u.Username,
                    transactionCount,
                    payment?.PaymentCount ?? 0,
                    payment?.Total ?? 0m);
            })
            .OrderByDescending(r => r.TotalCollected)
            .ThenBy(r => r.FullName)
            .ToList();

        return new ReportViewModel
        {
            From = from,
            To = to,
            RevenueByDay = revenueByDay,
            MachineUsage = machineUsage,
            PaymentMethods = paymentMethods
                .Select(x => new PaymentMethodReportRow(x.Method, x.PaymentCount, x.Total))
                .ToList(),
            Cashiers = cashiers
        };
    }
}

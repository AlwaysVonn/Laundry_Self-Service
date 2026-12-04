using LaundrySelfService.Data;
using LaundrySelfService.Models;
using LaundrySelfService.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace LaundrySelfService.Services;

public class AvailabilityService(AppDbContext db, IClock clock)
{
    public async Task<AvailabilityViewModel> GetAsync(MachineType? type, CancellationToken ct)
    {
        var now = clock.Now;

        var query = db.Machines.AsNoTracking().AsQueryable();

        if (type.HasValue)
        {
            query = query.Where(m => m.Type == type.Value);
        }

        var machines = await query
            .OrderBy(m => m.MachineCode)
            .ToListAsync(ct);

        var runningEndByMachine = await db.Transactions.AsNoTracking()
            .Where(t => t.Status == TransactionStatus.Running)
            .Select(t => new { t.MachineId, t.EndTime })
            .ToListAsync(ct);

        var etaByMachine = runningEndByMachine
            .GroupBy(x => x.MachineId)
            .ToDictionary(g => g.Key, g => g.Min(x => x.EndTime));

        var items = machines
            .Select(m =>
            {
                DateTime? estimatedAt = null;
                if (m.Status == MachineStatus.InUse
                    && etaByMachine.TryGetValue(m.MachineId, out var endTime))
                {
                    estimatedAt = endTime;
                }

                var remainingMinutes = estimatedAt.HasValue
                    ? (int)Math.Ceiling((estimatedAt.Value - now).TotalMinutes)
                    : (int?)null;

                return new AvailabilityMachineItem(
                    m.MachineId,
                    m.MachineCode,
                    m.Type,
                    m.Status,
                    m.CapacityKg,
                    estimatedAt,
                    remainingMinutes,
                    remainingMinutes < 0);
            })
            .ToList();

        return new AvailabilityViewModel
        {
            UpdatedAt = now,
            Machines = items
        };
    }
}

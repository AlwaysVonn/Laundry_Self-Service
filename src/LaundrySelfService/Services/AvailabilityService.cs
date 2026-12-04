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

        var allMachines = await db.Machines.AsNoTracking()
            .OrderBy(m => m.MachineCode)
            .ToListAsync(ct);

        var runningEndByMachine = await db.Transactions.AsNoTracking()
            .Where(t => t.Status == TransactionStatus.Running)
            .Select(t => new { t.MachineId, t.EndTime })
            .ToListAsync(ct);

        var etaByMachine = runningEndByMachine
            .GroupBy(x => x.MachineId)
            .ToDictionary(g => g.Key, g => g.Min(x => x.EndTime));

        DateTime? EtaFor(Machine machine) =>
            machine.Status == MachineStatus.InUse
                && etaByMachine.TryGetValue(machine.MachineId, out var endTime)
                ? endTime
                : null;

        var displayed = type.HasValue
            ? allMachines.Where(m => m.Type == type.Value).ToList()
            : allMachines;

        var items = displayed
            .Select(m =>
            {
                var estimatedAt = EtaFor(m);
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

        var summaries = new[] { MachineType.Washer, MachineType.Dryer }
            .Select(machineType =>
            {
                var machines = allMachines.Where(m => m.Type == machineType).ToList();
                var availableNow = machines.Any(m => m.Status == MachineStatus.Available);

                DateTime? earliest = null;
                if (!availableNow)
                {
                    var etas = machines
                        .Select(EtaFor)
                        .Where(eta => eta.HasValue)
                        .Select(eta => eta!.Value)
                        .ToList();

                    if (etas.Count > 0)
                    {
                        earliest = etas.Min();
                    }
                }

                return new TypeAvailabilitySummary(
                    machineType,
                    machines.Count,
                    availableNow,
                    earliest,
                    earliest.HasValue && earliest.Value < now);
            })
            .ToList();

        return new AvailabilityViewModel
        {
            UpdatedAt = now,
            FilterType = type,
            Machines = items,
            TypeSummaries = summaries
        };
    }
}

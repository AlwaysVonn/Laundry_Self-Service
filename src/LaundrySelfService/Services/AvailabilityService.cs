using LaundrySelfService.Data;
using LaundrySelfService.Models;
using LaundrySelfService.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace LaundrySelfService.Services;

public class AvailabilityService(AppDbContext db)
{
    public async Task<AvailabilityViewModel> GetAsync(MachineType? type, CancellationToken ct)
    {
        var query = db.Machines.AsNoTracking().AsQueryable();

        if (type.HasValue)
        {
            query = query.Where(m => m.Type == type.Value);
        }

        var machines = await query
            .OrderBy(m => m.MachineCode)
            .Select(m => new AvailabilityMachineItem(
                m.MachineId,
                m.MachineCode,
                m.Type,
                m.Status,
                m.CapacityKg))
            .ToListAsync(ct);

        return new AvailabilityViewModel
        {
            Machines = machines
        };
    }
}

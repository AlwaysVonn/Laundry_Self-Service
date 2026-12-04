using LaundrySelfService.Models;

namespace LaundrySelfService.ViewModels;

public sealed record AvailabilityMachineItem(
    int MachineId,
    string MachineCode,
    MachineType Type,
    MachineStatus Status,
    decimal CapacityKg,
    DateTime? EstimatedAvailableAt,
    int? RemainingMinutes,
    bool IsOverdue);

public class AvailabilityViewModel
{
    public DateTime UpdatedAt { get; init; }
    public IReadOnlyList<AvailabilityMachineItem> Machines { get; init; } = Array.Empty<AvailabilityMachineItem>();

    public int AvailableCount => Machines.Count(m => m.Status == MachineStatus.Available);
    public int InUseCount => Machines.Count(m => m.Status == MachineStatus.InUse);
    public int OutOfServiceCount => Machines.Count(m => m.Status == MachineStatus.OutOfService);
}

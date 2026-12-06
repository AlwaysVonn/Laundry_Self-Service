namespace LaundrySelfService.ViewModels.Api;

public sealed record AvailabilityMachineDto(
    int MachineId,
    string MachineCode,
    string Type,
    string TypeLabel,
    string Status,
    string StatusLabel,
    decimal CapacityKg,
    DateTime? EstimatedAvailableAt,
    int? RemainingMinutes,
    bool IsOverdue);

public sealed record TypeAvailabilityDto(
    string Type,
    string TypeLabel,
    int MachineCount,
    bool AvailableNow,
    DateTime? EarliestAvailableAt,
    bool IsOverdue);

public sealed record AvailabilityDto(
    DateTime UpdatedAt,
    string? FilterType,
    IReadOnlyList<AvailabilityMachineDto> Machines,
    IReadOnlyList<TypeAvailabilityDto> TypeSummaries,
    int AvailableCount,
    int InUseCount,
    int OutOfServiceCount);

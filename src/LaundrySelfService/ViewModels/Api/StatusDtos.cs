namespace LaundrySelfService.ViewModels.Api;

public sealed record TransactionStatusDto(
    string Code,
    string MachineCode,
    string MachineType,
    string MachineTypeLabel,
    string ServiceName,
    DateTime StartTime,
    DateTime EndTime,
    string Status,
    string StatusLabel,
    string PaymentStatus,
    int? RemainingMinutes,
    bool IsOverdue);

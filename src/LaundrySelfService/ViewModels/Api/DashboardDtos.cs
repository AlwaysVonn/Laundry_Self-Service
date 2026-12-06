namespace LaundrySelfService.ViewModels.Api;

public sealed record RunningTransactionDto(
    int TransactionId,
    string Code,
    string CustomerName,
    string MachineCode,
    DateTime EndTime,
    int RemainingMinutes,
    bool IsOverdue);

public sealed record LowStockDto(
    int ProductId,
    string Name,
    int StockQty,
    int MinStock);

public sealed record ServiceReminderDto(
    int MachineId,
    string MachineCode,
    DateOnly? LastServiceDate,
    int? DaysSinceService);

public sealed record DailyRevenuePointDto(
    DateOnly Date,
    decimal Revenue);

public sealed record MachineUsagePointDto(
    string MachineCode,
    int UsageCount);

public sealed record DashboardSummaryDto(
    int AvailableMachines,
    int InUseMachines,
    int OutOfServiceMachines,
    int TodayTransactions,
    decimal TodayRevenue,
    IReadOnlyList<RunningTransactionDto> Running,
    IReadOnlyList<LowStockDto> LowStock,
    IReadOnlyList<ServiceReminderDto> ServiceReminders,
    IReadOnlyList<DailyRevenuePointDto> RevenueLast7Days,
    IReadOnlyList<MachineUsagePointDto> TopMachinesLast30Days);

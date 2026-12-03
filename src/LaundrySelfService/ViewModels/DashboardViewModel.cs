namespace LaundrySelfService.ViewModels;

public sealed record RunningTransactionItem(
    int TransactionId,
    string Code,
    string CustomerName,
    string MachineCode,
    DateTime EndTime,
    int RemainingMinutes,
    bool IsOverdue);

public sealed record LowStockItem(int ProductId, string Name, int StockQty, int MinStock);

public sealed record ServiceReminderItem(
    int MachineId,
    string MachineCode,
    DateOnly? LastServiceDate,
    int? DaysSinceService);

public sealed record DailyRevenuePoint(DateOnly Date, decimal Revenue);

public sealed record MachineUsagePoint(string MachineCode, int UsageCount);

public class DashboardViewModel
{
    public int AvailableMachines { get; init; }
    public int InUseMachines { get; init; }
    public int OutOfServiceMachines { get; init; }
    public int TodayTransactions { get; init; }
    public decimal TodayRevenue { get; init; }

    public IReadOnlyList<RunningTransactionItem> Running { get; init; } = Array.Empty<RunningTransactionItem>();
    public IReadOnlyList<LowStockItem> LowStock { get; init; } = Array.Empty<LowStockItem>();
    public IReadOnlyList<ServiceReminderItem> ServiceReminders { get; init; } = Array.Empty<ServiceReminderItem>();
    public IReadOnlyList<DailyRevenuePoint> RevenueLast7Days { get; init; } = Array.Empty<DailyRevenuePoint>();
    public IReadOnlyList<MachineUsagePoint> TopMachinesLast30Days { get; init; } = Array.Empty<MachineUsagePoint>();
}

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
}

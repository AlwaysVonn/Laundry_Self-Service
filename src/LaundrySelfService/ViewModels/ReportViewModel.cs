namespace LaundrySelfService.ViewModels;

public sealed record RevenueReportRow(DateOnly Date, int TransactionCount, decimal Revenue);

public sealed record MachineUsageReportRow(
    string MachineCode,
    string MachineType,
    int UsageCount,
    decimal Revenue);

public class ReportViewModel
{
    public DateOnly From { get; init; }
    public DateOnly To { get; init; }

    public IReadOnlyList<RevenueReportRow> RevenueByDay { get; init; } = Array.Empty<RevenueReportRow>();
    public IReadOnlyList<MachineUsageReportRow> MachineUsage { get; init; } = Array.Empty<MachineUsageReportRow>();

    public decimal TotalRevenue => RevenueByDay.Sum(r => r.Revenue);
    public int TotalTransactions => RevenueByDay.Sum(r => r.TransactionCount);
    public int TotalMachineUsage => MachineUsage.Sum(r => r.UsageCount);
}

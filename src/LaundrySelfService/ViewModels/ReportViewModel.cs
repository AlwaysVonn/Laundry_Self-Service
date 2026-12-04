using LaundrySelfService.Models;

namespace LaundrySelfService.ViewModels;

public sealed record RevenueReportRow(DateOnly Date, int TransactionCount, decimal Revenue);

public sealed record MachineUsageReportRow(
    string MachineCode,
    string MachineType,
    int UsageCount,
    decimal Revenue);

public sealed record PaymentMethodReportRow(PaymentMethod Method, int PaymentCount, decimal Total);

public sealed record CashierReportRow(
    int UserId,
    string FullName,
    string Username,
    int TransactionCount,
    int PaymentCount,
    decimal TotalCollected);

public class ReportViewModel
{
    public DateOnly From { get; init; }
    public DateOnly To { get; init; }

    public IReadOnlyList<RevenueReportRow> RevenueByDay { get; init; } = Array.Empty<RevenueReportRow>();
    public IReadOnlyList<MachineUsageReportRow> MachineUsage { get; init; } = Array.Empty<MachineUsageReportRow>();
    public IReadOnlyList<PaymentMethodReportRow> PaymentMethods { get; init; } = Array.Empty<PaymentMethodReportRow>();
    public IReadOnlyList<CashierReportRow> Cashiers { get; init; } = Array.Empty<CashierReportRow>();

    public decimal TotalRevenue => RevenueByDay.Sum(r => r.Revenue);
    public int TotalTransactions => RevenueByDay.Sum(r => r.TransactionCount);
    public int TotalMachineUsage => MachineUsage.Sum(r => r.UsageCount);
    public int TotalPayments => PaymentMethods.Sum(r => r.PaymentCount);
}

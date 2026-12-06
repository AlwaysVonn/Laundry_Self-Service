namespace LaundrySelfService.ViewModels.Api;

public sealed record RevenueReportRowDto(
    DateOnly Date,
    int TransactionCount,
    decimal Revenue);

public sealed record MachineUsageReportRowDto(
    string MachineCode,
    string MachineType,
    int UsageCount,
    decimal Revenue);

public sealed record PaymentMethodReportRowDto(
    string Method,
    string MethodLabel,
    int PaymentCount,
    decimal Total);

public sealed record CashierReportRowDto(
    int UserId,
    string FullName,
    string Username,
    int TransactionCount,
    int PaymentCount,
    decimal TotalCollected);

public sealed record RevenueReportDto(
    DateOnly From,
    DateOnly To,
    IReadOnlyList<RevenueReportRowDto> Rows,
    decimal TotalRevenue,
    int TotalTransactions);

public sealed record MachineUsageReportDto(
    DateOnly From,
    DateOnly To,
    IReadOnlyList<MachineUsageReportRowDto> Rows,
    int TotalUsage);

public sealed record PaymentMethodReportDto(
    DateOnly From,
    DateOnly To,
    IReadOnlyList<PaymentMethodReportRowDto> Rows,
    decimal TotalCollected,
    int TotalPayments);

public sealed record CashierSummaryReportDto(
    DateOnly From,
    DateOnly To,
    IReadOnlyList<CashierReportRowDto> Rows);

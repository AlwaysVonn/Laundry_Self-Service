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

public sealed record ReportDto(
    DateOnly From,
    DateOnly To,
    IReadOnlyList<RevenueReportRowDto> RevenueByDay,
    IReadOnlyList<MachineUsageReportRowDto> MachineUsage,
    IReadOnlyList<PaymentMethodReportRowDto> PaymentMethods,
    IReadOnlyList<CashierReportRowDto> Cashiers,
    decimal TotalRevenue,
    int TotalTransactions,
    int TotalMachineUsage,
    int TotalPayments);

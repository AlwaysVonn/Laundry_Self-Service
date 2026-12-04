using LaundrySelfService.Models;

namespace LaundrySelfService.ViewModels;

public sealed class PublicStatusViewModel
{
    public string Code { get; init; } = string.Empty;
    public string MachineCode { get; init; } = string.Empty;
    public MachineType MachineType { get; init; }
    public string ServiceName { get; init; } = string.Empty;
    public DateTime StartTime { get; init; }
    public DateTime EndTime { get; init; }
    public TransactionStatus Status { get; init; }
    public string PaymentStatus { get; init; } = string.Empty;
    public int? RemainingMinutes { get; init; }
    public bool IsOverdue { get; init; }

    public string PaymentStatusClass => PaymentStatus switch
    {
        "Lunas" => "badge-soft-success",
        "Dibayar sebagian" => "badge-soft-warning",
        _ => "badge-soft-danger"
    };
}

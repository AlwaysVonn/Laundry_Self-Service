using LaundrySelfService.Models;

namespace LaundrySelfService.ViewModels;

public class TransactionDetailViewModel
{
    public Transaction Transaction { get; init; } = null!;

    /// <summary>Public status URL encoded into the receipt QR code.</summary>
    public string? StatusUrl { get; init; }

    /// <summary>PNG data URI of the receipt QR code.</summary>
    public string? StatusQrDataUri { get; init; }

    public decimal TotalPaid => Transaction.Payments.Sum(p => p.AmountPaid);

    public decimal Remaining => Math.Max(0m, Transaction.TotalPrice - TotalPaid);

    public decimal Change => Math.Max(0m, TotalPaid - Transaction.TotalPrice);

    public string PaymentStatusLabel => TotalPaid <= 0
        ? "Belum dibayar"
        : Remaining > 0
            ? "Dibayar sebagian"
            : "Lunas";

    public string PaymentStatusClass => TotalPaid <= 0
        ? "badge-soft-danger"
        : Remaining > 0
            ? "badge-soft-warning"
            : "badge-soft-success";
}

using LaundrySelfService.Models;

namespace LaundrySelfService.ViewModels;

public class TransactionDetailViewModel
{
    public Transaction Transaction { get; init; } = null!;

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

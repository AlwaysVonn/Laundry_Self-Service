using LaundrySelfService.Models;

namespace LaundrySelfService.ViewModels;

public sealed record TransactionListItem(
    int TransactionId,
    string Code,
    DateTime StartTime,
    string CustomerName,
    string MachineCode,
    decimal TotalPrice,
    decimal AmountPaid,
    TransactionStatus Status);

public class TransactionListViewModel
{
    public DateTime? From { get; set; }
    public DateTime? To { get; set; }
    public int? CustomerId { get; set; }
    public int? MachineId { get; set; }
    public string PaymentStatus { get; set; } = "all";
    public TransactionStatus? Status { get; set; }
    public string Sort { get; set; } = "date_desc";
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 15;

    public int TotalItems { get; set; }
    public int TotalPages => TotalItems == 0 ? 1 : (int)Math.Ceiling(TotalItems / (double)PageSize);

    public IReadOnlyList<TransactionListItem> Items { get; set; } = Array.Empty<TransactionListItem>();
    public IReadOnlyList<CustomerOption> Customers { get; set; } = Array.Empty<CustomerOption>();
    public IReadOnlyList<MachineOption> Machines { get; set; } = Array.Empty<MachineOption>();

    public static string PaymentStatusFor(decimal total, decimal paid)
    {
        if (paid <= 0)
        {
            return "unpaid";
        }

        return paid < total ? "partial" : "paid";
    }

    public static string PaymentStatusLabelFor(decimal total, decimal paid) =>
        PaymentStatusFor(total, paid) switch
        {
            "unpaid" => "Belum dibayar",
            "partial" => "Dibayar sebagian",
            _ => "Lunas"
        };

    public static string PaymentStatusClassFor(decimal total, decimal paid) =>
        PaymentStatusFor(total, paid) switch
        {
            "unpaid" => "badge-soft-danger",
            "partial" => "badge-soft-warning",
            _ => "badge-soft-success"
        };
}

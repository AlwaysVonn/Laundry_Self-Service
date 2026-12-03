using System.ComponentModel.DataAnnotations;
using LaundrySelfService.Models;

namespace LaundrySelfService.ViewModels;

public class TransactionItemInput
{
    public int ProductId { get; set; }

    [Range(1, 1000, ErrorMessage = "Jumlah minimal 1.")]
    public int Quantity { get; set; } = 1;
}

public class NewTransactionViewModel
{
    [Required(ErrorMessage = "Pelanggan wajib dipilih.")]
    [Display(Name = "Pelanggan")]
    public int? CustomerId { get; set; }

    [Required(ErrorMessage = "Mesin wajib dipilih.")]
    [Display(Name = "Mesin")]
    public int? MachineId { get; set; }

    [Required(ErrorMessage = "Layanan wajib dipilih.")]
    [Display(Name = "Layanan")]
    public int? ServiceId { get; set; }

    [Display(Name = "Metode Pembayaran")]
    public PaymentMethod PaymentMethod { get; set; } = PaymentMethod.Cash;

    [Range(0, 99999999, ErrorMessage = "Jumlah bayar tidak boleh negatif.")]
    [Display(Name = "Jumlah Bayar")]
    public decimal? PaymentAmount { get; set; }

    public List<TransactionItemInput> Items { get; set; } = new();

    public IReadOnlyList<CustomerOption> Customers { get; set; } = Array.Empty<CustomerOption>();
    public IReadOnlyList<MachineOption> Machines { get; set; } = Array.Empty<MachineOption>();
    public IReadOnlyList<ServiceOption> Services { get; set; } = Array.Empty<ServiceOption>();
    public IReadOnlyList<ProductOption> Products { get; set; } = Array.Empty<ProductOption>();
}

public sealed record CustomerOption(int Id, string Name, string Phone);

public sealed record MachineOption(int Id, string Code, string Type, string TypeLabel);

public sealed record ServiceOption(int Id, string Name, string MachineType, int DurationMinutes, decimal Price);

public sealed record ProductOption(int Id, string Name, decimal UnitPrice, int StockQty);

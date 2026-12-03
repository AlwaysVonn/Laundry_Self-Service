using System.ComponentModel.DataAnnotations;

namespace LaundrySelfService.ViewModels;

public class EditTransactionItemsViewModel
{
    public int TransactionId { get; set; }

    public string Code { get; set; } = string.Empty;

    public decimal ServicePrice { get; set; }

    public List<TransactionItemInput> Items { get; set; } = new();

    public IReadOnlyList<ProductOption> Products { get; set; } = Array.Empty<ProductOption>();
}

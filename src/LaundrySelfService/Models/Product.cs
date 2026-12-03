namespace LaundrySelfService.Models;

public class Product
{
    public int ProductId { get; set; }
    public string Name { get; set; } = string.Empty;
    public decimal UnitPrice { get; set; }
    public int StockQty { get; set; }
    public int MinStock { get; set; }

    public ICollection<TransactionItem> TransactionItems { get; set; } = new List<TransactionItem>();

    /// <summary>Maps to PostgreSQL's xmin system column (optimistic concurrency).</summary>
    public uint Version { get; set; }
}

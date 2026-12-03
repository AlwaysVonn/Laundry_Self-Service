namespace LaundrySelfService.Models;

public class Transaction
{
    public int TransactionId { get; set; }
    public string TransactionCode { get; set; } = string.Empty;
    public int CustomerId { get; set; }
    public int MachineId { get; set; }
    public int ServiceId { get; set; }
    public int UserId { get; set; }
    public DateTime StartTime { get; set; }
    public DateTime EndTime { get; set; }
    public decimal TotalPrice { get; set; }
    public TransactionStatus Status { get; set; } = TransactionStatus.Running;

    public Customer Customer { get; set; } = null!;
    public Machine Machine { get; set; } = null!;
    public Service Service { get; set; } = null!;
    public User User { get; set; } = null!;
    public List<TransactionItem> Items { get; set; } = new();
    public List<Payment> Payments { get; set; } = new();

    /// <summary>Maps to PostgreSQL's xmin system column (optimistic concurrency).</summary>
    public uint Version { get; set; }
}

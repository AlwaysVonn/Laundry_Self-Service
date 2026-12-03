namespace LaundrySelfService.Models;

public class Customer
{
    public int CustomerId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string? Email { get; set; }

    public ICollection<Transaction> Transactions { get; set; } = new List<Transaction>();
}

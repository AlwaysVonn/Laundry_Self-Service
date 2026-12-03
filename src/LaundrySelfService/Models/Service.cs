namespace LaundrySelfService.Models;

public class Service
{
    public int ServiceId { get; set; }
    public string Name { get; set; } = string.Empty;
    public MachineType MachineType { get; set; }
    public int DurationMinutes { get; set; }
    public decimal Price { get; set; }

    public ICollection<Transaction> Transactions { get; set; } = new List<Transaction>();
}

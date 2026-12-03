namespace LaundrySelfService.Models;

public class Machine
{
    public int MachineId { get; set; }
    public string MachineCode { get; set; } = string.Empty;
    public MachineType Type { get; set; }
    public decimal CapacityKg { get; set; }
    public MachineStatus Status { get; set; } = MachineStatus.Available;

    public ICollection<Transaction> Transactions { get; set; } = new List<Transaction>();
    public ICollection<MaintenanceLog> MaintenanceLogs { get; set; } = new List<MaintenanceLog>();
}

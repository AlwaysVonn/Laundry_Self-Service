namespace LaundrySelfService.Models;

public class MaintenanceLog
{
    public int LogId { get; set; }
    public int MachineId { get; set; }
    public DateOnly MaintenanceDate { get; set; }
    public string Description { get; set; } = string.Empty;
    public decimal Cost { get; set; }
    public MaintenanceStatus Status { get; set; } = MaintenanceStatus.Open;

    public Machine Machine { get; set; } = null!;
}

using System.ComponentModel.DataAnnotations;
using LaundrySelfService.Models;

namespace LaundrySelfService.ViewModels;

public class MaintenanceFormViewModel
{
    public int LogId { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Mesin wajib dipilih.")]
    [Display(Name = "Mesin")]
    public int MachineId { get; set; }

    [DataType(DataType.Date)]
    [Display(Name = "Tanggal Maintenance")]
    public DateOnly MaintenanceDate { get; set; } = DateOnly.FromDateTime(DateTime.Today);

    [Required(ErrorMessage = "Deskripsi wajib diisi.")]
    [StringLength(500, ErrorMessage = "Deskripsi maksimal 500 karakter.")]
    [Display(Name = "Deskripsi")]
    public string Description { get; set; } = string.Empty;

    [Range(0, 999999999, ErrorMessage = "Biaya tidak boleh negatif.")]
    [Display(Name = "Biaya (Rp)")]
    public decimal Cost { get; set; }

    [Display(Name = "Status")]
    public MaintenanceStatus Status { get; set; } = MaintenanceStatus.Open;
}

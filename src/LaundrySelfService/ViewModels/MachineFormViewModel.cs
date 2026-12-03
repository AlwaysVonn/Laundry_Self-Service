using System.ComponentModel.DataAnnotations;
using LaundrySelfService.Models;

namespace LaundrySelfService.ViewModels;

public class MachineFormViewModel
{
    public int MachineId { get; set; }

    [Required(ErrorMessage = "Kode mesin wajib diisi.")]
    [StringLength(20, ErrorMessage = "Kode mesin maksimal 20 karakter.")]
    [Display(Name = "Kode Mesin")]
    public string MachineCode { get; set; } = string.Empty;

    [Display(Name = "Tipe Mesin")]
    public MachineType Type { get; set; } = MachineType.Washer;

    [Range(0.1, 999.99, ErrorMessage = "Kapasitas harus lebih dari 0 kg.")]
    [Display(Name = "Kapasitas (kg)")]
    public decimal CapacityKg { get; set; } = 8m;

    [Display(Name = "Status")]
    public MachineStatus Status { get; set; } = MachineStatus.Available;
}

using System.ComponentModel.DataAnnotations;
using LaundrySelfService.Models;

namespace LaundrySelfService.ViewModels;

public class ServiceFormViewModel
{
    public int ServiceId { get; set; }

    [Required(ErrorMessage = "Nama layanan wajib diisi.")]
    [StringLength(100, ErrorMessage = "Nama layanan maksimal 100 karakter.")]
    [Display(Name = "Nama Layanan")]
    public string Name { get; set; } = string.Empty;

    [Display(Name = "Tipe Mesin")]
    public MachineType MachineType { get; set; } = MachineType.Washer;

    [Range(1, 600, ErrorMessage = "Durasi harus antara 1 sampai 600 menit.")]
    [Display(Name = "Durasi (menit)")]
    public int DurationMinutes { get; set; } = 30;

    [Range(0, 99999999, ErrorMessage = "Harga tidak boleh negatif.")]
    [Display(Name = "Harga")]
    public decimal Price { get; set; }
}

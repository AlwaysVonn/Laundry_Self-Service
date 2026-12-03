using System.ComponentModel.DataAnnotations;

namespace LaundrySelfService.ViewModels;

public class ChangePasswordViewModel
{
    [Required(ErrorMessage = "Password saat ini wajib diisi.")]
    [DataType(DataType.Password)]
    [Display(Name = "Password saat ini")]
    public string CurrentPassword { get; set; } = string.Empty;

    [Required(ErrorMessage = "Password baru wajib diisi.")]
    [StringLength(100, MinimumLength = 8, ErrorMessage = "Password baru minimal 8 karakter.")]
    [DataType(DataType.Password)]
    [Display(Name = "Password baru")]
    public string NewPassword { get; set; } = string.Empty;

    [DataType(DataType.Password)]
    [Compare(nameof(NewPassword), ErrorMessage = "Konfirmasi password tidak cocok.")]
    [Display(Name = "Konfirmasi password baru")]
    public string ConfirmPassword { get; set; } = string.Empty;
}

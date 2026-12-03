using System.ComponentModel.DataAnnotations;
using LaundrySelfService.Models;

namespace LaundrySelfService.ViewModels;

public class UserFormViewModel
{
    public int UserId { get; set; }

    [Required(ErrorMessage = "Nama lengkap wajib diisi.")]
    [StringLength(100, ErrorMessage = "Nama lengkap maksimal 100 karakter.")]
    [Display(Name = "Nama Lengkap")]
    public string FullName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Username wajib diisi.")]
    [StringLength(50, ErrorMessage = "Username maksimal 50 karakter.")]
    [Display(Name = "Username")]
    public string Username { get; set; } = string.Empty;

    [Display(Name = "Role")]
    public UserRole Role { get; set; } = UserRole.Cashier;

    [StringLength(100, MinimumLength = 8, ErrorMessage = "Password minimal 8 karakter.")]
    [DataType(DataType.Password)]
    [Display(Name = "Password")]
    public string? Password { get; set; }

    [DataType(DataType.Password)]
    [Compare(nameof(Password), ErrorMessage = "Konfirmasi password tidak cocok.")]
    [Display(Name = "Konfirmasi Password")]
    public string? ConfirmPassword { get; set; }
}

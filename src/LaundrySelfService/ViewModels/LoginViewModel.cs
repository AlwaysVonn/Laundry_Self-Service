using System.ComponentModel.DataAnnotations;

namespace LaundrySelfService.ViewModels;

public class LoginViewModel
{
    [Required(ErrorMessage = "Username wajib diisi.")]
    [StringLength(50)]
    [Display(Name = "Username")]
    public string Username { get; set; } = string.Empty;

    [Required(ErrorMessage = "Password wajib diisi.")]
    [DataType(DataType.Password)]
    [Display(Name = "Password")]
    public string Password { get; set; } = string.Empty;

    [Display(Name = "Ingat saya")]
    public bool RememberMe { get; set; }

    public string? ReturnUrl { get; set; }
}

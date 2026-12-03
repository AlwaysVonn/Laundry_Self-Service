using System.ComponentModel.DataAnnotations;
using LaundrySelfService.Models;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace LaundrySelfService.ViewModels;

public class CustomerFormViewModel
{
    public int CustomerId { get; set; }

    [Required(ErrorMessage = "Nama pelanggan wajib diisi.")]
    [StringLength(100, ErrorMessage = "Nama pelanggan maksimal 100 karakter.")]
    [Display(Name = "Nama Lengkap")]
    public string FullName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Nomor telepon wajib diisi.")]
    [StringLength(20, ErrorMessage = "Nomor telepon maksimal 20 karakter.")]
    [Display(Name = "Nomor Telepon")]
    public string Phone { get; set; } = string.Empty;

    [EmailAddress(ErrorMessage = "Format email tidak valid.")]
    [StringLength(100, ErrorMessage = "Email maksimal 100 karakter.")]
    [Display(Name = "Email (opsional)")]
    public string? Email { get; set; }

    /// <summary>Read-only transaction history shown on the edit page.</summary>
    [BindNever]
    public IReadOnlyList<Transaction> History { get; set; } = Array.Empty<Transaction>();
}

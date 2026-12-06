using System.ComponentModel.DataAnnotations;

namespace LaundrySelfService.ViewModels.Api;

public sealed record CustomerDto(
    int Id,
    string FullName,
    string Phone,
    string? Email);

public sealed record CustomerRequest(
    [param: Required(ErrorMessage = "Nama pelanggan wajib diisi.")]
    [param: StringLength(100, ErrorMessage = "Nama pelanggan maksimal 100 karakter.")]
    string FullName,
    [param: Required(ErrorMessage = "Nomor telepon wajib diisi.")]
    [param: StringLength(20, ErrorMessage = "Nomor telepon maksimal 20 karakter.")]
    string Phone,
    [param: EmailAddress(ErrorMessage = "Format email tidak valid.")]
    [param: StringLength(100, ErrorMessage = "Email maksimal 100 karakter.")]
    string? Email);

using System.ComponentModel.DataAnnotations;
using LaundrySelfService.Models;

namespace LaundrySelfService.ViewModels.Api;

public sealed record UserDto(
    int Id,
    string FullName,
    string Username,
    string Role,
    string RoleLabel);

public sealed record UserCreateRequest(
    [param: Required(ErrorMessage = "Nama lengkap wajib diisi.")]
    [param: StringLength(100, ErrorMessage = "Nama lengkap maksimal 100 karakter.")]
    string FullName,
    [param: Required(ErrorMessage = "Username wajib diisi.")]
    [param: StringLength(50, ErrorMessage = "Username maksimal 50 karakter.")]
    string Username,
    UserRole Role,
    [param: Required(ErrorMessage = "Password wajib diisi untuk pengguna baru.")]
    [param: StringLength(100, MinimumLength = 8, ErrorMessage = "Password minimal 8 karakter.")]
    string Password);

public sealed record UserUpdateRequest(
    [param: Required(ErrorMessage = "Nama lengkap wajib diisi.")]
    [param: StringLength(100, ErrorMessage = "Nama lengkap maksimal 100 karakter.")]
    string FullName,
    [param: Required(ErrorMessage = "Username wajib diisi.")]
    [param: StringLength(50, ErrorMessage = "Username maksimal 50 karakter.")]
    string Username,
    UserRole Role,
    [param: StringLength(100, MinimumLength = 8, ErrorMessage = "Password minimal 8 karakter.")]
    string? Password);

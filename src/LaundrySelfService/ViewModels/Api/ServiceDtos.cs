using System.ComponentModel.DataAnnotations;
using LaundrySelfService.Models;

namespace LaundrySelfService.ViewModels.Api;

public sealed record ServiceDto(
    int Id,
    string Name,
    string MachineType,
    string MachineTypeLabel,
    int DurationMinutes,
    decimal Price);

public sealed record ServiceRequest(
    [param: Required(ErrorMessage = "Nama layanan wajib diisi.")]
    [param: StringLength(100, ErrorMessage = "Nama layanan maksimal 100 karakter.")]
    string Name,
    MachineType MachineType,
    [param: Range(1, 600, ErrorMessage = "Durasi harus antara 1 sampai 600 menit.")]
    int DurationMinutes,
    [param: Range(0, 99999999, ErrorMessage = "Harga tidak boleh negatif.")]
    decimal Price);

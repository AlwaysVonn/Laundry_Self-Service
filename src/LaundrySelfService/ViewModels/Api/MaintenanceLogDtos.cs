using System.ComponentModel.DataAnnotations;
using LaundrySelfService.Models;

namespace LaundrySelfService.ViewModels.Api;

public sealed record MaintenanceLogDto(
    int Id,
    int MachineId,
    string MachineCode,
    DateOnly MaintenanceDate,
    string Description,
    decimal Cost,
    string Status,
    string StatusLabel);

public sealed record MaintenanceLogCreateRequest(
    [param: Range(1, int.MaxValue, ErrorMessage = "Mesin wajib dipilih.")]
    int MachineId,
    DateOnly MaintenanceDate,
    [param: Required(ErrorMessage = "Deskripsi wajib diisi.")]
    [param: StringLength(500, ErrorMessage = "Deskripsi maksimal 500 karakter.")]
    string Description,
    [param: Range(0, 999999999, ErrorMessage = "Biaya tidak boleh negatif.")]
    decimal Cost);

public sealed record MaintenanceLogUpdateRequest(
    DateOnly MaintenanceDate,
    [param: Required(ErrorMessage = "Deskripsi wajib diisi.")]
    [param: StringLength(500, ErrorMessage = "Deskripsi maksimal 500 karakter.")]
    string Description,
    [param: Range(0, 999999999, ErrorMessage = "Biaya tidak boleh negatif.")]
    decimal Cost,
    MaintenanceStatus Status);

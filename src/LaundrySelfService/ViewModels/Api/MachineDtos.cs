using System.ComponentModel.DataAnnotations;
using LaundrySelfService.Models;

namespace LaundrySelfService.ViewModels.Api;

public sealed record MachineDto(
    int Id,
    string Code,
    string Type,
    string TypeLabel,
    decimal CapacityKg,
    string Status,
    string StatusLabel);

public sealed record MachineCreateRequest(
    [param: Required(ErrorMessage = "Kode mesin wajib diisi.")]
    [param: StringLength(20, ErrorMessage = "Kode mesin maksimal 20 karakter.")]
    string Code,
    MachineType Type,
    [param: Range(0.1, 999.99, ErrorMessage = "Kapasitas harus lebih dari 0 kg.")]
    decimal CapacityKg);

public sealed record MachineUpdateRequest(
    [param: Required(ErrorMessage = "Kode mesin wajib diisi.")]
    [param: StringLength(20, ErrorMessage = "Kode mesin maksimal 20 karakter.")]
    string Code,
    MachineType Type,
    [param: Range(0.1, 999.99, ErrorMessage = "Kapasitas harus lebih dari 0 kg.")]
    decimal CapacityKg,
    MachineStatus Status);

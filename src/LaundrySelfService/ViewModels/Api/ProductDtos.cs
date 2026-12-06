using System.ComponentModel.DataAnnotations;

namespace LaundrySelfService.ViewModels.Api;

public sealed record ProductDto(
    int Id,
    string Name,
    decimal UnitPrice,
    int StockQty,
    int MinStock,
    bool LowStock,
    uint Version);

public sealed record ProductRequest(
    [param: Required(ErrorMessage = "Nama produk wajib diisi.")]
    [param: StringLength(100, ErrorMessage = "Nama produk maksimal 100 karakter.")]
    string Name,
    [param: Range(0, 99999999, ErrorMessage = "Harga tidak boleh negatif.")]
    decimal UnitPrice,
    [param: Range(0, 1000000, ErrorMessage = "Stok tidak boleh negatif.")]
    int StockQty,
    [param: Range(0, 1000000, ErrorMessage = "Stok minimum tidak boleh negatif.")]
    int MinStock,
    uint? Version = null);

public sealed record RestockRequest(
    [param: Range(1, 1000000, ErrorMessage = "Jumlah restock harus lebih dari 0.")]
    int Quantity,
    uint? Version = null);

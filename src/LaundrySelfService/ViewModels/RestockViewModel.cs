using System.ComponentModel.DataAnnotations;

namespace LaundrySelfService.ViewModels;

public class RestockViewModel
{
    public int ProductId { get; set; }

    /// <summary>Row version read when the restock page loaded.</summary>
    public uint Version { get; set; }

    [Display(Name = "Nama Produk")]
    public string ProductName { get; set; } = string.Empty;

    [Display(Name = "Stok Saat Ini")]
    public int CurrentStock { get; set; }

    [Range(1, 1000000, ErrorMessage = "Jumlah restock harus lebih dari 0.")]
    [Display(Name = "Jumlah Tambah Stok")]
    public int Quantity { get; set; } = 1;
}

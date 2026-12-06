using System.ComponentModel.DataAnnotations;

namespace LaundrySelfService.ViewModels;

public class ProductFormViewModel
{
    public int ProductId { get; set; }

    /// <summary>Row version read when the edit page loaded (0 for create).</summary>
    public uint Version { get; set; }

    [Required(ErrorMessage = "Nama produk wajib diisi.")]
    [StringLength(100, ErrorMessage = "Nama produk maksimal 100 karakter.")]
    [Display(Name = "Nama Produk")]
    public string Name { get; set; } = string.Empty;

    [Range(0, 99999999, ErrorMessage = "Harga tidak boleh negatif.")]
    [Display(Name = "Harga Satuan")]
    public decimal UnitPrice { get; set; }

    [Range(0, 1000000, ErrorMessage = "Stok tidak boleh negatif.")]
    [Display(Name = "Stok")]
    public int StockQty { get; set; }

    [Range(0, 1000000, ErrorMessage = "Stok minimum tidak boleh negatif.")]
    [Display(Name = "Stok Minimum")]
    public int MinStock { get; set; }
}

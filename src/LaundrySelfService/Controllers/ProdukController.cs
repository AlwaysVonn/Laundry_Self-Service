using LaundrySelfService.Data;
using LaundrySelfService.Models;
using LaundrySelfService.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LaundrySelfService.Controllers;

[Authorize(Roles = "Admin")]
public class ProdukController(AppDbContext db) : Controller
{
    public async Task<IActionResult> Index(
        string? q,
        bool? lowStock,
        string? sort,
        int page = 1,
        CancellationToken ct = default)
    {
        var query = db.Products.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim().ToLowerInvariant();
            query = query.Where(p => p.Name.ToLower().Contains(term));
        }

        if (lowStock == true)
        {
            query = query.Where(p => p.StockQty < p.MinStock);
        }

        var sortKey = NormalizeSort(sort);
        query = sortKey switch
        {
            "name_desc" => query.OrderByDescending(p => p.Name),
            "stock_asc" => query.OrderBy(p => p.StockQty).ThenBy(p => p.Name),
            "stock_desc" => query.OrderByDescending(p => p.StockQty).ThenBy(p => p.Name),
            "price_asc" => query.OrderBy(p => p.UnitPrice).ThenBy(p => p.Name),
            "price_desc" => query.OrderByDescending(p => p.UnitPrice).ThenBy(p => p.Name),
            _ => query.OrderBy(p => p.Name)
        };

        ViewData["Title"] = "Produk";
        ViewBag.Query = q;
        ViewBag.LowStock = lowStock == true;
        ViewBag.Sort = sortKey;

        var products = await query.ToPagedResultAsync(page, QueryableExtensions.DefaultPageSize, ct);
        return View(products);
    }

    [HttpGet]
    public IActionResult Create()
    {
        ViewData["Title"] = "Tambah Produk";
        return View(new ProductFormViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(ProductFormViewModel vm, CancellationToken ct)
    {
        ViewData["Title"] = "Tambah Produk";
        Normalise(vm);

        if (!ModelState.IsValid)
        {
            return View(vm);
        }

        db.Products.Add(new Product
        {
            Name = vm.Name,
            UnitPrice = vm.UnitPrice,
            StockQty = vm.StockQty,
            MinStock = vm.MinStock
        });

        await db.SaveChangesAsync(ct);
        TempData["Success"] = $"Produk {vm.Name} berhasil ditambahkan.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken ct)
    {
        var product = await db.Products.AsNoTracking().FirstOrDefaultAsync(p => p.ProductId == id, ct);
        if (product is null)
        {
            return NotFound();
        }

        ViewData["Title"] = "Edit Produk";
        return View(ToForm(product));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, ProductFormViewModel vm, CancellationToken ct)
    {
        if (id != vm.ProductId)
        {
            return NotFound();
        }

        var product = await db.Products.FirstOrDefaultAsync(p => p.ProductId == id, ct);
        if (product is null)
        {
            return NotFound();
        }

        ViewData["Title"] = "Edit Produk";
        Normalise(vm);

        if (!ModelState.IsValid)
        {
            return View(vm);
        }

        product.Name = vm.Name;
        product.UnitPrice = vm.UnitPrice;
        product.StockQty = vm.StockQty;
        product.MinStock = vm.MinStock;
        db.SetOriginalVersion(product, vm.Version);

        if (!await db.TrySaveChangesAsync(ct))
        {
            // Someone saved this product after the edit page loaded. Reload the
            // fresh token so the user can retry without losing their input.
            await db.Entry(product).ReloadAsync(ct);
            vm.Version = product.Version;
            ModelState.AddModelError(string.Empty, ConcurrencyExtensions.ChangedMessage);
            return View(vm);
        }

        TempData["Success"] = $"Produk {product.Name} berhasil diperbarui.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Restock(int id, CancellationToken ct)
    {
        var product = await db.Products.AsNoTracking().FirstOrDefaultAsync(p => p.ProductId == id, ct);
        if (product is null)
        {
            return NotFound();
        }

        ViewData["Title"] = "Restock Produk";
        return View(ToRestock(product));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Restock(RestockViewModel vm, CancellationToken ct)
    {
        var product = await db.Products.FirstOrDefaultAsync(p => p.ProductId == vm.ProductId, ct);
        if (product is null)
        {
            return NotFound();
        }

        ViewData["Title"] = "Restock Produk";

        if (!ModelState.IsValid)
        {
            vm.ProductName = product.Name;
            vm.CurrentStock = product.StockQty;
            return View(vm);
        }

        product.StockQty += vm.Quantity;
        db.SetOriginalVersion(product, vm.Version);

        if (!await db.TrySaveChangesAsync(ct))
        {
            TempData["Error"] = ConcurrencyExtensions.ChangedMessage;
            return RedirectToAction(nameof(Restock), new { id = vm.ProductId });
        }

        TempData["Success"] = $"Stok {product.Name} ditambah {vm.Quantity} menjadi {product.StockQty}.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var product = await db.Products.AsNoTracking().FirstOrDefaultAsync(p => p.ProductId == id, ct);
        if (product is null)
        {
            return NotFound();
        }

        ViewData["Title"] = "Hapus Produk";
        ViewBag.HasTransactions = await db.TransactionItems.AnyAsync(i => i.ProductId == id, ct);
        return View(product);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id, CancellationToken ct)
    {
        var product = await db.Products.FirstOrDefaultAsync(p => p.ProductId == id, ct);
        if (product is null)
        {
            return NotFound();
        }

        if (await db.TransactionItems.AnyAsync(i => i.ProductId == id, ct))
        {
            TempData["Error"] = $"Produk {product.Name} tidak dapat dihapus karena pernah dipakai pada transaksi.";
            return RedirectToAction(nameof(Index));
        }

        db.Products.Remove(product);

        if (!await db.TrySaveChangesAsync(ct))
        {
            TempData["Error"] = ConcurrencyExtensions.ChangedMessage;
            return RedirectToAction(nameof(Index));
        }

        TempData["Success"] = $"Produk {product.Name} berhasil dihapus.";
        return RedirectToAction(nameof(Index));
    }

    private static string NormalizeSort(string? sort) =>
        sort?.Trim().ToLowerInvariant() switch
        {
            "name_desc" => "name_desc",
            "stock_asc" => "stock_asc",
            "stock_desc" => "stock_desc",
            "price_asc" => "price_asc",
            "price_desc" => "price_desc",
            _ => "name_asc"
        };

    private static void Normalise(ProductFormViewModel vm)
    {
        vm.Name = vm.Name.Trim();
    }

    private static ProductFormViewModel ToForm(Product product) => new()
    {
        ProductId = product.ProductId,
        Version = product.Version,
        Name = product.Name,
        UnitPrice = product.UnitPrice,
        StockQty = product.StockQty,
        MinStock = product.MinStock
    };

    private static RestockViewModel ToRestock(Product product) => new()
    {
        ProductId = product.ProductId,
        Version = product.Version,
        ProductName = product.Name,
        CurrentStock = product.StockQty
    };
}

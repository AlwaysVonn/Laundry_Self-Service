using LaundrySelfService.Data;
using LaundrySelfService.Models;
using LaundrySelfService.ViewModels.Api;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LaundrySelfService.Controllers.Api;

[Route("api/v1/products")]
[Authorize(Roles = "Admin")]
public class ProductsApiController(AppDbContext db) : ApiControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResponse<ProductDto>>> List(
        string? q,
        bool? lowStock,
        string? sort,
        int page = 1,
        int pageSize = 25,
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

        query = sort switch
        {
            "name_desc" => query.OrderByDescending(p => p.Name),
            "stock_asc" => query.OrderBy(p => p.StockQty).ThenBy(p => p.Name),
            "stock_desc" => query.OrderByDescending(p => p.StockQty).ThenBy(p => p.Name),
            "price_asc" => query.OrderBy(p => p.UnitPrice).ThenBy(p => p.Name),
            "price_desc" => query.OrderByDescending(p => p.UnitPrice).ThenBy(p => p.Name),
            _ => query.OrderBy(p => p.Name)
        };

        var (currentPage, size, skip) = Paging(page, pageSize);
        var total = await query.CountAsync(ct);
        var items = await query
            .Skip(skip)
            .Take(size)
            .ToListAsync(ct);

        return Ok(PagedResponse<ProductDto>.Create(
            items.Select(ToDto).ToList(),
            currentPage,
            size,
            total));
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<ProductDto>> Get(int id, CancellationToken ct)
    {
        var product = await db.Products.AsNoTracking().FirstOrDefaultAsync(p => p.ProductId == id, ct);
        return product is null ? NotFound() : Ok(ToDto(product));
    }

    [HttpPost]
    public async Task<ActionResult<ProductDto>> Create(ProductRequest request, CancellationToken ct)
    {
        var product = new Product
        {
            Name = request.Name.Trim(),
            UnitPrice = request.UnitPrice,
            StockQty = request.StockQty,
            MinStock = request.MinStock
        };

        db.Products.Add(product);
        await db.SaveChangesAsync(ct);

        return CreatedAtAction(nameof(Get), new { id = product.ProductId }, ToDto(product));
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, ProductRequest request, CancellationToken ct)
    {
        var product = await db.Products.FirstOrDefaultAsync(p => p.ProductId == id, ct)
            ?? throw new KeyNotFoundException("Produk tidak ditemukan.");

        product.Name = request.Name.Trim();
        product.UnitPrice = request.UnitPrice;
        product.StockQty = request.StockQty;
        product.MinStock = request.MinStock;
        db.SetOriginalVersion(product, request.Version);

        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    [HttpPost("{id:int}/restock")]
    public async Task<ActionResult<ProductDto>> Restock(int id, RestockRequest request, CancellationToken ct)
    {
        var product = await db.Products.FirstOrDefaultAsync(p => p.ProductId == id, ct)
            ?? throw new KeyNotFoundException("Produk tidak ditemukan.");

        product.StockQty += request.Quantity;
        db.SetOriginalVersion(product, request.Version);
        await db.SaveChangesAsync(ct);

        return Ok(ToDto(product));
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var product = await db.Products.FirstOrDefaultAsync(p => p.ProductId == id, ct)
            ?? throw new KeyNotFoundException("Produk tidak ditemukan.");

        if (await db.TransactionItems.AnyAsync(i => i.ProductId == id, ct))
        {
            throw new BusinessRuleException(
                $"Produk {product.Name} tidak dapat dihapus karena pernah dipakai pada transaksi.");
        }

        db.Products.Remove(product);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    private static ProductDto ToDto(Product product) => new(
        product.ProductId,
        product.Name,
        product.UnitPrice,
        product.StockQty,
        product.MinStock,
        product.StockQty < product.MinStock,
        product.Version);
}

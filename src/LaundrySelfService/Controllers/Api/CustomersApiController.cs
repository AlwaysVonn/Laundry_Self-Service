using LaundrySelfService.Data;
using LaundrySelfService.Models;
using LaundrySelfService.ViewModels.Api;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LaundrySelfService.Controllers.Api;

[Route("api/v1/customers")]
public class CustomersApiController(AppDbContext db) : ApiControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResponse<CustomerDto>>> List(
        string? q,
        int page = 1,
        int pageSize = 25,
        CancellationToken ct = default)
    {
        var query = db.Customers.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim().ToLowerInvariant();
            query = query.Where(c =>
                c.FullName.ToLower().Contains(term) ||
                c.Phone.Contains(term));
        }

        var (currentPage, size, skip) = Paging(page, pageSize);
        var total = await query.CountAsync(ct);
        var items = await query
            .OrderBy(c => c.FullName)
            .Skip(skip)
            .Take(size)
            .ToListAsync(ct);

        return Ok(PagedResponse<CustomerDto>.Create(
            items.Select(ToDto).ToList(),
            currentPage,
            size,
            total));
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<CustomerDto>> Get(int id, CancellationToken ct)
    {
        var customer = await db.Customers.AsNoTracking().FirstOrDefaultAsync(c => c.CustomerId == id, ct);
        return customer is null ? NotFound() : Ok(ToDto(customer));
    }

    [HttpPost]
    public async Task<ActionResult<CustomerDto>> Create(CustomerRequest request, CancellationToken ct)
    {
        var customer = new Customer
        {
            FullName = request.FullName.Trim(),
            Phone = request.Phone.Trim(),
            Email = string.IsNullOrWhiteSpace(request.Email) ? null : request.Email.Trim()
        };

        db.Customers.Add(customer);
        await db.SaveChangesAsync(ct);

        return CreatedAtAction(nameof(Get), new { id = customer.CustomerId }, ToDto(customer));
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, CustomerRequest request, CancellationToken ct)
    {
        var customer = await db.Customers.FirstOrDefaultAsync(c => c.CustomerId == id, ct)
            ?? throw new KeyNotFoundException("Pelanggan tidak ditemukan.");

        customer.FullName = request.FullName.Trim();
        customer.Phone = request.Phone.Trim();
        customer.Email = string.IsNullOrWhiteSpace(request.Email) ? null : request.Email.Trim();

        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var customer = await db.Customers.FirstOrDefaultAsync(c => c.CustomerId == id, ct)
            ?? throw new KeyNotFoundException("Pelanggan tidak ditemukan.");

        if (IsGuest(customer))
        {
            throw new BusinessRuleException("Pelanggan Guest adalah data sistem dan tidak dapat dihapus.");
        }

        if (await db.Transactions.AnyAsync(t => t.CustomerId == id, ct))
        {
            throw new BusinessRuleException(
                $"Pelanggan {customer.FullName} tidak dapat dihapus karena sudah memiliki riwayat transaksi.");
        }

        db.Customers.Remove(customer);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    private static bool IsGuest(Customer customer) =>
        customer.Phone == "-" ||
        string.Equals(customer.FullName, "Guest", StringComparison.OrdinalIgnoreCase);

    private static CustomerDto ToDto(Customer customer) => new(
        customer.CustomerId,
        customer.FullName,
        customer.Phone,
        customer.Email);
}

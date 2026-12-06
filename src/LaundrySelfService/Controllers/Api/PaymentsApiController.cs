using LaundrySelfService.Data;
using LaundrySelfService.Models;
using LaundrySelfService.Services;
using LaundrySelfService.ViewModels.Api;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LaundrySelfService.Controllers.Api;

[Route("api/v1/payments")]
public class PaymentsApiController(AppDbContext db, PaymentService payments) : ApiControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResponse<PaymentDto>>> List(
        int? transactionId,
        string? sort,
        int page = 1,
        int pageSize = 25,
        CancellationToken ct = default)
    {
        var query = db.Payments.AsNoTracking()
            .Include(p => p.Transaction)
            .AsQueryable();

        if (transactionId.HasValue)
        {
            query = query.Where(p => p.TransactionId == transactionId.Value);
        }

        query = sort switch
        {
            "date_asc" => query.OrderBy(p => p.PaidAt).ThenBy(p => p.PaymentId),
            "amount_asc" => query.OrderBy(p => p.AmountPaid).ThenByDescending(p => p.PaidAt),
            "amount_desc" => query.OrderByDescending(p => p.AmountPaid).ThenByDescending(p => p.PaidAt),
            _ => query.OrderByDescending(p => p.PaidAt).ThenByDescending(p => p.PaymentId)
        };

        var (currentPage, size, skip) = Paging(page, pageSize);
        var total = await query.CountAsync(ct);
        var items = await query
            .Skip(skip)
            .Take(size)
            .ToListAsync(ct);

        return Ok(PagedResponse<PaymentDto>.Create(
            items.Select(ToDto).ToList(),
            currentPage,
            size,
            total));
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<PaymentDto>> Get(int id, CancellationToken ct)
    {
        var payment = await db.Payments.AsNoTracking()
            .Include(p => p.Transaction)
            .FirstOrDefaultAsync(p => p.PaymentId == id, ct);

        return payment is null ? NotFound() : Ok(ToDto(payment));
    }

    [HttpPost]
    public async Task<ActionResult<PaymentCreatedDto>> Create(
        PaymentCreateRequest request,
        CancellationToken ct)
    {
        var result = await payments.AddAsync(
            request.TransactionId,
            request.Method,
            request.Amount,
            ct);

        var body = new PaymentCreatedDto(
            result.PaymentId,
            result.AmountPaid,
            result.Remaining,
            result.Change,
            result.Status);

        return CreatedAtAction(nameof(Get), new { id = result.PaymentId }, body);
    }

    [HttpPut("{id:int}")]
    public IActionResult Update(int id) =>
        throw new BusinessRuleException("Pembayaran bersifat catatan tetap dan tidak dapat diubah.");

    [HttpDelete("{id:int}")]
    public IActionResult Delete(int id) =>
        throw new BusinessRuleException("Pembayaran bersifat catatan tetap dan tidak dapat dihapus.");

    private static PaymentDto ToDto(Payment payment) => new(
        payment.PaymentId,
        payment.TransactionId,
        payment.Transaction.TransactionCode,
        payment.Method.ToString(),
        Labels.PaymentMethodLabel(payment.Method),
        payment.AmountPaid,
        payment.PaidAt);
}

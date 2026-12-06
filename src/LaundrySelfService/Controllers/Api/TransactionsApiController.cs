using System.Security.Claims;
using LaundrySelfService.Data;
using LaundrySelfService.Models;
using LaundrySelfService.Services;
using LaundrySelfService.ViewModels.Api;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LaundrySelfService.Controllers.Api;

[Route("api/v1/transactions")]
public class TransactionsApiController(
    AppDbContext db,
    TransactionService transactions) : ApiControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResponse<TransactionSummaryDto>>> List(
        DateTime? from,
        DateTime? to,
        int? customerId,
        int? machineId,
        string? paymentStatus,
        TransactionStatus? status,
        string? sort,
        int page = 1,
        int pageSize = 25,
        CancellationToken ct = default)
    {
        var query = db.Transactions.AsNoTracking();

        if (from.HasValue)
        {
            var start = from.Value.Date;
            query = query.Where(t => t.StartTime >= start);
        }

        if (to.HasValue)
        {
            var end = to.Value.Date.AddDays(1);
            query = query.Where(t => t.StartTime < end);
        }

        if (customerId.HasValue)
        {
            query = query.Where(t => t.CustomerId == customerId.Value);
        }

        if (machineId.HasValue)
        {
            query = query.Where(t => t.MachineId == machineId.Value);
        }

        if (status.HasValue)
        {
            query = query.Where(t => t.Status == status.Value);
        }

        query = NormalizePaymentStatus(paymentStatus) switch
        {
            "unpaid" => query.Where(t =>
                (t.Payments.Select(p => (decimal?)p.AmountPaid).Sum() ?? 0m) <= 0m),
            "partial" => query.Where(t =>
                (t.Payments.Select(p => (decimal?)p.AmountPaid).Sum() ?? 0m) > 0m
                && (t.Payments.Select(p => (decimal?)p.AmountPaid).Sum() ?? 0m) < t.TotalPrice),
            "paid" => query.Where(t =>
                (t.Payments.Select(p => (decimal?)p.AmountPaid).Sum() ?? 0m) > 0m
                && (t.Payments.Select(p => (decimal?)p.AmountPaid).Sum() ?? 0m) >= t.TotalPrice),
            _ => query
        };

        var (currentPage, size, skip) = Paging(page, pageSize);
        var total = await query.CountAsync(ct);

        query = sort switch
        {
            "date_asc" => query.OrderBy(t => t.StartTime).ThenBy(t => t.TransactionId),
            "total_desc" => query.OrderByDescending(t => t.TotalPrice).ThenByDescending(t => t.TransactionId),
            "total_asc" => query.OrderBy(t => t.TotalPrice).ThenBy(t => t.TransactionId),
            _ => query.OrderByDescending(t => t.StartTime).ThenByDescending(t => t.TransactionId)
        };

        var rows = await query
            .Skip(skip)
            .Take(size)
            .Select(t => new
            {
                t.TransactionId,
                Code = t.TransactionCode,
                t.StartTime,
                t.EndTime,
                CustomerName = t.Customer.FullName,
                MachineCode = t.Machine.MachineCode,
                ServiceName = t.Service.Name,
                CashierName = t.User.FullName,
                t.TotalPrice,
                AmountPaid = t.Payments.Select(p => (decimal?)p.AmountPaid).Sum() ?? 0m,
                t.Status
            })
            .ToListAsync(ct);

        var mapped = rows
            .Select(t => new TransactionSummaryDto(
                t.TransactionId,
                t.Code,
                t.StartTime,
                t.EndTime,
                t.CustomerName,
                t.MachineCode,
                t.ServiceName,
                t.CashierName,
                t.TotalPrice,
                t.AmountPaid,
                Math.Max(0m, t.TotalPrice - t.AmountPaid),
                PaymentStatusKey(t.TotalPrice, t.AmountPaid),
                PaymentService.StatusFor(t.TotalPrice, t.AmountPaid),
                t.Status.ToString(),
                Labels.TransactionStatusLabel(t.Status)))
            .ToList();

        return Ok(PagedResponse<TransactionSummaryDto>.Create(mapped, currentPage, size, total));
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<TransactionDetailDto>> Get(int id, CancellationToken ct)
    {
        var transaction = await db.Transactions
            .AsNoTracking()
            .AsSplitQuery()
            .Include(t => t.Customer)
            .Include(t => t.Machine)
            .Include(t => t.Service)
            .Include(t => t.User)
            .Include(t => t.Items).ThenInclude(i => i.Product)
            .Include(t => t.Payments)
            .SingleOrDefaultAsync(t => t.TransactionId == id, ct);

        return transaction is null ? NotFound() : Ok(ToDetailDto(transaction));
    }

    [HttpPost]
    public async Task<ActionResult<TransactionCreatedDto>> Create(
        TransactionCreateRequest request,
        CancellationToken ct)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var cashierUserId))
        {
            return Unauthorized();
        }

        var items = (request.Items ?? Array.Empty<TransactionItemRequest>())
            .Select(i => new NewTransactionItem(i.ProductId, i.Quantity))
            .ToList();

        var payment = request.Payment is null
            ? null
            : new PaymentInput(request.Payment.Method, request.Payment.Amount);

        var result = await transactions.CreateAsync(new NewTransactionRequest(
            request.CustomerId,
            request.MachineId,
            request.ServiceId,
            cashierUserId,
            items,
            payment), ct);

        var body = new TransactionCreatedDto(
            result.TransactionId,
            result.Code,
            result.Total,
            result.Change);

        return CreatedAtAction(nameof(Get), new { id = result.TransactionId }, body);
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, TransactionUpdateRequest request, CancellationToken ct)
    {
        var items = request.Items
            .Select(i => new NewTransactionItem(i.ProductId, i.Quantity))
            .ToList();

        await transactions.UpdateItemsAsync(id, items, request.Version, ct);
        return NoContent();
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        await transactions.CancelAsync(id, ct);
        return NoContent();
    }

    private static TransactionDetailDto ToDetailDto(Transaction transaction)
    {
        var paid = transaction.Payments.Sum(p => p.AmountPaid);
        var remaining = Math.Max(0m, transaction.TotalPrice - paid);

        return new TransactionDetailDto(
            transaction.TransactionId,
            transaction.TransactionCode,
            transaction.StartTime,
            transaction.EndTime,
            transaction.Customer.FullName,
            transaction.Machine.MachineCode,
            transaction.Service.Name,
            transaction.User.FullName,
            transaction.TotalPrice,
            paid,
            remaining,
            Math.Max(0m, paid - transaction.TotalPrice),
            PaymentStatusKey(transaction.TotalPrice, paid),
            PaymentService.StatusFor(transaction.TotalPrice, paid),
            transaction.Status.ToString(),
            Labels.TransactionStatusLabel(transaction.Status),
            transaction.Items
                .Select(i => new TransactionItemDto(
                    i.ProductId,
                    i.Product.Name,
                    i.Quantity,
                    i.SubTotal / i.Quantity,
                    i.SubTotal))
                .ToList(),
            transaction.Payments
                .OrderBy(p => p.PaidAt)
                .ThenBy(p => p.PaymentId)
                .Select(p => new PaymentDto(
                    p.PaymentId,
                    p.TransactionId,
                    transaction.TransactionCode,
                    p.Method.ToString(),
                    Labels.PaymentMethodLabel(p.Method),
                    p.AmountPaid,
                    p.PaidAt))
                .ToList(),
            transaction.Version);
    }

    private static string NormalizePaymentStatus(string? value) =>
        value?.Trim().ToLowerInvariant() switch
        {
            "unpaid" => "unpaid",
            "partial" => "partial",
            "paid" => "paid",
            _ => "all"
        };

    private static string PaymentStatusKey(decimal total, decimal paid) =>
        paid <= 0 ? "unpaid" : paid < total ? "partial" : "paid";
}

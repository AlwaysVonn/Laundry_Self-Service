using LaundrySelfService.Data;
using LaundrySelfService.Models;
using LaundrySelfService.Services;
using LaundrySelfService.ViewModels.Api;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace LaundrySelfService.Controllers.Api;

/// <summary>
/// Public transaction status lookup by code. Exposes only display data, never
/// payment amounts or the internal transaction status numeric value.
/// </summary>
[Route("api/v1/status")]
[AllowAnonymous]
[EnableRateLimiting("public-read")]
public class StatusApiController(AppDbContext db, IClock clock) : ApiControllerBase
{
    [HttpGet("{code}")]
    public async Task<ActionResult<TransactionStatusDto>> Get(string code, CancellationToken ct)
    {
        var normalized = (code ?? string.Empty).Trim().ToUpperInvariant();

        var transaction = await db.Transactions
            .AsNoTracking()
            .Include(t => t.Machine)
            .Include(t => t.Service)
            .Include(t => t.Payments)
            .SingleOrDefaultAsync(t => t.TransactionCode == normalized, ct);

        if (transaction is null)
        {
            return new ObjectResult(new ProblemDetails
            {
                Status = StatusCodes.Status404NotFound,
                Title = "Data tidak ditemukan",
                Detail = "Kode transaksi tidak ditemukan.",
                Instance = HttpContext.Request.Path
            })
            {
                StatusCode = StatusCodes.Status404NotFound,
                ContentTypes = { "application/problem+json" }
            };
        }

        var now = clock.Now;
        var remainingMinutes = transaction.Status == TransactionStatus.Running
            ? (int)Math.Ceiling((transaction.EndTime - now).TotalMinutes)
            : (int?)null;
        var paid = transaction.Payments.Sum(p => p.AmountPaid);

        return Ok(new TransactionStatusDto(
            transaction.TransactionCode,
            transaction.Machine.MachineCode,
            transaction.Machine.Type.ToString(),
            Labels.MachineTypeLabel(transaction.Machine.Type),
            transaction.Service.Name,
            transaction.StartTime,
            transaction.EndTime,
            transaction.Status.ToString(),
            Labels.TransactionStatusLabel(transaction.Status),
            PaymentService.StatusFor(transaction.TotalPrice, paid),
            remainingMinutes,
            remainingMinutes < 0));
    }
}

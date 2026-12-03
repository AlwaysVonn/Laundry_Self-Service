using LaundrySelfService.Data;
using LaundrySelfService.Models;
using Microsoft.EntityFrameworkCore;

namespace LaundrySelfService.Services;

public sealed record PaymentResult(
    int PaymentId,
    decimal AmountPaid,
    decimal Remaining,
    decimal Change,
    string Status);

public sealed record PaymentQuote(
    decimal Total,
    decimal Paid,
    decimal Remaining,
    decimal Change,
    string Status);

public class PaymentService(AppDbContext db, IClock clock)
{
    public async Task<PaymentQuote> QuoteAsync(
        int transactionId,
        PaymentMethod method,
        decimal amount,
        CancellationToken ct)
    {
        var transaction = await LoadAsync(transactionId, tracking: false, ct);
        var paid = transaction.Payments.Sum(p => p.AmountPaid);
        var evaluation = Evaluate(transaction, method, amount);

        return new PaymentQuote(
            transaction.TotalPrice,
            paid,
            evaluation.Remaining,
            evaluation.Change,
            evaluation.Status);
    }

    public async Task<PaymentResult> AddAsync(
        int transactionId,
        PaymentMethod method,
        decimal amount,
        CancellationToken ct)
    {
        var transaction = await LoadAsync(transactionId, tracking: true, ct);
        var evaluation = Evaluate(transaction, method, amount);

        var payment = new Payment
        {
            TransactionId = transaction.TransactionId,
            Method = method,
            AmountPaid = amount,
            PaidAt = clock.Now
        };

        db.Payments.Add(payment);
        await db.SaveChangesAsync(ct);

        return new PaymentResult(
            payment.PaymentId,
            amount,
            evaluation.Remaining,
            evaluation.Change,
            evaluation.Status);
    }

    public static string StatusFor(decimal total, decimal paid)
    {
        if (paid <= 0)
        {
            return "Belum dibayar";
        }

        return paid < total ? "Dibayar sebagian" : "Lunas";
    }

    private async Task<Transaction> LoadAsync(int transactionId, bool tracking, CancellationToken ct)
    {
        var query = db.Transactions.Include(t => t.Payments).AsQueryable();
        if (!tracking)
        {
            query = query.AsNoTracking();
        }

        return await query.SingleOrDefaultAsync(t => t.TransactionId == transactionId, ct)
            ?? throw new BusinessRuleException("Transaksi tidak ditemukan.");
    }

    private static (decimal Remaining, decimal Change, string Status) Evaluate(
        Transaction transaction,
        PaymentMethod method,
        decimal amount)
    {
        if (transaction.Status == TransactionStatus.Cancelled)
        {
            throw new BusinessRuleException("Transaksi yang dibatalkan tidak dapat dibayar.");
        }

        if (amount <= 0)
        {
            throw new BusinessRuleException("Jumlah pembayaran harus lebih dari 0.");
        }

        var paid = transaction.Payments.Sum(p => p.AmountPaid);
        var outstanding = Math.Max(0m, transaction.TotalPrice - paid);

        if (outstanding <= 0)
        {
            throw new BusinessRuleException("Transaksi sudah lunas.");
        }

        var change = 0m;

        if (method == PaymentMethod.Cash)
        {
            if (amount > outstanding)
            {
                change = amount - outstanding;
                outstanding = 0m;
            }
            else
            {
                outstanding -= amount;
            }
        }
        else
        {
            if (amount > outstanding)
            {
                throw new BusinessRuleException("Pembayaran non-tunai tidak boleh melebihi sisa tagihan.");
            }

            outstanding -= amount;
        }

        var paidAfter = transaction.TotalPrice - outstanding;
        return (outstanding, change, StatusFor(transaction.TotalPrice, paidAfter));
    }
}

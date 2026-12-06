using LaundrySelfService.Data;
using LaundrySelfService.Models;
using Microsoft.EntityFrameworkCore;

namespace LaundrySelfService.Services;

public sealed record NewTransactionItem(int ProductId, int Quantity);

public sealed record PaymentInput(PaymentMethod Method, decimal Amount);

public sealed record NewTransactionRequest(
    int CustomerId,
    int MachineId,
    int ServiceId,
    int CashierUserId,
    IReadOnlyList<NewTransactionItem> Items,
    PaymentInput? Payment);

public sealed record TransactionResult(int TransactionId, string Code, decimal Total, decimal Change);

public class TransactionService(AppDbContext db, PricingService pricing, IClock clock)
{
    public async Task<TransactionResult> CreateAsync(NewTransactionRequest req, CancellationToken ct)
    {
        var items = NormalizeItems(req.Items);

        try
        {
            return await db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
            {
                var service = await db.Services.AsNoTracking()
                    .SingleOrDefaultAsync(s => s.ServiceId == req.ServiceId, ct)
                    ?? throw new BusinessRuleException("Layanan tidak ditemukan.");

                var machine = await db.Machines.AsNoTracking()
                    .SingleOrDefaultAsync(m => m.MachineId == req.MachineId, ct)
                    ?? throw new BusinessRuleException("Mesin tidak ditemukan.");

                if (service.MachineType != machine.Type)
                {
                    throw new BusinessRuleException("Tipe mesin tidak sesuai dengan layanan yang dipilih.");
                }

                if (machine.Status != MachineStatus.Available)
                {
                    throw new BusinessRuleException("Mesin sedang tidak tersedia.");
                }

                var products = await LoadProductsAsync(items, ct);
                var priced = pricing.Price(service.Price, items.Select(i =>
                    (i.ProductId, i.Quantity, products[i.ProductId].UnitPrice)));

                await using var tx = await db.Database.BeginTransactionAsync(ct);

                var machineTaken = await db.Machines
                    .Where(m => m.MachineId == machine.MachineId && m.Status == MachineStatus.Available)
                    .ExecuteUpdateAsync(s => s.SetProperty(m => m.Status, MachineStatus.InUse), ct);
                if (machineTaken == 0)
                {
                    throw new BusinessRuleException("Mesin baru saja dipakai, silakan pilih mesin lain.");
                }

                foreach (var item in priced.Items)
                {
                    var updated = await db.Products
                        .Where(p => p.ProductId == item.ProductId && p.StockQty >= item.Quantity)
                        .ExecuteUpdateAsync(
                            s => s.SetProperty(p => p.StockQty, p => p.StockQty - item.Quantity), ct);
                    if (updated == 0)
                    {
                        throw new BusinessRuleException($"Stok {products[item.ProductId].Name} tidak mencukupi.");
                    }
                }

                var start = clock.Now;
                var transaction = new Transaction
                {
                    TransactionCode = TemporaryCode(),
                    CustomerId = req.CustomerId,
                    MachineId = machine.MachineId,
                    ServiceId = service.ServiceId,
                    UserId = req.CashierUserId,
                    StartTime = start,
                    EndTime = start.AddMinutes(service.DurationMinutes),
                    TotalPrice = priced.Total,
                    Status = TransactionStatus.Running
                };

                foreach (var item in priced.Items)
                {
                    transaction.Items.Add(new TransactionItem
                    {
                        ProductId = item.ProductId,
                        Quantity = item.Quantity,
                        SubTotal = item.SubTotal
                    });
                }

                var change = 0m;
                if (req.Payment is { } payment)
                {
                    change = ValidatePayment(payment, priced.Total);
                    transaction.Payments.Add(new Payment
                    {
                        Method = payment.Method,
                        AmountPaid = payment.Amount,
                        PaidAt = start
                    });
                }

                db.Transactions.Add(transaction);
                await db.SaveChangesAsync(ct);

                transaction.TransactionCode = $"TRX-{start:yyyyMMdd}-{transaction.TransactionId:D4}";
                await db.SaveChangesAsync(ct);

                await tx.CommitAsync(ct);

                return new TransactionResult(
                    transaction.TransactionId,
                    transaction.TransactionCode,
                    transaction.TotalPrice,
                    change);
            });
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new BusinessRuleException(ConcurrencyExtensions.ChangedMessage);
        }
    }

    public async Task CancelAsync(int transactionId, CancellationToken ct)
    {
        try
        {
            await db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
            {
                await using var tx = await db.Database.BeginTransactionAsync(ct);

                var transaction = await db.Transactions
                    .Include(t => t.Items)
                    .SingleOrDefaultAsync(t => t.TransactionId == transactionId, ct)
                    ?? throw new BusinessRuleException("Transaksi tidak ditemukan.");

                if (transaction.Status != TransactionStatus.Running)
                {
                    throw new BusinessRuleException("Hanya transaksi berjalan yang dapat dibatalkan.");
                }

                foreach (var item in transaction.Items)
                {
                    await db.Products
                        .Where(p => p.ProductId == item.ProductId)
                        .ExecuteUpdateAsync(
                            s => s.SetProperty(p => p.StockQty, p => p.StockQty + item.Quantity), ct);
                }

                await db.Machines
                    .Where(m => m.MachineId == transaction.MachineId && m.Status == MachineStatus.InUse)
                    .ExecuteUpdateAsync(s => s.SetProperty(m => m.Status, MachineStatus.Available), ct);

                transaction.Status = TransactionStatus.Cancelled;
                await db.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);
            });
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new BusinessRuleException(ConcurrencyExtensions.ChangedMessage);
        }
    }

    public async Task FinishAsync(int transactionId, CancellationToken ct)
    {
        try
        {
            await db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
            {
                await using var tx = await db.Database.BeginTransactionAsync(ct);

                var transaction = await db.Transactions
                    .SingleOrDefaultAsync(t => t.TransactionId == transactionId, ct)
                    ?? throw new BusinessRuleException("Transaksi tidak ditemukan.");

                if (transaction.Status != TransactionStatus.Running)
                {
                    throw new BusinessRuleException("Hanya transaksi berjalan yang dapat diselesaikan.");
                }

                var underMaintenance = await db.MaintenanceLogs
                    .AnyAsync(l => l.MachineId == transaction.MachineId && l.Status == MaintenanceStatus.Open, ct);

                transaction.Status = TransactionStatus.Finished;
                if (!underMaintenance)
                {
                    await db.Machines
                        .Where(m => m.MachineId == transaction.MachineId && m.Status == MachineStatus.InUse)
                        .ExecuteUpdateAsync(s => s.SetProperty(m => m.Status, MachineStatus.Available), ct);
                }

                await db.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);
            });
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new BusinessRuleException(ConcurrencyExtensions.ChangedMessage);
        }
    }

    public async Task UpdateItemsAsync(
        int transactionId,
        IReadOnlyList<NewTransactionItem> newItems,
        uint? expectedVersion,
        CancellationToken ct)
    {
        var items = NormalizeItems(newItems);

        try
        {
            await db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
            {
                await using var tx = await db.Database.BeginTransactionAsync(ct);

                var transaction = await db.Transactions
                    .Include(t => t.Items)
                    .SingleOrDefaultAsync(t => t.TransactionId == transactionId, ct)
                    ?? throw new BusinessRuleException("Transaksi tidak ditemukan.");

                if (transaction.Status != TransactionStatus.Running)
                {
                    throw new BusinessRuleException("Add-on hanya dapat diubah pada transaksi berjalan.");
                }

                var service = await db.Services.AsNoTracking()
                    .SingleOrDefaultAsync(s => s.ServiceId == transaction.ServiceId, ct)
                    ?? throw new BusinessRuleException("Layanan tidak ditemukan.");

                var products = await LoadProductsAsync(items, ct);
                var priced = pricing.Price(service.Price, items.Select(i =>
                    (i.ProductId, i.Quantity, products[i.ProductId].UnitPrice)));

                foreach (var item in transaction.Items)
                {
                    await db.Products
                        .Where(p => p.ProductId == item.ProductId)
                        .ExecuteUpdateAsync(
                            s => s.SetProperty(p => p.StockQty, p => p.StockQty + item.Quantity), ct);
                }

                foreach (var item in priced.Items)
                {
                    var updated = await db.Products
                        .Where(p => p.ProductId == item.ProductId && p.StockQty >= item.Quantity)
                        .ExecuteUpdateAsync(
                            s => s.SetProperty(p => p.StockQty, p => p.StockQty - item.Quantity), ct);
                    if (updated == 0)
                    {
                        throw new BusinessRuleException($"Stok {products[item.ProductId].Name} tidak mencukupi.");
                    }
                }

                db.TransactionItems.RemoveRange(transaction.Items);
                transaction.Items.Clear();
                foreach (var item in priced.Items)
                {
                    transaction.Items.Add(new TransactionItem
                    {
                        TransactionId = transaction.TransactionId,
                        ProductId = item.ProductId,
                        Quantity = item.Quantity,
                        SubTotal = item.SubTotal
                    });
                }

                transaction.TotalPrice = priced.Total;
                db.SetOriginalVersion(transaction, expectedVersion);
                await db.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);
            });
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new BusinessRuleException(ConcurrencyExtensions.ChangedMessage);
        }
    }

    private static List<NewTransactionItem> NormalizeItems(IReadOnlyList<NewTransactionItem>? items)
    {
        if (items is null)
        {
            return new List<NewTransactionItem>();
        }

        var merged = new Dictionary<int, int>();
        foreach (var item in items)
        {
            if (item.Quantity <= 0)
            {
                throw new BusinessRuleException("Jumlah produk harus lebih dari 0.");
            }

            merged[item.ProductId] = merged.GetValueOrDefault(item.ProductId) + item.Quantity;
        }

        return merged
            .Select(pair => new NewTransactionItem(pair.Key, pair.Value))
            .ToList();
    }

    private async Task<Dictionary<int, Product>> LoadProductsAsync(
        IReadOnlyList<NewTransactionItem> items,
        CancellationToken ct)
    {
        var ids = items.Select(i => i.ProductId).Distinct().ToList();
        var products = await db.Products.AsNoTracking()
            .Where(p => ids.Contains(p.ProductId))
            .ToDictionaryAsync(p => p.ProductId, ct);

        if (products.Count != ids.Count)
        {
            throw new BusinessRuleException("Produk tidak ditemukan.");
        }

        return products;
    }

    private static decimal ValidatePayment(PaymentInput payment, decimal total)
    {
        if (payment.Amount <= 0)
        {
            throw new BusinessRuleException("Jumlah pembayaran harus lebih dari 0.");
        }

        if (payment.Method != PaymentMethod.Cash && payment.Amount > total)
        {
            throw new BusinessRuleException("Pembayaran non-tunai tidak boleh melebihi total.");
        }

        return payment.Method == PaymentMethod.Cash && payment.Amount > total
            ? payment.Amount - total
            : 0m;
    }

    private static string TemporaryCode()
    {
        var code = "TMP-" + Guid.NewGuid().ToString("N");
        return code[..30];
    }
}

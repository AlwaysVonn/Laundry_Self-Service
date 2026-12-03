using LaundrySelfService.Data;
using LaundrySelfService.Models;
using LaundrySelfService.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace LaundrySelfService.Tests;

public class PaymentServiceTests
{
    private static readonly DateTime Now = new(2026, 12, 4, 11, 0, 0);

    private sealed class FakeClock : IClock
    {
        public DateTime Now => PaymentServiceTests.Now;
    }

    private sealed class TestFixture : IAsyncDisposable
    {
        private readonly SqliteConnection _connection;

        public AppDbContext Db { get; }
        public PaymentService Service { get; }
        public Transaction Transaction { get; }

        private TestFixture(SqliteConnection connection, AppDbContext db, PaymentService service, Transaction transaction)
        {
            _connection = connection;
            Db = db;
            Service = service;
            Transaction = transaction;
        }

        public static async Task<TestFixture> CreateAsync(decimal total = 24000m, TransactionStatus status = TransactionStatus.Running)
        {
            var connection = new SqliteConnection("DataSource=:memory:");
            await connection.OpenAsync();

            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseSqlite(connection)
                .UseSnakeCaseNamingConvention()
                .Options;

            var db = new AppDbContext(options);
            await db.Database.EnsureCreatedAsync();

            var user = new User { FullName = "Kasir", Username = "kasir", PasswordHash = "hash" };
            var customer = new Customer { FullName = "Budi", Phone = "0812" };
            var machine = new Machine { MachineCode = "W-01", Type = MachineType.Washer, CapacityKg = 8m };
            var service = new Service { Name = "Wash", MachineType = MachineType.Washer, DurationMinutes = 30, Price = total };

            db.AddRange(user, customer, machine, service);
            await db.SaveChangesAsync();

            var transaction = new Transaction
            {
                TransactionCode = "TRX-20261204-0001",
                CustomerId = customer.CustomerId,
                MachineId = machine.MachineId,
                ServiceId = service.ServiceId,
                UserId = user.UserId,
                StartTime = Now,
                EndTime = Now.AddMinutes(30),
                TotalPrice = total,
                Status = status
            };
            db.Transactions.Add(transaction);
            await db.SaveChangesAsync();
            db.ChangeTracker.Clear();

            return new TestFixture(connection, db, new PaymentService(db, new FakeClock()), transaction);
        }

        public async ValueTask DisposeAsync()
        {
            await Db.DisposeAsync();
            await _connection.DisposeAsync();
        }
    }

    [Fact]
    public async Task Partial_cash_payment_leaves_remaining_balance()
    {
        await using var f = await TestFixture.CreateAsync();

        var result = await f.Service.AddAsync(f.Transaction.TransactionId, PaymentMethod.Cash, 10000m, CancellationToken.None);

        Assert.Equal(14000m, result.Remaining);
        Assert.Equal(0m, result.Change);
        Assert.Equal("Dibayar sebagian", result.Status);
        Assert.Single(await f.Db.Payments.ToListAsync());
    }

    [Fact]
    public async Task Second_payment_completes_transaction_and_cash_returns_change()
    {
        await using var f = await TestFixture.CreateAsync();
        await f.Service.AddAsync(f.Transaction.TransactionId, PaymentMethod.Cash, 10000m, CancellationToken.None);

        var result = await f.Service.AddAsync(f.Transaction.TransactionId, PaymentMethod.Cash, 20000m, CancellationToken.None);

        Assert.Equal(0m, result.Remaining);
        Assert.Equal(6000m, result.Change);
        Assert.Equal("Lunas", result.Status);
    }

    [Fact]
    public async Task Non_cash_payment_cannot_exceed_remaining()
    {
        await using var f = await TestFixture.CreateAsync();

        await Assert.ThrowsAsync<BusinessRuleException>(() =>
            f.Service.AddAsync(f.Transaction.TransactionId, PaymentMethod.Transfer, 24001m, CancellationToken.None));

        Assert.Empty(await f.Db.Payments.ToListAsync());
    }

    [Fact]
    public async Task Quote_reports_remaining_and_change_without_saving()
    {
        await using var f = await TestFixture.CreateAsync();

        var quote = await f.Service.QuoteAsync(f.Transaction.TransactionId, PaymentMethod.Cash, 30000m, CancellationToken.None);

        Assert.Equal(24000m, quote.Total);
        Assert.Equal(0m, quote.Paid);
        Assert.Equal(0m, quote.Remaining);
        Assert.Equal(6000m, quote.Change);
        Assert.Equal("Lunas", quote.Status);
        Assert.Empty(await f.Db.Payments.ToListAsync());
    }

    [Fact]
    public async Task Payment_requires_positive_amount()
    {
        await using var f = await TestFixture.CreateAsync();

        await Assert.ThrowsAsync<BusinessRuleException>(() =>
            f.Service.AddAsync(f.Transaction.TransactionId, PaymentMethod.Cash, 0m, CancellationToken.None));
    }

    [Fact]
    public async Task Cancelled_transaction_cannot_be_paid()
    {
        await using var f = await TestFixture.CreateAsync(status: TransactionStatus.Cancelled);

        await Assert.ThrowsAsync<BusinessRuleException>(() =>
            f.Service.AddAsync(f.Transaction.TransactionId, PaymentMethod.Cash, 10000m, CancellationToken.None));
    }
}

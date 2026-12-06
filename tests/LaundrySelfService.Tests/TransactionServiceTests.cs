using LaundrySelfService.Data;
using LaundrySelfService.Models;
using LaundrySelfService.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace LaundrySelfService.Tests;

public class TransactionServiceTests
{
    private static readonly DateTime Now = new(2026, 12, 4, 10, 0, 0);

    private sealed class FakeClock : IClock
    {
        public DateTime Now => TransactionServiceTests.Now;
    }

    private sealed class TestFixture : IAsyncDisposable
    {
        private readonly SqliteConnection _connection;

        public AppDbContext Db { get; }
        public TransactionService Service { get; }
        public User Cashier { get; }
        public Customer Customer { get; }
        public Machine Washer { get; }
        public Machine Dryer { get; }
        public Service WashService { get; }
        public Product Deterjen { get; }
        public Product Softener { get; }

        private TestFixture(
            SqliteConnection connection,
            AppDbContext db,
            TransactionService service,
            User cashier,
            Customer customer,
            Machine washer,
            Machine dryer,
            Service washService,
            Product deterjen,
            Product softener)
        {
            _connection = connection;
            Db = db;
            Service = service;
            Cashier = cashier;
            Customer = customer;
            Washer = washer;
            Dryer = dryer;
            WashService = washService;
            Deterjen = deterjen;
            Softener = softener;
        }

        public static async Task<TestFixture> CreateAsync()
        {
            var connection = new SqliteConnection("DataSource=:memory:");
            await connection.OpenAsync();

            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseSqlite(connection)
                .UseSnakeCaseNamingConvention()
                .Options;

            var db = new AppDbContext(options);
            await db.Database.EnsureCreatedAsync();

            var cashier = new User
            {
                FullName = "Kasir",
                Username = "kasir",
                PasswordHash = "hash",
                Role = UserRole.Cashier
            };
            var customer = new Customer { FullName = "Budi", Phone = "08123456789" };
            var washer = new Machine
            {
                MachineCode = "W-01",
                Type = MachineType.Washer,
                CapacityKg = 8m,
                Status = MachineStatus.Available
            };
            var dryer = new Machine
            {
                MachineCode = "D-01",
                Type = MachineType.Dryer,
                CapacityKg = 10m,
                Status = MachineStatus.Available
            };
            var washService = new Service
            {
                Name = "Wash 8 kg",
                MachineType = MachineType.Washer,
                DurationMinutes = 30,
                Price = 15000m
            };
            var deterjen = new Product
            {
                Name = "Deterjen",
                UnitPrice = 2000m,
                StockQty = 10,
                MinStock = 2
            };
            var softener = new Product
            {
                Name = "Pelembut",
                UnitPrice = 5000m,
                StockQty = 5,
                MinStock = 1
            };

            db.AddRange(cashier, customer, washer, dryer, washService, deterjen, softener);
            await db.SaveChangesAsync();
            db.ChangeTracker.Clear();

            var service = new TransactionService(db, new PricingService(), new FakeClock());
            return new TestFixture(
                connection, db, service, cashier, customer, washer, dryer, washService, deterjen, softener);
        }

        public async ValueTask DisposeAsync()
        {
            await Db.DisposeAsync();
            await _connection.DisposeAsync();
        }
    }

    [Fact]
    public async Task Create_decrements_stock_marks_machine_and_records_payment()
    {
        await using var f = await TestFixture.CreateAsync();

        var result = await f.Service.CreateAsync(new NewTransactionRequest(
            f.Customer.CustomerId,
            f.Washer.MachineId,
            f.WashService.ServiceId,
            f.Cashier.UserId,
            new[] { new NewTransactionItem(f.Deterjen.ProductId, 2), new NewTransactionItem(f.Softener.ProductId, 1) },
            new PaymentInput(PaymentMethod.Cash, 50000m)), CancellationToken.None);

        Assert.Equal(24000m, result.Total);
        Assert.Equal(26000m, result.Change);
        Assert.StartsWith("TRX-20261204-", result.Code);

        f.Db.ChangeTracker.Clear();
        var machine = await f.Db.Machines.SingleAsync(m => m.MachineId == f.Washer.MachineId);
        Assert.Equal(MachineStatus.InUse, machine.Status);

        Assert.Equal(8, (await f.Db.Products.SingleAsync(p => p.ProductId == f.Deterjen.ProductId)).StockQty);
        Assert.Equal(4, (await f.Db.Products.SingleAsync(p => p.ProductId == f.Softener.ProductId)).StockQty);

        var saved = await f.Db.Transactions
            .Include(t => t.Items)
            .Include(t => t.Payments)
            .SingleAsync();
        Assert.Equal(TransactionStatus.Running, saved.Status);
        Assert.Equal(Now, saved.StartTime);
        Assert.Equal(Now.AddMinutes(30), saved.EndTime);
        Assert.Equal(24000m, saved.TotalPrice);
        Assert.Equal(2, saved.Items.Count);
        Assert.Single(saved.Payments);
        Assert.Equal(50000m, saved.Payments[0].AmountPaid);
    }

    [Fact]
    public async Task Create_rolls_back_when_stock_is_insufficient()
    {
        await using var f = await TestFixture.CreateAsync();

        await Assert.ThrowsAsync<BusinessRuleException>(() => f.Service.CreateAsync(new NewTransactionRequest(
            f.Customer.CustomerId,
            f.Washer.MachineId,
            f.WashService.ServiceId,
            f.Cashier.UserId,
            new[] { new NewTransactionItem(f.Deterjen.ProductId, 11) },
            null), CancellationToken.None));

        f.Db.ChangeTracker.Clear();
        Assert.Equal(MachineStatus.Available, (await f.Db.Machines.SingleAsync(m => m.MachineId == f.Washer.MachineId)).Status);
        Assert.Equal(10, (await f.Db.Products.SingleAsync(p => p.ProductId == f.Deterjen.ProductId)).StockQty);
        Assert.Empty(await f.Db.Transactions.ToListAsync());
    }

    [Fact]
    public async Task Create_rejects_machine_and_service_type_mismatch()
    {
        await using var f = await TestFixture.CreateAsync();

        await Assert.ThrowsAsync<BusinessRuleException>(() => f.Service.CreateAsync(new NewTransactionRequest(
            f.Customer.CustomerId,
            f.Dryer.MachineId,
            f.WashService.ServiceId,
            f.Cashier.UserId,
            Array.Empty<NewTransactionItem>(),
            null), CancellationToken.None));

        f.Db.ChangeTracker.Clear();
        Assert.Equal(MachineStatus.Available, (await f.Db.Machines.SingleAsync(m => m.MachineId == f.Dryer.MachineId)).Status);
        Assert.Empty(await f.Db.Transactions.ToListAsync());
    }

    [Fact]
    public async Task Cancel_restores_stock_and_releases_machine()
    {
        await using var f = await TestFixture.CreateAsync();
        var created = await f.Service.CreateAsync(new NewTransactionRequest(
            f.Customer.CustomerId,
            f.Washer.MachineId,
            f.WashService.ServiceId,
            f.Cashier.UserId,
            new[] { new NewTransactionItem(f.Deterjen.ProductId, 2) },
            null), CancellationToken.None);

        await f.Service.CancelAsync(created.TransactionId, CancellationToken.None);

        f.Db.ChangeTracker.Clear();
        Assert.Equal(TransactionStatus.Cancelled, (await f.Db.Transactions.SingleAsync(t => t.TransactionId == created.TransactionId)).Status);
        Assert.Equal(MachineStatus.Available, (await f.Db.Machines.SingleAsync(m => m.MachineId == f.Washer.MachineId)).Status);
        Assert.Equal(10, (await f.Db.Products.SingleAsync(p => p.ProductId == f.Deterjen.ProductId)).StockQty);
    }

    [Fact]
    public async Task Finish_marks_transaction_finished_and_releases_machine()
    {
        await using var f = await TestFixture.CreateAsync();
        var created = await f.Service.CreateAsync(new NewTransactionRequest(
            f.Customer.CustomerId,
            f.Washer.MachineId,
            f.WashService.ServiceId,
            f.Cashier.UserId,
            Array.Empty<NewTransactionItem>(),
            null), CancellationToken.None);

        await f.Service.FinishAsync(created.TransactionId, CancellationToken.None);

        f.Db.ChangeTracker.Clear();
        Assert.Equal(TransactionStatus.Finished, (await f.Db.Transactions.SingleAsync(t => t.TransactionId == created.TransactionId)).Status);
        Assert.Equal(MachineStatus.Available, (await f.Db.Machines.SingleAsync(m => m.MachineId == f.Washer.MachineId)).Status);
    }

    [Fact]
    public async Task UpdateItems_replaces_addons_and_recalculates_total()
    {
        await using var f = await TestFixture.CreateAsync();
        var created = await f.Service.CreateAsync(new NewTransactionRequest(
            f.Customer.CustomerId,
            f.Washer.MachineId,
            f.WashService.ServiceId,
            f.Cashier.UserId,
            new[] { new NewTransactionItem(f.Deterjen.ProductId, 1) },
            null), CancellationToken.None);

        await f.Service.UpdateItemsAsync(created.TransactionId, new[]
        {
            new NewTransactionItem(f.Deterjen.ProductId, 3),
            new NewTransactionItem(f.Softener.ProductId, 2)
        }, null, CancellationToken.None);

        f.Db.ChangeTracker.Clear();
        var saved = await f.Db.Transactions.Include(t => t.Items).SingleAsync(t => t.TransactionId == created.TransactionId);
        Assert.Equal(31000m, saved.TotalPrice);
        Assert.Equal(2, saved.Items.Count);
        Assert.Equal(7, (await f.Db.Products.SingleAsync(p => p.ProductId == f.Deterjen.ProductId)).StockQty);
        Assert.Equal(3, (await f.Db.Products.SingleAsync(p => p.ProductId == f.Softener.ProductId)).StockQty);
    }
}

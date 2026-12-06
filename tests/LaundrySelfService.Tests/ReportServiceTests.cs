using LaundrySelfService.Data;
using LaundrySelfService.Models;
using LaundrySelfService.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace LaundrySelfService.Tests;

public class ReportServiceTests
{
    private sealed class TestFixture : IAsyncDisposable
    {
        private readonly SqliteConnection _connection;

        public AppDbContext Db { get; }
        public ReportService Service { get; }

        private TestFixture(SqliteConnection connection, AppDbContext db, ReportService service)
        {
            _connection = connection;
            Db = db;
            Service = service;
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
                FullName = "Kasir Satu",
                Username = "kasir1",
                PasswordHash = "hash",
                Role = UserRole.Cashier
            };
            var customer = new Customer { FullName = "Budi", Phone = "0812" };
            var washer = new Machine { MachineCode = "W-01", Type = MachineType.Washer, CapacityKg = 8m };
            var dryer = new Machine { MachineCode = "D-01", Type = MachineType.Dryer, CapacityKg = 10m };
            var wash = new Service { Name = "Wash", MachineType = MachineType.Washer, DurationMinutes = 30, Price = 24000m };
            var dry = new Service { Name = "Dry", MachineType = MachineType.Dryer, DurationMinutes = 30, Price = 12000m };

            db.AddRange(cashier, customer, washer, dryer, wash, dry);
            await db.SaveChangesAsync();

            var day1 = new DateTime(2026, 12, 4, 10, 0, 0);
            var day2 = new DateTime(2026, 12, 5, 10, 0, 0);
            var day3 = new DateTime(2026, 12, 6, 10, 0, 0);
            var outside = new DateTime(2026, 12, 7, 10, 0, 0);

            var finished = new Transaction
            {
                TransactionCode = "TRX-20261204-0001",
                CustomerId = customer.CustomerId,
                MachineId = washer.MachineId,
                ServiceId = wash.ServiceId,
                UserId = cashier.UserId,
                StartTime = day1,
                EndTime = day1.AddMinutes(30),
                TotalPrice = 24000m,
                Status = TransactionStatus.Finished
            };
            finished.Payments.Add(new Payment { Method = PaymentMethod.Cash, AmountPaid = 10000m, PaidAt = day1 });
            finished.Payments.Add(new Payment { Method = PaymentMethod.QRIS, AmountPaid = 14000m, PaidAt = day1.AddMinutes(5) });

            var running = new Transaction
            {
                TransactionCode = "TRX-20261204-0002",
                CustomerId = customer.CustomerId,
                MachineId = washer.MachineId,
                ServiceId = wash.ServiceId,
                UserId = cashier.UserId,
                StartTime = day1.AddHours(1),
                EndTime = day1.AddMinutes(90),
                TotalPrice = 24000m,
                Status = TransactionStatus.Running
            };

            var cancelled = new Transaction
            {
                TransactionCode = "TRX-20261205-0003",
                CustomerId = customer.CustomerId,
                MachineId = washer.MachineId,
                ServiceId = wash.ServiceId,
                UserId = cashier.UserId,
                StartTime = day2,
                EndTime = day2.AddMinutes(30),
                TotalPrice = 24000m,
                Status = TransactionStatus.Cancelled
            };

            var dryerFinished = new Transaction
            {
                TransactionCode = "TRX-20261206-0004",
                CustomerId = customer.CustomerId,
                MachineId = dryer.MachineId,
                ServiceId = dry.ServiceId,
                UserId = cashier.UserId,
                StartTime = day3,
                EndTime = day3.AddMinutes(30),
                TotalPrice = 12000m,
                Status = TransactionStatus.Finished
            };
            dryerFinished.Payments.Add(new Payment
            {
                Method = PaymentMethod.Transfer,
                AmountPaid = 12000m,
                PaidAt = day3
            });

            var outsideRange = new Transaction
            {
                TransactionCode = "TRX-20261207-0005",
                CustomerId = customer.CustomerId,
                MachineId = dryer.MachineId,
                ServiceId = dry.ServiceId,
                UserId = cashier.UserId,
                StartTime = outside,
                EndTime = outside.AddMinutes(30),
                TotalPrice = 12000m,
                Status = TransactionStatus.Finished
            };
            outsideRange.Payments.Add(new Payment
            {
                Method = PaymentMethod.Cash,
                AmountPaid = 12000m,
                PaidAt = outside
            });

            db.Transactions.AddRange(finished, running, cancelled, dryerFinished, outsideRange);
            await db.SaveChangesAsync();
            db.ChangeTracker.Clear();

            return new TestFixture(connection, db, new ReportService(db));
        }

        public async ValueTask DisposeAsync()
        {
            await Db.DisposeAsync();
            await _connection.DisposeAsync();
        }
    }

    [Fact]
    public async Task Report_groups_revenue_usage_payment_methods_and_cashiers()
    {
        await using var f = await TestFixture.CreateAsync();

        var report = await f.Service.GetAsync(
            new DateOnly(2026, 12, 4),
            new DateOnly(2026, 12, 6),
            CancellationToken.None);

        Assert.Equal(3, report.RevenueByDay.Count);

        Assert.Equal(new DateOnly(2026, 12, 4), report.RevenueByDay[0].Date);
        Assert.Equal(2, report.RevenueByDay[0].TransactionCount);
        Assert.Equal(24000m, report.RevenueByDay[0].Revenue);

        Assert.Equal(new DateOnly(2026, 12, 5), report.RevenueByDay[1].Date);
        Assert.Equal(0, report.RevenueByDay[1].TransactionCount);
        Assert.Equal(0m, report.RevenueByDay[1].Revenue);

        Assert.Equal(new DateOnly(2026, 12, 6), report.RevenueByDay[2].Date);
        Assert.Equal(1, report.RevenueByDay[2].TransactionCount);
        Assert.Equal(12000m, report.RevenueByDay[2].Revenue);

        Assert.Equal(36000m, report.TotalRevenue);
        Assert.Equal(3, report.TotalTransactions);

        var washer = report.MachineUsage.Single(r => r.MachineCode == "W-01");
        Assert.Equal(2, washer.UsageCount);
        Assert.Equal(24000m, washer.Revenue);

        var dryer = report.MachineUsage.Single(r => r.MachineCode == "D-01");
        Assert.Equal(1, dryer.UsageCount);
        Assert.Equal(12000m, dryer.Revenue);

        Assert.Equal(3, report.PaymentMethods.Count);
        Assert.Equal(10000m, report.PaymentMethods.Single(r => r.Method == PaymentMethod.Cash).Total);
        Assert.Equal(14000m, report.PaymentMethods.Single(r => r.Method == PaymentMethod.QRIS).Total);
        Assert.Equal(12000m, report.PaymentMethods.Single(r => r.Method == PaymentMethod.Transfer).Total);

        var cashier = Assert.Single(report.Cashiers);
        Assert.Equal("Kasir Satu", cashier.FullName);
        Assert.Equal(4, cashier.TransactionCount);
        Assert.Equal(3, cashier.PaymentCount);
        Assert.Equal(36000m, cashier.TotalCollected);
    }
}

using LaundrySelfService.Data;
using LaundrySelfService.Models;
using LaundrySelfService.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace LaundrySelfService.Tests;

public class MachineServiceTests
{
    private static readonly DateTime Now = new(2026, 12, 4, 10, 0, 0);

    private sealed class FakeClock : IClock
    {
        public DateTime Now => MachineServiceTests.Now;
    }

    private sealed class TestFixture : IAsyncDisposable
    {
        private readonly SqliteConnection _connection;

        public AppDbContext Db { get; }
        public MachineService Service { get; }
        public Machine Washer { get; }

        private TestFixture(SqliteConnection connection, AppDbContext db, MachineService service, Machine washer)
        {
            _connection = connection;
            Db = db;
            Service = service;
            Washer = washer;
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

            var washer = new Machine
            {
                MachineCode = "W-01",
                Type = MachineType.Washer,
                CapacityKg = 8m,
                Status = MachineStatus.Available
            };

            db.Machines.Add(washer);
            await db.SaveChangesAsync();
            db.ChangeTracker.Clear();

            var transactions = new TransactionService(db, new PricingService(), new FakeClock());
            return new TestFixture(connection, db, new MachineService(transactions, db), washer);
        }

        public async Task SetMachineStatusAsync(MachineStatus status)
        {
            var machine = await Db.Machines.SingleAsync(m => m.MachineId == Washer.MachineId);
            machine.Status = status;
            await Db.SaveChangesAsync();
            Db.ChangeTracker.Clear();
        }

        public async ValueTask DisposeAsync()
        {
            await Db.DisposeAsync();
            await _connection.DisposeAsync();
        }
    }

    [Fact]
    public async Task OpenMaintenance_marks_machine_out_of_service_and_creates_open_log()
    {
        await using var f = await TestFixture.CreateAsync();

        var log = await f.Service.OpenMaintenanceAsync(
            f.Washer.MachineId,
            new DateOnly(2026, 12, 4),
            "Ganti karet pintu",
            50000m,
            CancellationToken.None);

        Assert.Equal(MaintenanceStatus.Open, log.Status);
        Assert.Equal(f.Washer.MachineId, log.MachineId);

        f.Db.ChangeTracker.Clear();
        Assert.Equal(MachineStatus.OutOfService,
            (await f.Db.Machines.SingleAsync(m => m.MachineId == f.Washer.MachineId)).Status);
        Assert.Single(await f.Db.MaintenanceLogs.ToListAsync());
    }

    [Fact]
    public async Task OpenMaintenance_rejects_machine_that_is_in_use()
    {
        await using var f = await TestFixture.CreateAsync();
        await f.SetMachineStatusAsync(MachineStatus.InUse);

        await Assert.ThrowsAsync<BusinessRuleException>(() => f.Service.OpenMaintenanceAsync(
            f.Washer.MachineId,
            new DateOnly(2026, 12, 4),
            "Servis",
            25000m,
            CancellationToken.None));

        Assert.Empty(await f.Db.MaintenanceLogs.ToListAsync());
    }

    [Fact]
    public async Task CloseMaintenance_completes_log_and_releases_machine()
    {
        await using var f = await TestFixture.CreateAsync();
        var log = await f.Service.OpenMaintenanceAsync(
            f.Washer.MachineId,
            new DateOnly(2026, 12, 4),
            "Servis",
            25000m,
            CancellationToken.None);

        await f.Service.CloseMaintenanceAsync(log.LogId, CancellationToken.None);

        f.Db.ChangeTracker.Clear();
        Assert.Equal(MaintenanceStatus.Done,
            (await f.Db.MaintenanceLogs.SingleAsync(l => l.LogId == log.LogId)).Status);
        Assert.Equal(MachineStatus.Available,
            (await f.Db.Machines.SingleAsync(m => m.MachineId == f.Washer.MachineId)).Status);
    }

    [Fact]
    public async Task Reopening_a_log_puts_machine_back_out_of_service()
    {
        await using var f = await TestFixture.CreateAsync();
        var log = await f.Service.OpenMaintenanceAsync(
            f.Washer.MachineId,
            new DateOnly(2026, 12, 4),
            "Servis",
            25000m,
            CancellationToken.None);
        await f.Service.CloseMaintenanceAsync(log.LogId, CancellationToken.None);

        await f.Service.UpdateMaintenanceAsync(
            log.LogId,
            new DateOnly(2026, 12, 4),
            "Servis lanjutan",
            30000m,
            MaintenanceStatus.Open,
            CancellationToken.None);

        f.Db.ChangeTracker.Clear();
        Assert.Equal(MaintenanceStatus.Open,
            (await f.Db.MaintenanceLogs.SingleAsync(l => l.LogId == log.LogId)).Status);
        Assert.Equal(MachineStatus.OutOfService,
            (await f.Db.Machines.SingleAsync(m => m.MachineId == f.Washer.MachineId)).Status);
    }

    [Fact]
    public async Task Deleting_an_open_log_releases_machine()
    {
        await using var f = await TestFixture.CreateAsync();
        var log = await f.Service.OpenMaintenanceAsync(
            f.Washer.MachineId,
            new DateOnly(2026, 12, 4),
            "Servis",
            25000m,
            CancellationToken.None);

        await f.Service.DeleteMaintenanceAsync(log.LogId, CancellationToken.None);

        f.Db.ChangeTracker.Clear();
        Assert.Empty(await f.Db.MaintenanceLogs.ToListAsync());
        Assert.Equal(MachineStatus.Available,
            (await f.Db.Machines.SingleAsync(m => m.MachineId == f.Washer.MachineId)).Status);
    }
}

using LaundrySelfService.Data;
using LaundrySelfService.Models;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace LaundrySelfService.Tests;

public class DbSeederTests
{
    [Fact]
    public async Task Seed_is_idempotent_and_populates_master_data()
    {
        using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(connection)
            .UseSnakeCaseNamingConvention()
            .Options;

        await using var db = new AppDbContext(options);
        await db.Database.EnsureCreatedAsync();

        await DbSeeder.SeedAsync(db);
        await DbSeeder.SeedAsync(db);

        Assert.Equal(2, await db.Users.CountAsync());
        Assert.Equal(1, await db.Customers.CountAsync());
        Assert.Equal(6, await db.Machines.CountAsync());
        Assert.Equal(4, await db.Services.CountAsync());
        Assert.Equal(5, await db.Products.CountAsync());
        Assert.Contains(await db.Users.ToListAsync(), u => u.Username == "admin");
        Assert.Contains(await db.Users.ToListAsync(), u => u.Username == "kasir");
    }

    [Fact]
    public async Task Seed_with_demo_populates_history_and_stays_idempotent()
    {
        using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(connection)
            .UseSnakeCaseNamingConvention()
            .Options;

        await using var db = new AppDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var now = new DateTime(2026, 12, 7, 15, 0, 0);
        await DbSeeder.SeedAsync(db, seedDemo: true, now);

        var transactionCount = await db.Transactions.CountAsync();
        Assert.True(transactionCount >= 20, $"only {transactionCount} demo transactions");

        await DbSeeder.SeedAsync(db, seedDemo: true, now);
        Assert.Equal(transactionCount, await db.Transactions.CountAsync());

        Assert.Equal(5, await db.Customers.CountAsync());
        Assert.True(await db.Payments.AnyAsync());
        Assert.True(await db.Transactions.AnyAsync(t => t.Status == TransactionStatus.Finished));
        Assert.True(await db.Transactions.AnyAsync(t => t.Status == TransactionStatus.Running));
        Assert.True(await db.Transactions.AnyAsync(t => t.Status == TransactionStatus.Cancelled));

        var codes = await db.Transactions.Select(t => t.TransactionCode).ToListAsync();
        Assert.All(codes, code => Assert.Matches(@"^TRX-\d{8}-\d{4}$", code));

        Assert.True(await db.Machines.AnyAsync(m => m.Status == MachineStatus.InUse));
        Assert.True(await db.Machines.AnyAsync(m => m.Status == MachineStatus.OutOfService));
        Assert.True(await db.Products.AnyAsync(p => p.StockQty < p.MinStock));
        Assert.True(await db.MaintenanceLogs.AnyAsync());
    }
}

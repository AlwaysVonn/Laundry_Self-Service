using LaundrySelfService.Data;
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
}

using LaundrySelfService.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace LaundrySelfService.Data;

public static class DbSeeder
{
    public static async Task SeedAsync(AppDbContext db, CancellationToken ct = default)
    {
        var hasher = new PasswordHasher<User>();

        if (!await db.Users.AnyAsync(ct))
        {
            var admin = new User
            {
                FullName = "Administrator",
                Username = "admin",
                Role = UserRole.Admin
            };
            admin.PasswordHash = hasher.HashPassword(admin, "Admin#12345");

            var cashier = new User
            {
                FullName = "Kasir Demo",
                Username = "kasir",
                Role = UserRole.Cashier
            };
            cashier.PasswordHash = hasher.HashPassword(cashier, "Kasir#12345");

            db.Users.AddRange(admin, cashier);
        }

        if (!await db.Customers.AnyAsync(ct))
        {
            db.Customers.Add(new Customer
            {
                FullName = "Guest",
                Phone = "-"
            });
        }

        if (!await db.Machines.AnyAsync(ct))
        {
            db.Machines.AddRange(
                new Machine { MachineCode = "W-01", Type = MachineType.Washer, CapacityKg = 8m },
                new Machine { MachineCode = "W-02", Type = MachineType.Washer, CapacityKg = 8m },
                new Machine { MachineCode = "W-03", Type = MachineType.Washer, CapacityKg = 12m },
                new Machine { MachineCode = "D-01", Type = MachineType.Dryer, CapacityKg = 10m },
                new Machine { MachineCode = "D-02", Type = MachineType.Dryer, CapacityKg = 10m },
                new Machine { MachineCode = "D-03", Type = MachineType.Dryer, CapacityKg = 15m });
        }

        if (!await db.Services.AnyAsync(ct))
        {
            db.Services.AddRange(
                new Service { Name = "Wash 8 kg", MachineType = MachineType.Washer, DurationMinutes = 30, Price = 15000m },
                new Service { Name = "Wash 12 kg", MachineType = MachineType.Washer, DurationMinutes = 35, Price = 22000m },
                new Service { Name = "Dry 30 Minutes", MachineType = MachineType.Dryer, DurationMinutes = 30, Price = 12000m },
                new Service { Name = "Wash + Dry", MachineType = MachineType.Washer, DurationMinutes = 60, Price = 30000m });
        }

        if (!await db.Products.AnyAsync(ct))
        {
            db.Products.AddRange(
                new Product { Name = "Deterjen Sachet", UnitPrice = 2000m, StockQty = 40, MinStock = 10 },
                new Product { Name = "Pelembut Sachet", UnitPrice = 2000m, StockQty = 30, MinStock = 10 },
                new Product { Name = "Laundry Bag", UnitPrice = 10000m, StockQty = 15, MinStock = 5 },
                new Product { Name = "Pewangi", UnitPrice = 5000m, StockQty = 20, MinStock = 5 },
                new Product { Name = "Plastik Packing", UnitPrice = 1000m, StockQty = 50, MinStock = 15 });
        }

        await db.SaveChangesAsync(ct);
    }
}

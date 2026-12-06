using LaundrySelfService.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace LaundrySelfService.Data;

public static class DbSeeder
{
    /// <summary>
    /// Seeds the master data that every installation needs. Demo history is only
    /// created when <paramref name="seedDemo"/> is true, so a production database
    /// stays clean while local and staging environments get a populated UI.
    /// </summary>
    public static async Task SeedAsync(
        AppDbContext db,
        bool seedDemo = false,
        DateTime? now = null,
        CancellationToken ct = default)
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

        if (!seedDemo || await db.Transactions.AnyAsync(ct))
        {
            return;
        }

        await SeedDemoAsync(db, now ?? DateTime.Now, ct);
    }

    private static async Task SeedDemoAsync(AppDbContext db, DateTime now, CancellationToken ct)
    {
        var cashier = await db.Users.SingleAsync(u => u.Username == "kasir", ct);
        var machines = await db.Machines.OrderBy(m => m.MachineCode).ToListAsync(ct);
        var services = await db.Services.OrderBy(s => s.ServiceId).ToListAsync(ct);
        var products = await db.Products.OrderBy(p => p.ProductId).ToListAsync(ct);

        var demoCustomers = new[]
        {
            new Customer { FullName = "Budi Santoso", Phone = "081234567001", Email = "budi@example.com" },
            new Customer { FullName = "Siti Rahmawati", Phone = "081234567002", Email = "siti@example.com" },
            new Customer { FullName = "Andi Pratama", Phone = "081234567003" },
            new Customer { FullName = "Maya Lestari", Phone = "081234567004", Email = "maya@example.com" }
        };

        db.Customers.AddRange(demoCustomers);
        await db.SaveChangesAsync(ct);

        var washers = machines.Where(m => m.Type == MachineType.Washer).ToList();
        var dryers = machines.Where(m => m.Type == MachineType.Dryer).ToList();
        var washerServices = services.Where(s => s.MachineType == MachineType.Washer).ToList();
        var dryerServices = services.Where(s => s.MachineType == MachineType.Dryer).ToList();

        // Keep the out-of-service washer out of the historical rotation.
        var historyWashers = washers.Where(m => m.MachineCode != "W-03").DefaultIfEmpty(washers[0]).ToList();

        var random = new Random(20261207);
        var methods = new[] { PaymentMethod.Cash, PaymentMethod.QRIS, PaymentMethod.Transfer };
        var transactions = new List<Transaction>();
        var index = 0;

        // Six previous days of finished transactions, three per day.
        for (var dayOffset = 6; dayOffset >= 1; dayOffset--)
        {
            var day = now.Date.AddDays(-dayOffset);
            var slots = new[] { new TimeSpan(9, 15, 0), new TimeSpan(13, 30, 0), new TimeSpan(17, 45, 0) };

            foreach (var slot in slots)
            {
                var useDryer = index % 3 == 2;
                var service = useDryer
                    ? dryerServices[index % dryerServices.Count]
                    : washerServices[index % washerServices.Count];
                var machine = useDryer
                    ? dryers[index % dryers.Count]
                    : historyWashers[index % historyWashers.Count];
                var customer = demoCustomers[index % demoCustomers.Length];

                transactions.Add(BuildTransaction(
                    day.Add(slot),
                    TransactionStatus.Finished,
                    service,
                    machine,
                    customer.CustomerId,
                    cashier.UserId,
                    products,
                    random,
                    methods[index % methods.Length]));

                index++;
            }
        }

        // Today: a finished transaction, a cancelled one and two still running.
        var finishedService = washerServices[0];
        var finishedMachine = washers.FirstOrDefault(m => m.MachineCode == "W-02") ?? washers[0];
        transactions.Add(BuildTransaction(
            now.AddHours(-4),
            TransactionStatus.Finished,
            finishedService,
            finishedMachine,
            demoCustomers[0].CustomerId,
            cashier.UserId,
            products,
            random,
            PaymentMethod.QRIS));

        var cancelledMachine = dryers.FirstOrDefault(m => m.MachineCode == "D-02") ?? dryers[0];
        transactions.Add(BuildTransaction(
            now.AddHours(-2),
            TransactionStatus.Cancelled,
            dryerServices[0],
            cancelledMachine,
            demoCustomers[1].CustomerId,
            cashier.UserId,
            products,
            random,
            paymentMethod: null));

        var runningWasher = washers.FirstOrDefault(m => m.MachineCode == "W-01") ?? washers[0];
        transactions.Add(BuildTransaction(
            now.AddMinutes(-20),
            TransactionStatus.Running,
            washerServices[^1],
            runningWasher,
            demoCustomers[2].CustomerId,
            cashier.UserId,
            products,
            random,
            paymentMethod: null));

        var runningDryer = dryers.FirstOrDefault(m => m.MachineCode == "D-01") ?? dryers[0];
        transactions.Add(BuildTransaction(
            now.AddMinutes(-10),
            TransactionStatus.Running,
            dryerServices[0],
            runningDryer,
            demoCustomers[3].CustomerId,
            cashier.UserId,
            products,
            random,
            PaymentMethod.Cash,
            partialPayment: true));

        db.Transactions.AddRange(transactions);
        await db.SaveChangesAsync(ct);

        // Codes contain the generated id, so they need a second save.
        foreach (var transaction in transactions.OrderBy(t => t.StartTime).ThenBy(t => t.TransactionId))
        {
            transaction.TransactionCode = $"TRX-{transaction.StartTime:yyyyMMdd}-{transaction.TransactionId:D4}";
        }

        // The demo shows a machine under maintenance and a few products below
        // their minimum stock. Transactions are inserted directly, never through
        // TransactionService, so stock is set explicitly instead of deducted.
        var outOfService = machines.FirstOrDefault(m => m.MachineCode == "W-03") ?? washers[0];
        outOfService.Status = MachineStatus.OutOfService;

        foreach (var running in transactions.Where(t => t.Status == TransactionStatus.Running))
        {
            machines.Single(m => m.MachineId == running.MachineId).Status = MachineStatus.InUse;
        }

        var deterjen = products.FirstOrDefault(p => p.Name == "Deterjen Sachet");
        if (deterjen is not null)
        {
            deterjen.StockQty = 4;
        }

        var pelembut = products.FirstOrDefault(p => p.Name == "Pelembut Sachet");
        if (pelembut is not null)
        {
            pelembut.StockQty = 6;
        }

        var dryer = dryers.FirstOrDefault();
        db.MaintenanceLogs.AddRange(
            new MaintenanceLog
            {
                MachineId = outOfService.MachineId,
                MaintenanceDate = DateOnly.FromDateTime(now.Date.AddDays(-2)),
                Description = "Pengecekan motor pengering dan karet pintu.",
                Cost = 150000m,
                Status = MaintenanceStatus.Open
            },
            new MaintenanceLog
            {
                MachineId = (dryer ?? machines[0]).MachineId,
                MaintenanceDate = DateOnly.FromDateTime(now.Date.AddDays(-5)),
                Description = "Bersihkan filter dan drum pengering.",
                Cost = 75000m,
                Status = MaintenanceStatus.Done
            });

        await db.SaveChangesAsync(ct);
    }

    private static Transaction BuildTransaction(
        DateTime start,
        TransactionStatus status,
        Service service,
        Machine machine,
        int customerId,
        int cashierId,
        IReadOnlyList<Product> products,
        Random random,
        PaymentMethod? paymentMethod,
        bool partialPayment = false)
    {
        var items = new List<TransactionItem>();
        var itemCount = random.Next(0, 3);
        var chosenProducts = new HashSet<int>();

        for (var i = 0; i < itemCount; i++)
        {
            var product = products[random.Next(products.Count)];
            if (!chosenProducts.Add(product.ProductId))
            {
                continue;
            }

            var quantity = random.Next(1, 3);
            items.Add(new TransactionItem
            {
                ProductId = product.ProductId,
                Quantity = quantity,
                SubTotal = product.UnitPrice * quantity
            });
        }

        var total = service.Price + items.Sum(i => i.SubTotal);

        var transaction = new Transaction
        {
            TransactionCode = TemporaryCode(),
            CustomerId = customerId,
            MachineId = machine.MachineId,
            ServiceId = service.ServiceId,
            UserId = cashierId,
            StartTime = start,
            EndTime = start.AddMinutes(service.DurationMinutes),
            TotalPrice = total,
            Status = status,
            Items = items
        };

        if (paymentMethod is not null)
        {
            var amount = paymentMethod.Value == PaymentMethod.Cash
                ? RoundUpCash(total)
                : total;

            if (partialPayment)
            {
                amount = Math.Round(total * 0.5m / 5000m) * 5000m;
                if (amount <= 0 || amount >= total)
                {
                    amount = total / 2;
                }
            }

            transaction.Payments.Add(new Payment
            {
                Method = paymentMethod.Value,
                AmountPaid = amount,
                PaidAt = start.AddMinutes(service.DurationMinutes)
            });
        }

        return transaction;
    }

    private static decimal RoundUpCash(decimal total)
    {
        var rounded = Math.Ceiling(total / 5000m) * 5000m;
        return rounded <= total ? total : rounded;
    }

    private static string TemporaryCode()
    {
        var code = "TMP-" + Guid.NewGuid().ToString("N");
        return code[..30];
    }
}

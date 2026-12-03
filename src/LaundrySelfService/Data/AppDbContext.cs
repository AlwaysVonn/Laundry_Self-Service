using LaundrySelfService.Models;
using Microsoft.EntityFrameworkCore;

namespace LaundrySelfService.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Machine> Machines => Set<Machine>();
    public DbSet<Service> Services => Set<Service>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<Transaction> Transactions => Set<Transaction>();
    public DbSet<TransactionItem> TransactionItems => Set<TransactionItem>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<MaintenanceLog> MaintenanceLogs => Set<MaintenanceLog>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<User>(e =>
        {
            e.Property(x => x.FullName).HasMaxLength(100).IsRequired();
            e.Property(x => x.Username).HasMaxLength(50).IsRequired();
            e.HasIndex(x => x.Username).IsUnique();
            e.Property(x => x.PasswordHash).IsRequired();
            e.Property(x => x.Role).HasConversion<string>().HasMaxLength(20).IsRequired();
        });

        b.Entity<Customer>(e =>
        {
            e.Property(x => x.FullName).HasMaxLength(100).IsRequired();
            e.Property(x => x.Phone).HasMaxLength(20).IsRequired();
            e.Property(x => x.Email).HasMaxLength(100);
            e.HasIndex(x => x.Phone);
        });

        b.Entity<Machine>(e =>
        {
            e.Property(x => x.MachineCode).HasMaxLength(20).IsRequired();
            e.HasIndex(x => x.MachineCode).IsUnique();
            e.Property(x => x.Type).HasConversion<string>().HasMaxLength(10).IsRequired();
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
            e.Property(x => x.CapacityKg).HasPrecision(5, 2);
            e.ToTable(t => t.HasCheckConstraint("ck_machines_capacity_positive", "capacity_kg > 0"));
        });

        b.Entity<Service>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(100).IsRequired();
            e.Property(x => x.MachineType).HasConversion<string>().HasMaxLength(10).IsRequired();
            e.Property(x => x.Price).HasPrecision(12, 2);
            e.ToTable(t =>
            {
                t.HasCheckConstraint("ck_services_duration_positive", "duration_minutes > 0");
                t.HasCheckConstraint("ck_services_price_nonnegative", "price >= 0");
            });
        });

        b.Entity<Product>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(100).IsRequired();
            e.Property(x => x.UnitPrice).HasPrecision(12, 2);
            e.ToTable(t =>
            {
                t.HasCheckConstraint("ck_products_stock_nonnegative", "stock_qty >= 0");
                t.HasCheckConstraint("ck_products_min_stock_nonnegative", "min_stock >= 0");
                t.HasCheckConstraint("ck_products_price_nonnegative", "unit_price >= 0");
            });
        });

        b.Entity<Transaction>(e =>
        {
            e.Property(x => x.TransactionCode).HasMaxLength(30).IsRequired();
            e.HasIndex(x => x.TransactionCode).IsUnique();
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
            e.Property(x => x.TotalPrice).HasPrecision(12, 2);
            e.Property(x => x.StartTime).HasColumnType("timestamp without time zone");
            e.Property(x => x.EndTime).HasColumnType("timestamp without time zone");
            e.HasIndex(x => x.StartTime);
            e.HasIndex(x => x.Status);
            e.ToTable(t => t.HasCheckConstraint("ck_transactions_total_nonnegative", "total_price >= 0"));

            e.HasOne(x => x.Customer).WithMany(x => x.Transactions)
                .HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Machine).WithMany(x => x.Transactions)
                .HasForeignKey(x => x.MachineId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Service).WithMany(x => x.Transactions)
                .HasForeignKey(x => x.ServiceId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.User).WithMany(x => x.Transactions)
                .HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<TransactionItem>(e =>
        {
            e.HasKey(x => x.ItemId);
            e.Property(x => x.SubTotal).HasPrecision(12, 2);
            e.ToTable(t =>
            {
                t.HasCheckConstraint("ck_transaction_items_qty_positive", "quantity > 0");
                t.HasCheckConstraint("ck_transaction_items_subtotal_nonnegative", "sub_total >= 0");
            });
            e.HasOne(x => x.Transaction).WithMany(x => x.Items)
                .HasForeignKey(x => x.TransactionId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Product).WithMany(x => x.TransactionItems)
                .HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<Payment>(e =>
        {
            e.Property(x => x.Method).HasConversion<string>().HasMaxLength(20).IsRequired();
            e.Property(x => x.AmountPaid).HasPrecision(12, 2);
            e.Property(x => x.PaidAt).HasColumnType("timestamp without time zone");
            e.HasIndex(x => x.PaidAt);
            e.ToTable(t => t.HasCheckConstraint("ck_payments_amount_positive", "amount_paid > 0"));
            e.HasOne(x => x.Transaction).WithMany(x => x.Payments)
                .HasForeignKey(x => x.TransactionId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<MaintenanceLog>(e =>
        {
            e.HasKey(x => x.LogId);
            e.Property(x => x.Description).IsRequired();
            e.Property(x => x.Cost).HasPrecision(12, 2);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
            e.HasIndex(x => new { x.MachineId, x.Status });
            e.ToTable(t => t.HasCheckConstraint("ck_maintenance_logs_cost_nonnegative", "cost >= 0"));
            e.HasOne(x => x.Machine).WithMany(x => x.MaintenanceLogs)
                .HasForeignKey(x => x.MachineId).OnDelete(DeleteBehavior.Restrict);
        });

        // PostgreSQL's xmin system column as the optimistic concurrency token.
        if (Database.ProviderName == "Npgsql.EntityFrameworkCore.PostgreSQL")
        {
            b.Entity<Transaction>().Property(x => x.Version).IsRowVersion();
            b.Entity<Product>().Property(x => x.Version).IsRowVersion();
        }
    }
}

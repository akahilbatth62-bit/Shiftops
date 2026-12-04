using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using ShiftOps.Api.Domain;

namespace ShiftOps.Api.Data;

/// <summary>
/// The EF Core "unit of work". Each DbSet is a table; LINQ queries against them are
/// translated to SQL. The class is abstract because each database provider gets its
/// own subclass (SqlServer / Sqlite) with its OWN migrations folder — SQL Server and
/// SQLite generate different column types, so one migration set can't serve both.
/// </summary>
public abstract class ShiftOpsDbContext : DbContext
{
    protected ShiftOpsDbContext(DbContextOptions options) : base(options)
    {
    }

    public DbSet<User> Users => Set<User>();
    public DbSet<InventoryItem> InventoryItems => Set<InventoryItem>();
    public DbSet<InventoryCount> InventoryCounts => Set<InventoryCount>();
    public DbSet<InventoryCountLine> InventoryCountLines => Set<InventoryCountLine>();
    public DbSet<WasteEntry> WasteEntries => Set<WasteEntry>();
    public DbSet<SupplyOrder> SupplyOrders => Set<SupplyOrder>();
    public DbSet<SupplyOrderLine> SupplyOrderLines => Set<SupplyOrderLine>();
    public DbSet<ShiftReport> ShiftReports => Set<ShiftReport>();
    public DbSet<ShiftReportChecklistItem> ShiftReportChecklistItems => Set<ShiftReportChecklistItem>();
    public DbSet<ChecklistTask> ChecklistTasks => Set<ChecklistTask>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // Money: 2 decimal places unless a property overrides it (unit costs use 4).
        configurationBuilder.Properties<decimal>().HavePrecision(18, 2);

        // Databases don't store DateTimeKind, so values read back as "Unspecified" and get serialized
        // without a trailing "Z" — browsers would then treat them as LOCAL time. Every DateTime here is
        // UTC by convention (the *Utc suffix), so mark them as UTC on the way out of the database.
        configurationBuilder.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();
        configurationBuilder.Properties<DateTime?>().HaveConversion<UtcDateTimeConverter>();

        // Store every enum as its name ("Manager", "Expired") instead of 0/1/2.
        configurationBuilder.Properties<Enum>().HaveConversion<string>().HaveMaxLength(32);
    }

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<User>(e =>
        {
            e.Property(u => u.Username).HasMaxLength(64).IsRequired();
            e.Property(u => u.DisplayName).HasMaxLength(128).IsRequired();
            e.Property(u => u.PasswordHash).HasMaxLength(256).IsRequired();
            e.HasIndex(u => u.Username).IsUnique();
        });

        b.Entity<InventoryItem>(e =>
        {
            e.Property(i => i.Name).HasMaxLength(128).IsRequired();
            e.Property(i => i.Unit).HasMaxLength(32).IsRequired();
            e.Property(i => i.UnitCost).HasPrecision(18, 4);
            e.HasIndex(i => i.Name).IsUnique();
            e.HasIndex(i => i.Category);
        });

        b.Entity<InventoryCount>(e =>
        {
            e.Property(c => c.Notes).HasMaxLength(500);
            e.HasIndex(c => c.BusinessDate);
            // Restrict: deleting a user must not silently delete their history.
            e.HasOne(c => c.CountedBy).WithMany().HasForeignKey(c => c.CountedByUserId).OnDelete(DeleteBehavior.Restrict);
            e.HasMany(c => c.Lines).WithOne().HasForeignKey(l => l.InventoryCountId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<InventoryCountLine>(e =>
        {
            e.HasOne(l => l.InventoryItem).WithMany().HasForeignKey(l => l.InventoryItemId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<WasteEntry>(e =>
        {
            e.Property(w => w.UnitCost).HasPrecision(18, 4);
            e.Property(w => w.Notes).HasMaxLength(500);
            e.HasIndex(w => w.BusinessDate); // every waste report filters by date
            e.HasOne(w => w.InventoryItem).WithMany().HasForeignKey(w => w.InventoryItemId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(w => w.LoggedBy).WithMany().HasForeignKey(w => w.LoggedByUserId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<SupplyOrder>(e =>
        {
            e.Property(o => o.Notes).HasMaxLength(500);
            e.HasIndex(o => o.Status);
            e.HasOne(o => o.CreatedBy).WithMany().HasForeignKey(o => o.CreatedByUserId).OnDelete(DeleteBehavior.Restrict);
            e.HasMany(o => o.Lines).WithOne().HasForeignKey(l => l.SupplyOrderId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<SupplyOrderLine>(e =>
        {
            e.Property(l => l.UnitCost).HasPrecision(18, 4);
            e.HasOne(l => l.InventoryItem).WithMany().HasForeignKey(l => l.InventoryItemId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<ShiftReport>(e =>
        {
            e.Property(r => r.Notes).HasMaxLength(1000);
            e.Property(r => r.ManagerComment).HasMaxLength(1000);
            // Business rule enforced by the database too: one report per shift per day.
            e.HasIndex(r => new { r.BusinessDate, r.Shift }).IsUnique();
            e.HasOne(r => r.Supervisor).WithMany().HasForeignKey(r => r.SupervisorUserId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(r => r.ReviewedBy).WithMany().HasForeignKey(r => r.ReviewedByUserId).OnDelete(DeleteBehavior.Restrict);
            e.HasMany(r => r.ChecklistItems).WithOne().HasForeignKey(c => c.ShiftReportId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<ShiftReportChecklistItem>(e => e.Property(c => c.Description).HasMaxLength(200).IsRequired());
        b.Entity<ChecklistTask>(e => e.Property(c => c.Description).HasMaxLength(200).IsRequired());
    }
}

/// <summary>Writes DateTimes unchanged and reads them back with Kind = Utc.</summary>
public class UtcDateTimeConverter() : ValueConverter<DateTime, DateTime>(
    v => v.Kind == DateTimeKind.Local ? v.ToUniversalTime() : v,
    v => DateTime.SpecifyKind(v, DateTimeKind.Utc));

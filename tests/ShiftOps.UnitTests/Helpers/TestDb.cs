using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using ShiftOps.Api.Auth;
using ShiftOps.Api.Common;
using ShiftOps.Api.Data;
using ShiftOps.Api.Domain;

namespace ShiftOps.UnitTests.Helpers;

/// <summary>
/// A real SQLite database that lives only in memory for the duration of one test.
/// Why not EF's "InMemory" provider? It isn't relational: it ignores unique indexes and
/// foreign keys and can't run real SQL, so tests could pass while production fails.
/// </summary>
public sealed class TestDb : IDisposable
{
    private readonly SqliteConnection _connection;

    // Monday 15 June 2026, 12:00 in Toronto (16:00 UTC). Frozen so date logic is predictable.
    public static readonly DateTimeOffset FixedNow = new(2026, 6, 15, 16, 0, 0, TimeSpan.Zero);
    public static readonly DateOnly Today = new(2026, 6, 15);

    public ShiftOpsDbContext Db { get; }
    public FixedTimeProvider Time { get; } = new(FixedNow);
    public BusinessClock Clock { get; }
    public FakeCurrentUser CurrentUser { get; } = new();
    public IOptions<StoreOptions> Store { get; } = Options.Create(new StoreOptions());

    public User Manager { get; }
    public User Supervisor { get; }

    public TestDb()
    {
        // The in-memory DB is deleted when the connection closes, so we hold it open.
        _connection = new SqliteConnection("Data Source=:memory:");
        _connection.Open();
        var options = new DbContextOptionsBuilder<SqliteShiftOpsDbContext>().UseSqlite(_connection).Options;
        Db = new SqliteShiftOpsDbContext(options);
        Db.Database.Migrate(); // runs the real migrations: also proves they work

        Clock = new BusinessClock(Time, Store);

        Manager = new User { Username = "m", DisplayName = "Mgr", Role = UserRole.Manager, PasswordHash = "x" };
        Supervisor = new User { Username = "s", DisplayName = "Sup", Role = UserRole.Supervisor, PasswordHash = "x" };
        Db.Users.AddRange(Manager, Supervisor);
        Db.SaveChanges();
        CurrentUser.UserId = Manager.Id;
    }

    public InventoryItem AddItem(string name, decimal par, decimal current, decimal unitCost = 1m, decimal caseSize = 1,
        ItemCategory category = ItemCategory.Patties, bool active = true)
    {
        var item = new InventoryItem
        {
            Name = name, Category = category, Unit = "each", ParLevel = par, CurrentCount = current,
            UnitCost = unitCost, CaseSize = caseSize, IsActive = active,
        };
        Db.InventoryItems.Add(item);
        Db.SaveChanges();
        return item;
    }

    /// <summary>Reload from the database to prove changes were actually saved.</summary>
    public T Reload<T>(T entity) where T : class
    {
        Db.Entry(entity).Reload();
        return entity;
    }

    public void Dispose()
    {
        Db.Dispose();
        _connection.Dispose();
    }
}

public class FixedTimeProvider(DateTimeOffset now) : TimeProvider
{
    public DateTimeOffset Now { get; set; } = now;
    public override DateTimeOffset GetUtcNow() => Now;
}

public class FakeCurrentUser : ICurrentUser
{
    public int UserId { get; set; }
    public string Role { get; set; } = "Manager";
    public bool IsInRole(string role) => role == Role;
}

using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using ShiftOps.Api.Data;
using ShiftOps.Api.Domain;
using ShiftOps.UnitTests.Helpers;

namespace ShiftOps.UnitTests.Services;

public class DataSeederTests
{
    [Fact]
    public async Task Seeds_thirty_days_of_history_for_every_role_and_is_idempotent()
    {
        using var t = new TestDb();
        // TestDb adds two users; clear them so the seeder runs on an "empty" database.
        t.Db.Users.RemoveRange(t.Db.Users);
        await t.Db.SaveChangesAsync();

        var hasher = new PasswordHasher<User>();
        await DataSeeder.SeedAsync(t.Db, hasher, TestDb.Today, TestDb.FixedNow.UtcDateTime);
        await DataSeeder.SeedAsync(t.Db, hasher, TestDb.Today, TestDb.FixedNow.UtcDateTime); // second run must do nothing

        (await t.Db.Users.Select(u => u.Role).Distinct().CountAsync()).Should().Be(3);
        (await t.Db.Users.CountAsync()).Should().Be(5);
        var reportDates = await t.Db.ShiftReports.Select(r => r.BusinessDate).Distinct().ToListAsync();
        reportDates.Should().HaveCount(DataSeeder.HistoryDays);
        reportDates.Max().Should().Be(TestDb.Today);
        (await t.Db.WasteEntries.AnyAsync()).Should().BeTrue();
        (await t.Db.InventoryItems.CountAsync(i => i.CurrentCount < i.ParLevel)).Should().BeGreaterThan(0, "the demo needs low-stock alerts");
        (await t.Db.SupplyOrders.Select(o => o.Status).Distinct().ToListAsync())
            .Should().BeEquivalentTo([OrderStatus.Received, OrderStatus.Submitted]);

        var manager = await t.Db.Users.SingleAsync(u => u.Username == DataSeeder.ManagerUsername);
        hasher.VerifyHashedPassword(manager, manager.PasswordHash, DataSeeder.ManagerPassword)
            .Should().NotBe(PasswordVerificationResult.Failed);
    }

    [Fact]
    public async Task Seeded_timestamps_are_never_in_the_future()
    {
        using var t = new TestDb();
        t.Db.Users.RemoveRange(t.Db.Users);
        await t.Db.SaveChangesAsync();
        var now = TestDb.FixedNow.UtcDateTime;

        await DataSeeder.SeedAsync(t.Db, new PasswordHasher<User>(), TestDb.Today, now);

        (await t.Db.ShiftReports.MaxAsync(r => r.SubmittedAtUtc)).Should().BeOnOrBefore(now);
        (await t.Db.WasteEntries.MaxAsync(w => w.CreatedAtUtc)).Should().BeOnOrBefore(now);
        (await t.Db.InventoryCounts.MaxAsync(c => c.CreatedAtUtc)).Should().BeOnOrBefore(now);
        (await t.Db.SupplyOrders.MaxAsync(o => o.CreatedAtUtc)).Should().BeOnOrBefore(now);
        (await t.Db.WasteEntries.AnyAsync(w => w.BusinessDate == TestDb.Today && w.Shift == ShiftType.Close))
            .Should().BeFalse("today's closing shift hasn't happened yet");
    }
}

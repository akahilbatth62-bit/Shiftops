using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using ShiftOps.Api.Domain;
using ShiftOps.Api.Domain.Rules;

namespace ShiftOps.Api.Data;

/// <summary>
/// Creates a realistic demo store: staff accounts, ~27 inventory items and 30 days of
/// shift reports, waste, stock counts and supplier orders, ending "today".
/// A fixed Random seed makes the data the same on every machine (handy for demos and tests).
/// </summary>
public static class DataSeeder
{
    public const string ManagerUsername = "manager";
    public const string ManagerPassword = "Manager123!";
    public const string SupervisorUsername = "supervisor";
    public const string SupervisorPassword = "Supervisor123!";
    public const string CrewUsername = "crew";
    public const string CrewPassword = "Crew123!";

    public const int HistoryDays = 30;
    private const decimal HourlyRate = 17.60m; // Ontario general minimum wage (Oct 2025)
    private const decimal CashTolerance = 5m;

    public static async Task SeedAsync(ShiftOpsDbContext db, IPasswordHasher<User> hasher, DateOnly today, DateTime utcNow, CancellationToken ct = default)
    {
        if (await db.Users.AnyAsync(ct)) return; // idempotent: never seed twice

        var rng = new Random(42);

        // ---------- Users ----------
        User MakeUser(string username, string name, UserRole role, string password)
        {
            var u = new User { Username = username, DisplayName = name, Role = role };
            u.PasswordHash = hasher.HashPassword(u, password);
            return u;
        }

        var manager = MakeUser(ManagerUsername, "Maria Santos", UserRole.Manager, ManagerPassword);
        var supervisor = MakeUser(SupervisorUsername, "Jordan Lee", UserRole.Supervisor, SupervisorPassword);
        var supervisor2 = MakeUser("supervisor2", "Alex Chen", UserRole.Supervisor, SupervisorPassword);
        var crew = MakeUser(CrewUsername, "Sam Patel", UserRole.Crew, CrewPassword);
        var crew2 = MakeUser("crew2", "Taylor Nguyen", UserRole.Crew, CrewPassword);
        db.Users.AddRange(manager, supervisor, supervisor2, crew, crew2);

        // ---------- Checklist templates ----------
        string[] opening =
        [
            "Turn on fryers and grills; verify cooking temperatures",
            "Check walk-in cooler (≤ 4°C) and freezer (≤ -18°C) temperatures",
            "Calibrate probe thermometers",
            "Count opening cash float",
            "Stock front counter, condiments and packaging",
            "Check date labels and discard expired product",
        ];
        string[] closing =
        [
            "Filter fryer oil and record oil quality",
            "Clean and sanitize grills, boards and prep tables",
            "Clean drink station and nozzles",
            "Count cash drawer and prepare deposit",
            "Take out garbage, recycling and organics",
            "Lock doors and set alarm",
        ];
        db.ChecklistTasks.AddRange(opening.Select((d, i) => new ChecklistTask { Phase = ChecklistPhase.Opening, Description = d, SortOrder = i + 1 }));
        db.ChecklistTasks.AddRange(closing.Select((d, i) => new ChecklistTask { Phase = ChecklistPhase.Closing, Description = d, SortOrder = i + 1 }));

        // ---------- Inventory items ----------
        var items = new List<InventoryItem>
        {
            Item("Sesame Seed Buns", ItemCategory.Buns, "dozen", 40, 2.40m, 6),
            Item("Brioche Buns", ItemCategory.Buns, "dozen", 15, 4.80m, 4),
            Item("Tortilla Wraps", ItemCategory.Buns, "pack (12)", 10, 3.90m, 6),
            Item("Beef Patties 4oz", ItemCategory.Patties, "each", 600, 0.85m, 120),
            Item("Chicken Breast Fillets", ItemCategory.Patties, "each", 300, 1.35m, 60),
            Item("Plant-Based Patties", ItemCategory.Patties, "each", 80, 1.95m, 40),
            Item("Chicken Nuggets", ItemCategory.Patties, "kg", 40, 9.50m, 10),
            Item("Bacon Strips", ItemCategory.Patties, "kg", 15, 14.00m, 5),
            Item("Iceberg Lettuce", ItemCategory.Produce, "head", 30, 2.10m, 24),
            Item("Tomatoes", ItemCategory.Produce, "kg", 25, 3.80m, 10),
            Item("White Onions", ItemCategory.Produce, "kg", 15, 1.90m, 10),
            Item("Dill Pickle Slices", ItemCategory.Produce, "jar (4L)", 6, 11.50m, 4),
            Item("Frozen French Fries", ItemCategory.Produce, "bag (2.5kg)", 60, 7.20m, 6),
            Item("Ketchup", ItemCategory.Sauces, "bag (1.5 gal)", 8, 18.00m, 2),
            Item("Mayonnaise", ItemCategory.Sauces, "bag (1 gal)", 6, 16.50m, 2),
            Item("Signature Burger Sauce", ItemCategory.Sauces, "bag (1 gal)", 6, 19.75m, 2),
            Item("BBQ Dip Cups", ItemCategory.Sauces, "sleeve (100)", 6, 12.00m, 4),
            Item("Burger Clamshells", ItemCategory.Packaging, "sleeve (250)", 12, 21.00m, 4),
            Item("Fry Cartons Medium", ItemCategory.Packaging, "sleeve (500)", 6, 24.00m, 2),
            Item("Paper Bags Large", ItemCategory.Packaging, "bundle (500)", 4, 31.00m, 2),
            Item("Cups 21oz", ItemCategory.Packaging, "sleeve (50)", 30, 4.25m, 20),
            Item("Lids 21oz", ItemCategory.Packaging, "sleeve (100)", 15, 3.10m, 10),
            Item("Napkins", ItemCategory.Packaging, "pack (500)", 10, 5.60m, 12),
            Item("Cola Syrup BIB", ItemCategory.Beverages, "box (5 gal)", 4, 112.00m, 1),
            Item("Iced Tea Syrup BIB", ItemCategory.Beverages, "box (5 gal)", 2, 98.00m, 1),
            Item("Orange Juice Bottles", ItemCategory.Beverages, "each", 48, 1.10m, 24),
            Item("Bottled Water", ItemCategory.Beverages, "each", 72, 0.45m, 24),
        };

        // Current stock: most items comfortably stocked, a handful below par so the
        // dashboard and order suggestion have something to show.
        string[] lowStock = ["Beef Patties 4oz", "Iceberg Lettuce", "Frozen French Fries", "Ketchup", "Cups 21oz", "Brioche Buns", "Cola Syrup BIB"];
        foreach (var item in items)
        {
            var ratio = lowStock.Contains(item.Name) ? 0.25 + rng.NextDouble() * 0.5 : 1.0 + rng.NextDouble() * 0.4;
            item.CurrentCount = Math.Round(item.ParLevel * (decimal)ratio, item.Unit == "kg" ? 1 : 0);
        }
        db.InventoryItems.AddRange(items);
        await db.SaveChangesAsync(ct); // need generated ids for the history below

        var supervisors = new[] { supervisor, supervisor2 };
        var firstDay = today.AddDays(-(HistoryDays - 1));

        // Weekend rush: Friday/Saturday are the busiest days for a suburban QSR.
        static decimal DayFactor(DayOfWeek d) => d switch
        {
            DayOfWeek.Monday => 0.85m, DayOfWeek.Tuesday => 0.85m, DayOfWeek.Wednesday => 0.92m,
            DayOfWeek.Thursday => 0.97m, DayOfWeek.Friday => 1.22m, DayOfWeek.Saturday => 1.30m,
            _ => 1.08m,
        };

        for (var date = firstDay; date <= today; date = date.AddDays(1))
        {
            var dayIndex = date.DayNumber - firstDay.DayNumber;
            var isToday = date == today;
            // Approximate local midnight in UTC (Toronto is UTC-5/-4); times below are local hours.
            // At() clamps every timestamp to "now" so today's demo data never appears to be in the future.
            var localMidnightUtc = date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc).AddHours(5);
            DateTime At(double localHours) => Min(localMidnightUtc.AddHours(localHours), utcNow.AddMinutes(-5));

            // ---------- Shift reports (today only has the Open shift so far) ----------
            var shifts = isToday ? new[] { ShiftType.Open } : new[] { ShiftType.Open, ShiftType.Close };
            foreach (var shift in shifts)
            {
                var sup = supervisors[(dayIndex + (int)shift) % 2];
                var baseSales = shift == ShiftType.Open ? 2900m : 3600m;
                var sales = Math.Round(baseSales * DayFactor(date.DayOfWeek) * Noise(rng, 0.10), 2);
                var cashSales = Math.Round(sales * (0.17m + (decimal)rng.NextDouble() * 0.08m), 2);
                var openingFloat = 300m;
                var payouts = rng.Next(0, 5) == 0 ? Math.Round((decimal)rng.Next(800, 4000) / 100m, 2) : 0m;

                // Most drawers balance within a few dollars; roughly 1 in 7 is meaningfully short or over.
                var drawerNoise = rng.Next(0, 7) == 0
                    ? (decimal)rng.Next(-2500, 1500) / 100m
                    : (decimal)rng.Next(-300, 300) / 100m;
                var expected = openingFloat + cashSales - payouts;
                var counted = Math.Round(expected + drawerNoise, 2);
                var cash = CashReconciliation.Calculate(openingFloat, cashSales, payouts, counted, CashTolerance);

                var hours = Math.Round((shift == ShiftType.Open ? 36m : 44m) * DayFactor(date.DayOfWeek) * Noise(rng, 0.08), 1);
                var reviewed = date < today.AddDays(-1);
                var report = new ShiftReport
                {
                    BusinessDate = date,
                    Shift = shift,
                    Status = reviewed ? ShiftReportStatus.Reviewed : ShiftReportStatus.Submitted,
                    SupervisorUserId = sup.Id,
                    SalesTotal = sales,
                    CashSales = cashSales,
                    OpeningFloat = openingFloat,
                    Payouts = payouts,
                    ExpectedCash = cash.ExpectedCash,
                    CountedCash = counted,
                    OverShort = cash.OverShort,
                    LabourHours = hours,
                    HourlyRate = HourlyRate,
                    LabourCost = CostMetrics.LabourCost(hours, HourlyRate),
                    SubmittedAtUtc = At(shift == ShiftType.Open ? 14 : 23), // 2pm / 11pm
                    Notes = cash.Status == CashStatus.Balanced ? null : $"Drawer {cash.Status.ToString().ToLower()} by {Math.Abs(cash.OverShort):C}; recounted twice.",
                    ReviewedByUserId = reviewed ? manager.Id : null,
                    ReviewedAtUtc = reviewed ? At(24 + 10) : null, // next morning
                    ManagerComment = reviewed && cash.Status != CashStatus.Balanced ? "Discussed with supervisor." : null,
                };
                var phaseTasks = shift == ShiftType.Open ? opening : closing;
                var phase = shift == ShiftType.Open ? ChecklistPhase.Opening : ChecklistPhase.Closing;
                report.ChecklistItems.AddRange(phaseTasks.Select(t => new ShiftReportChecklistItem
                {
                    Phase = phase,
                    Description = t,
                    IsCompleted = rng.Next(0, 12) != 0, // occasionally a task is missed
                }));
                db.ShiftReports.Add(report);
            }

            // ---------- Waste (5–9 entries a day, roughly 1–2% of sales) ----------
            var wasteCount = isToday ? 3 : rng.Next(5, 10);
            for (var i = 0; i < wasteCount; i++)
            {
                var (item, reason, qty) = PickWaste(rng, items);
                var shift = isToday || rng.Next(0, 2) == 0 ? ShiftType.Open : ShiftType.Close;
                db.WasteEntries.Add(new WasteEntry
                {
                    InventoryItemId = item.Id,
                    Quantity = qty,
                    Reason = reason,
                    Shift = shift,
                    BusinessDate = date,
                    UnitCost = item.UnitCost,
                    TotalCost = CostMetrics.WasteCost(qty, item.UnitCost),
                    LoggedByUserId = rng.Next(0, 3) == 0 ? supervisor.Id : (rng.Next(0, 2) == 0 ? crew.Id : crew2.Id),
                    CreatedAtUtc = At((shift == ShiftType.Open ? 11 : 20) + rng.Next(0, 120) / 60.0),
                });
            }

            // ---------- Closing inventory count (every night except tonight) ----------
            if (!isToday)
            {
                var count = new InventoryCount
                {
                    BusinessDate = date,
                    Shift = ShiftType.Close,
                    CountedByUserId = supervisors[dayIndex % 2].Id,
                    CreatedAtUtc = At(23.5),
                };
                var isLastCount = date == today.AddDays(-1);
                foreach (var item in items)
                {
                    // The most recent count must match today's on-hand numbers.
                    var counted = isLastCount
                        ? item.CurrentCount
                        : Math.Round(item.ParLevel * (decimal)(0.45 + rng.NextDouble() * 0.75), item.Unit == "kg" ? 1 : 0);
                    var system = counted + (rng.Next(0, 4) == 0 ? rng.Next(-2, 3) : 0);
                    count.Lines.Add(new InventoryCountLine
                    {
                        InventoryItemId = item.Id,
                        SystemQuantity = Math.Max(0, system),
                        CountedQuantity = counted,
                        Variance = counted - Math.Max(0, system),
                    });
                }
                db.InventoryCounts.Add(count);
            }

            // ---------- Supplier deliveries: Monday and Thursday trucks ----------
            if (!isToday && date.DayOfWeek is DayOfWeek.Monday or DayOfWeek.Thursday)
            {
                var order = new SupplyOrder
                {
                    Status = OrderStatus.Received,
                    CreatedByUserId = manager.Id,
                    CreatedAtUtc = At(-48 + 15),
                    SubmittedAtUtc = At(-48 + 16),
                    ReceivedAtUtc = At(7), // morning truck
                    ReceivedByUserId = supervisors[dayIndex % 2].Id,
                    Notes = $"{date.DayOfWeek} truck",
                };
                foreach (var item in items.Where(_ => rng.Next(0, 3) != 0))
                {
                    var qty = item.CaseSize * rng.Next(1, 4);
                    order.Lines.Add(new SupplyOrderLine
                    {
                        InventoryItemId = item.Id,
                        SuggestedQuantity = qty,
                        Quantity = qty,
                        ReceivedQuantity = rng.Next(0, 15) == 0 ? qty - item.CaseSize : qty, // occasional short shipment
                        UnitCost = item.UnitCost,
                    });
                }
                db.SupplyOrders.Add(order);
            }
        }

        // One order already submitted and on its way (so "on order" logic has data to work with).
        var pending = new SupplyOrder
        {
            Status = OrderStatus.Submitted,
            CreatedByUserId = manager.Id,
            CreatedAtUtc = utcNow.AddHours(-20),
            SubmittedAtUtc = utcNow.AddHours(-19),
            Notes = "Top-up order: packaging",
        };
        foreach (var item in items.Where(i => i.Category == ItemCategory.Packaging).Take(3))
            pending.Lines.Add(new SupplyOrderLine { InventoryItemId = item.Id, SuggestedQuantity = item.CaseSize, Quantity = item.CaseSize, UnitCost = item.UnitCost });
        db.SupplyOrders.Add(pending);

        await db.SaveChangesAsync(ct);
    }

    private static DateTime Min(DateTime a, DateTime b) => a < b ? a : b;

    private static InventoryItem Item(string name, ItemCategory cat, string unit, decimal par, decimal cost, decimal caseSize) =>
        new() { Name = name, Category = cat, Unit = unit, ParLevel = par, UnitCost = cost, CaseSize = caseSize };

    private static decimal Noise(Random rng, double spread) => (decimal)(1 + (rng.NextDouble() * 2 - 1) * spread);

    /// <summary>Waste follows real patterns: fries and patties are held too long, lettuce wilts, buns get dropped.</summary>
    private static (InventoryItem Item, WasteReason Reason, decimal Qty) PickWaste(Random rng, List<InventoryItem> items)
    {
        InventoryItem Find(string n) => items.First(i => i.Name == n);
        return rng.Next(0, 10) switch
        {
            0 or 1 => (Find("Frozen French Fries"), WasteReason.Expired, rng.Next(2, 6)),
            2 or 3 => (Find("Beef Patties 4oz"), WasteReason.Overcooked, rng.Next(8, 25)),
            4 => (Find("Chicken Breast Fillets"), WasteReason.Expired, rng.Next(5, 15)),
            5 => (Find("Iceberg Lettuce"), WasteReason.Expired, rng.Next(2, 6)),
            6 => (Find("Sesame Seed Buns"), WasteReason.Dropped, rng.Next(1, 4)),
            7 => (Find("Tomatoes"), WasteReason.Expired, Math.Round((decimal)(1 + rng.NextDouble() * 2.5), 1)),
            8 => (Find("Chicken Nuggets"), WasteReason.Overcooked, Math.Round((decimal)(0.8 + rng.NextDouble() * 2), 1)),
            _ => (Find("Beef Patties 4oz"), WasteReason.CustomerReturn, rng.Next(1, 4)),
        };
    }
}

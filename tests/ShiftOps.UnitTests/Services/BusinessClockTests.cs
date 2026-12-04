using Microsoft.Extensions.Options;
using ShiftOps.Api.Common;
using ShiftOps.UnitTests.Helpers;

namespace ShiftOps.UnitTests.Services;

public class BusinessClockTests
{
    [Fact]
    public void Business_date_uses_store_local_time_not_utc()
    {
        // 03:30 UTC on Dec 5 is still 22:30 on Dec 4 in Mississauga: the closing shift belongs to Dec 4.
        var time = new FixedTimeProvider(new DateTimeOffset(2026, 12, 5, 3, 30, 0, TimeSpan.Zero));
        var clock = new BusinessClock(time, Options.Create(new StoreOptions { TimeZone = "America/Toronto" }));

        clock.Today.Should().Be(new DateOnly(2026, 12, 4));
    }
}

using Microsoft.Extensions.Options;

namespace ShiftOps.Api.Common;

/// <summary>
/// Answers "what is today's business date at the store?".
/// Built on .NET's TimeProvider so tests can freeze time instead of depending on the real clock.
/// </summary>
public class BusinessClock
{
    private readonly TimeProvider _time;
    private readonly TimeZoneInfo _zone;

    public BusinessClock(TimeProvider time, IOptions<StoreOptions> store)
    {
        _time = time;
        _zone = ResolveZone(store.Value.TimeZone);
    }

    public DateTime UtcNow => _time.GetUtcNow().UtcDateTime;

    public DateOnly Today => DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(UtcNow, _zone));

    private static TimeZoneInfo ResolveZone(string id)
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(id);
        }
        catch (TimeZoneNotFoundException)
        {
            // Older Windows builds without ICU only know Windows zone names.
            return TimeZoneInfo.TryConvertIanaIdToWindowsId(id, out var windowsId)
                ? TimeZoneInfo.FindSystemTimeZoneById(windowsId)
                : TimeZoneInfo.Utc;
        }
    }
}

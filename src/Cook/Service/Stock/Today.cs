using Base.Service;

namespace Cook.Stock;

/// <summary>The day it is for the person who asks (their time zone), and how early a date counts as running out.</summary>
internal static class Today
{
    /// <summary>A lot "runs out" from this many days before its best before date on.</summary>
    public const int SoonDays = 2;

    public static DateOnly Of(Caller caller, Zones zones, TimeProvider clock) => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(clock.GetUtcNow(), zones.For(caller)).DateTime);
}

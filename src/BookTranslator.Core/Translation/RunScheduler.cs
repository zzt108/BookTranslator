namespace BookTranslator.Core.Translation;

public static class RunScheduler
{
    /// <summary>The next local time the clock shows <paramref name="at"/>; the current minute counts as now.</summary>
    public static DateTimeOffset NextStart(TimeOnly at, DateTimeOffset now, TimeZoneInfo? zone = null)
    {
        var today = now.Date + at.ToTimeSpan();
        var thisMinute = now.Date + new TimeSpan(now.Hour, now.Minute, 0);
        var local = DateTime.SpecifyKind(today >= thisMinute ? today : today.AddDays(1), DateTimeKind.Unspecified);
        // The offset of that day, not of today: the night of a daylight saving change keeps the wall clock time.
        return new DateTimeOffset(local, (zone ?? TimeZoneInfo.Local).GetUtcOffset(local));
    }
}

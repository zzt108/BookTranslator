namespace BookTranslator.Core.Status;

/// <summary>The short duration text shared by the Run tab and the tray tooltip.</summary>
public static class DurationText
{
    public static string Format(TimeSpan duration) => duration switch
    {
        { TotalMinutes: < 1 } => "less than 1 min",
        { TotalHours: < 1 } => $"{duration.Minutes} min",
        _ => $"{(int)duration.TotalHours} h {duration.Minutes} min",
    };
}

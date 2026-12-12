namespace BookTranslator.Core.Translation;

/// <summary>
/// The remaining time and the finish time of a run, from the model time each done unit took (a word, or a line).
/// One instance per run.
/// </summary>
public sealed class ProgressMeter(TimeProvider time)
{
    private TimeSpan _modelTime;
    private int _units;

    /// <summary>Adds the time of one model call; units may be 0 (a request that asked nothing still took its time).</summary>
    public void Add(int units, TimeSpan elapsed)
    {
        _units += units;
        _modelTime += elapsed;
    }

    /// <summary>Null remaining and finish until a unit is done.</summary>
    public (TimeSpan? Remaining, DateTimeOffset? Finish) Estimate(int unitsLeft)
    {
        TimeSpan? remaining = _units > 0 ? _modelTime / _units * unitsLeft : null;
        return (remaining, remaining is { } left ? time.GetUtcNow() + left : null);
    }
}

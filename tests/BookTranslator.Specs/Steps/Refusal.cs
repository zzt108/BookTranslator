namespace BookTranslator.Specs.Steps;

/// <summary>
/// The last refusal of a scenario, shared by every step class that asks for it: one instance per scenario.
/// </summary>
public sealed class Refusal
{
    public Exception? Last { get; private set; }

    /// <summary>
    /// Records an exception assignable to one of <paramref name="kinds"/>; any other exception propagates.
    /// </summary>
    public void Attempt(Action request, params Type[] kinds)
    {
        Last = null;
        try { request(); }
        catch (Exception ex) when (IsOneOf(ex, kinds)) { Last = ex; }
    }

    public async Task AttemptAsync(Func<Task> request, params Type[] kinds)
    {
        Last = null;
        try { await request(); }
        catch (Exception ex) when (IsOneOf(ex, kinds)) { Last = ex; }
    }

    private static bool IsOneOf(Exception ex, Type[] kinds) => kinds.Any(kind => kind.IsInstanceOfType(ex));
}

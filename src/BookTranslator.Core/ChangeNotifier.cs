using Microsoft.Extensions.Logging;

namespace BookTranslator.Core;

/// <summary>
/// "Something changed" for the pages. A subscription is disposed with its component; the count is logged at
/// debug level, so a leak (every closed tab keeping a component alive) shows up.
/// </summary>
public sealed class ChangeNotifier(string name, ILogger logger)
{
    private readonly Lock _lock = new();
    private readonly List<Action> _subscribers = [];

    public IDisposable Subscribe(Action onChange)
    {
        lock (_lock)
        {
            _subscribers.Add(onChange);
            logger.LogDebug("{Name}: {Count} subscribers", name, _subscribers.Count);
        }
        return new Subscription(this, onChange);
    }

    public void Notify()
    {
        Action[] subscribers;
        lock (_lock) subscribers = _subscribers.ToArray();
        foreach (var subscriber in subscribers)
        {
            try { subscriber(); }
            catch (Exception ex) { logger.LogError(ex, "{Name}: a subscriber failed.", name); }
        }
    }

    private void Remove(Action onChange)
    {
        lock (_lock)
        {
            _subscribers.Remove(onChange);
            logger.LogDebug("{Name}: {Count} subscribers", name, _subscribers.Count);
        }
    }

    private sealed class Subscription(ChangeNotifier owner, Action onChange) : IDisposable
    {
        public void Dispose() => owner.Remove(onChange);
    }
}

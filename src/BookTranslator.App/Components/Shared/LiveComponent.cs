using BookTranslator.Core;
using BookTranslator.App.Services;
using Microsoft.AspNetCore.Components;

namespace BookTranslator.App.Components.Shared;

/// <summary>
/// A component that re-renders when a service changes. It unsubscribes when disposed; otherwise every closed
/// tab would stay alive. Also holds the error of the last action.
/// </summary>
public abstract class LiveComponent : ComponentBase, IDisposable
{
    private readonly List<IDisposable> _subscriptions = [];

    protected string? Error { get; set; }

    protected void Watch(ChangeNotifier notifier) =>
        _subscriptions.Add(notifier.Subscribe(() => _ = InvokeAsync(OnChangedAsync)));

    protected virtual Task OnChangedAsync()
    {
        StateHasChanged();
        return Task.CompletedTask;
    }

    /// <summary>Runs an action of a button; a failure is shown instead of ending the circuit.</summary>
    protected async Task Try(Func<Task> action)
    {
        Error = null;
        try { await action(); }
        catch (Exception ex) { Error = ex.Message; }
    }

    protected Task Try(Action action) => Try(() =>
    {
        action();
        return Task.CompletedTask;
    });

    public virtual void Dispose()
    {
        foreach (var subscription in _subscriptions) subscription.Dispose();
        _subscriptions.Clear();
        GC.SuppressFinalize(this);
    }
}

namespace BookTranslator.Core.Translation;

/// <summary>Tries an action a few times with a pause in between; a cancellation by the caller is never retried.</summary>
public sealed class RetryPolicy(TimeProvider time)
{
    public const int Attempts = 3;
    public static readonly TimeSpan Delay = TimeSpan.FromSeconds(10);

    public async Task<T> ExecuteAsync<T>(Func<CancellationToken, Task<T>> action, Action<int, Exception>? onRetry,
                                         CancellationToken ct)
    {
        for (int attempt = 1; ; attempt++)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                return await action(ct).ConfigureAwait(false);
            }
            catch (Exception ex) when (attempt < Attempts && !ct.IsCancellationRequested)
            {
                onRetry?.Invoke(attempt, ex);
                await Task.Delay(Delay, time, ct).ConfigureAwait(false);
            }
        }
    }
}

namespace BookTranslator.Core;

/// <summary>An <see cref="IProgress{T}"/> that reports in order, on the caller's thread (unlike <see cref="Progress{T}"/>).</summary>
public sealed class SyncProgress<T>(Action<T> report) : IProgress<T>
{
    public void Report(T value) => report(value);
}

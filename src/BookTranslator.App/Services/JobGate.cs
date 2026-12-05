namespace BookTranslator.App.Services;

/// <summary>
/// Is a job using the engine? The job's own calls pass: it must be able to start and restart the server,
/// while everybody else is refused.
/// </summary>
public sealed class JobGate
{
    private readonly AsyncLocal<bool> _insideJob = new();
    private volatile bool _busy;

    public bool BlocksCaller => _busy && !_insideJob.Value;

    /// <summary>Call from the job's own async flow.</summary>
    public IDisposable Enter()
    {
        _busy = true;
        _insideJob.Value = true;
        return new Leave(this);
    }

    private sealed class Leave(JobGate gate) : IDisposable
    {
        public void Dispose()
        {
            gate._busy = false;
            gate._insideJob.Value = false;
        }
    }
}

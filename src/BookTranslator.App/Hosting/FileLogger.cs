using System.Globalization;

namespace BookTranslator.App.Hosting;

/// <summary>Both logs write one file a day; old days are deleted at start.</summary>
public static class LogCleanup
{
    private const int KeptDays = 14;

    public static void Prune(string folder, DateTime today)
    {
        if (!Directory.Exists(folder)) return;
        foreach (var path in Directory.EnumerateFiles(folder, "*.log"))
        {
            var name = Path.GetFileNameWithoutExtension(path);
            int dash = name.LastIndexOf('-');
            if (dash < 0 || name[..dash] is not ("app" or "llama-server")) continue;
            if (!DateTime.TryParseExact(name[(dash + 1)..], "yyyyMMdd", CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out var day) || day >= today.Date.AddDays(-KeptDays)) continue;
            try { File.Delete(path); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { } // next start tries again
        }
    }
}

/// <summary>The app log, one file a day: a tray app has no console to write to.</summary>
public sealed class FileLoggerProvider(string folder) : ILoggerProvider
{
    private readonly Lock _lock = new();

    public static string FileName(DateTime day) =>
        $"app-{day.ToString("yyyyMMdd", CultureInfo.InvariantCulture)}.log";

    public ILogger CreateLogger(string categoryName) => new FileLogger(this, categoryName);

    public void Dispose() { }

    private void Write(string line)
    {
        lock (_lock)
        {
            try
            {
                Directory.CreateDirectory(folder);
                File.AppendAllText(Path.Combine(folder, FileName(DateTime.Now)), line + Environment.NewLine);
            }
            catch (IOException) { } // logging must never take the app down
        }
    }

    private sealed class FileLogger(FileLoggerProvider owner, string category) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel != LogLevel.None;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
                                Func<TState, Exception?, string> formatter)
        {
            var time = DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
            var error = exception is null ? "" : Environment.NewLine + exception;
            owner.Write($"{time} {logLevel} {category}: {formatter(state, exception)}{error}");
        }
    }
}

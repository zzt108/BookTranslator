using System.Globalization;

namespace BookTranslator.App.Hosting;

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

using System.Globalization;

namespace BookTranslator.Core.Translation;

/// <summary>
/// A string table answer refused or salvaged for its numbering. <paramref name="Asked"/> is the numbered lines that were sent,
/// <paramref name="Answer"/> the model's answer as it came.
/// </summary>
public sealed record RejectedAnswer(ChunkId Chunk, int Attempt, int Attempts, string Reason, string Asked, string Answer);

/// <summary>A rejected answer on disk, one file each. Diagnostics only: nothing here ever fails a run.</summary>
public static class RejectedAnswerFile
{
    private const int KeptDays = 14;

    public static string Name(string slug, bool trial, RejectedAnswer answer, DateTimeOffset time) =>
        string.Create(CultureInfo.InvariantCulture,
            $"{slug}{(trial ? "-trial" : "")}-{answer.Chunk}-{time:yyyyMMdd-HHmmssfff}-a{answer.Attempt}.txt");

    public static string Content(string slug, bool trial, RejectedAnswer answer, DateTimeOffset time) =>
        string.Create(CultureInfo.InvariantCulture,
            $"project: {slug}\ntrial: {(trial ? "yes" : "no")}\nchunk: {answer.Chunk}\n"
            + $"attempt: {answer.Attempt} of {answer.Attempts}\nreason: {answer.Reason}\ntime: {time:yyyy-MM-dd HH:mm:ss}\n"
            + $"----- asked -----\n{answer.Asked}\n----- answer -----\n{answer.Answer}");

    /// <summary>The name of the file written, or null when it could not be written.</summary>
    public static string? Write(string folder, string slug, bool trial, RejectedAnswer answer, DateTimeOffset time)
    {
        var name = Name(slug, trial, answer, time);
        try
        {
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, name), Content(slug, trial, answer, time));
            return name;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }
    }

    /// <summary>Deletes the files last written more than 14 days before <paramref name="today"/>.</summary>
    public static void Prune(string folder, DateTime today)
    {
        if (!Directory.Exists(folder)) return;
        foreach (var path in Directory.EnumerateFiles(folder, "*.txt"))
        {
            try
            {
                if (File.GetLastWriteTime(path) < today.Date.AddDays(-KeptDays)) File.Delete(path);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { } // next start tries again
        }
    }
}

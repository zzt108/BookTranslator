using Microsoft.Extensions.Logging;

namespace BookTranslator.Core.Translation;

/// <summary>The warnings an output write can leave behind, worded once.</summary>
public static class OutputLog
{
    public static void Write(ILogger logger, string slug, OutputFiles? output)
    {
        if (output is { NotDeleted.Count: > 0 })
            logger.LogWarning("{Project}: old output files could not be deleted and stay for the next rebuild: {Files}",
                slug, string.Join(", ", output.NotDeleted));
        if (output?.PathNote is { } pathNote)
            logger.LogWarning("{Project}: {Note}", slug, pathNote);
    }
}

using System.Text;

namespace BookTranslator.Core;

/// <summary>
/// Writes through a temp file, so a hard kill never leaves half a file behind. UTF-8 without BOM.
/// The swap waits out a short lock on the target (another program reading it, an antivirus scan). Files written by
/// <see cref="WriteAllText"/> are read by <see cref="OpenRead"/> / <see cref="ReadAllText"/>, which never keep the
/// writer from replacing the file.
/// </summary>
public static class AtomicFile
{
    public const string TempExtension = ".tmp";

    private const int MaxAttempts = 5;
    private const int FirstDelayMilliseconds = 50;

    public static void WriteAllText(string path, string content)
    {
        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
        var temp = path + TempExtension;
        File.WriteAllText(temp, content, new UTF8Encoding(false));
        var delay = FirstDelayMilliseconds;
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                File.Move(temp, path, overwrite: true);
                return;
            }
            catch (Exception exception) when (attempt < MaxAttempts && IsLock(exception) && File.Exists(temp))
            {
                Thread.Sleep(delay);
                delay *= 2;
            }
            catch
            {
                DeleteQuietly(temp);
                throw;
            }
        }
    }

    public static FileStream OpenRead(string path) =>
        new(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);

    public static string ReadAllText(string path)
    {
        using var stream = OpenRead(path);
        using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        return reader.ReadToEnd();
    }

    private static bool IsLock(Exception exception) => exception is UnauthorizedAccessException
        || exception is IOException and not (DirectoryNotFoundException or DriveNotFoundException or PathTooLongException);

    private static void DeleteQuietly(string path)
    {
        try { File.Delete(path); }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) { }
    }
}

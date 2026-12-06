using System.Text;

namespace BookTranslator.Core;

/// <summary>Writes through a temp file, so a hard kill never leaves half a file behind. UTF-8 without BOM.</summary>
public static class AtomicFile
{
    public const string TempExtension = ".tmp";

    public static void WriteAllText(string path, string content)
    {
        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
        var temp = path + TempExtension;
        File.WriteAllText(temp, content, new UTF8Encoding(false));
        File.Move(temp, path, overwrite: true);
    }
}

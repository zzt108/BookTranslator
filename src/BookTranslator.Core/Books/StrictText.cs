using System.Text;

namespace BookTranslator.Core.Books;

/// <summary>
/// Reads a text source as strict UTF-8, or as UTF-16 when its byte order mark says so. No code page is guessed, and a text holding a NUL is refused.
/// Line breaks become <c>\n</c>.
/// </summary>
public static class StrictText
{
    private const string Refusal = "The file is not UTF-8 text; save it as UTF-8 and drop it again.";

    public static string Read(string path) =>
        Decode(File.ReadAllBytes(path)).Replace("\r\n", "\n").Replace('\r', '\n');

    private static string Decode(byte[] bytes)
    {
        ReadOnlySpan<byte> data = bytes;
        // UTF-32 LE starts like UTF-16 LE, so it has to be refused first.
        if (data.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xFE, 0x00, 0x00])
            || data.StartsWith((ReadOnlySpan<byte>)[0x00, 0x00, 0xFE, 0xFF]))
            throw new InvalidDataException(Refusal);

        Encoding encoding;
        if (data.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xFE]))
        {
            encoding = new UnicodeEncoding(bigEndian: false, byteOrderMark: false, throwOnInvalidBytes: true);
            data = data[2..];
        }
        else if (data.StartsWith((ReadOnlySpan<byte>)[0xFE, 0xFF]))
        {
            encoding = new UnicodeEncoding(bigEndian: true, byteOrderMark: false, throwOnInvalidBytes: true);
            data = data[2..];
        }
        else
        {
            encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);
            if (data.StartsWith((ReadOnlySpan<byte>)[0xEF, 0xBB, 0xBF])) data = data[3..];
        }

        try
        {
            // UTF-16 without a byte order mark is valid UTF-8 with a NUL after every letter.
            var text = encoding.GetString(data);
            return text.Contains('\0') ? throw new InvalidDataException(Refusal) : text;
        }
        catch (DecoderFallbackException ex) { throw new InvalidDataException(Refusal, ex); }
    }
}

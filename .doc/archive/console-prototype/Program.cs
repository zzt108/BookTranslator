using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
using BookTranslator;

Console.OutputEncoding = Encoding.UTF8;

Options? opt;
try { opt = Options.Parse(args); }
catch (Exception ex) { Console.Error.WriteLine(ex.Message); opt = null; }
if (opt is null) { Options.PrintUsage(); return 1; }

if (!File.Exists(opt.Input)) { Console.Error.WriteLine($"Nincs ilyen fájl: {opt.Input}"); return 1; }

// ---------------------------------------------------------------- 1. read the book
Console.WriteLine($"Beolvasás: {opt.Input}");
var book = BookReader.Read(opt.Input, opt.PdfPagesPerChapter);
var plan = book.Chapters.Select(ch => Chunker.Split(ch.Paragraphs, opt.Words)).ToList();
int totalChunks = plan.Sum(c => c.Count);
int totalWords = book.Chapters.Sum(ch => ch.Paragraphs.Sum(Chunker.CountWords));

string bookName = Path.GetFileNameWithoutExtension(opt.Input);
string outDir = opt.OutDir ?? Path.Combine(Path.GetDirectoryName(Path.GetFullPath(opt.Input))!, bookName + "_forditas");
string chunkDir = Path.Combine(outDir, "darabok");
Directory.CreateDirectory(chunkDir);

Console.WriteLine($"Cím: {book.Title}");
Console.WriteLine($"{book.Chapters.Count} fejezet, {totalWords:N0} szó, {totalChunks} darab (~{opt.Words} szó/darab)");

// Always dump the extracted source text: check it before burning a night of GPU time (especially for PDF).
string sourceMd = Path.Combine(outDir, "forras.md");
File.WriteAllText(sourceMd, ToMarkdown(book.Title, book.Chapters), Encoding.UTF8);
Console.WriteLine($"Kinyert eredeti szöveg: {sourceMd}");

if (opt.DryRun)
{
    Console.WriteLine("--dry-run: nem fordítok. Nézd meg a forras.md-t, hogy jól olvasta-e be.");
    return 0;
}

// ---------------------------------------------------------------- 2. translate
string? glossary = opt.Glossary != null ? File.ReadAllText(opt.Glossary) : null;
string systemPrompt = Prompts.System(opt.From, opt.To, glossary);

using var llm = new LlmClient(opt.Endpoint, opt.Model, opt.Temperature);
int missing = plan.Select((chunks, ci) => chunks.Where((_, k) =>
    !File.Exists(Path.Combine(chunkDir, $"{ci + 1:D4}_{k + 1:D4}.txt")))).Sum(x => x.Count());
if (missing == 0) Console.WriteLine("Minden darab le van már fordítva, csak összefűzöm.");
else if (!await llm.IsAliveAsync())
{
    Console.Error.WriteLine($"""
        Nem érem el a modellt itt: {opt.Endpoint}
        Elindítottad a llama-server-t egy másik ablakban? (lásd README, 2. lépés)
        """);
    return 2;
}

var translatedChapters = new List<Chapter>();
string previous = "";
int done = 0, translatedNow = 0;
long tokensNow = 0;
var sw = Stopwatch.StartNew();
bool stoppedByLimit = false;

for (int ci = 0; ci < plan.Count && !stoppedByLimit; ci++)
{
    var outParagraphs = new List<string>();
    for (int k = 0; k < plan[ci].Count; k++)
    {
        string file = Path.Combine(chunkDir, $"{ci + 1:D4}_{k + 1:D4}.txt");
        string translated;

        if (File.Exists(file))
        {
            translated = File.ReadAllText(file);           // resume: already done earlier
        }
        else
        {
            if (opt.Limit is int lim && translatedNow >= lim) { stoppedByLimit = true; break; }

            string source = string.Join("\n\n", plan[ci][k]);
            translated = await TranslateWithRetry(source, previous);

            string tmp = file + ".tmp";                     // atomic write: Ctrl+C never leaves half a file
            File.WriteAllText(tmp, translated, Encoding.UTF8);
            File.Move(tmp, file, overwrite: true);
            translatedNow++;
        }

        outParagraphs.AddRange(SplitParagraphs(translated));
        previous = string.Join("\n\n", SplitParagraphs(translated).TakeLast(2));
        done++;
        PrintProgress();
    }
    if (outParagraphs.Count > 0) translatedChapters.Add(new Chapter(outParagraphs));
}
Console.WriteLine();

// ---------------------------------------------------------------- 3. write the result
string langCode = opt.To.Equals("Hungarian", StringComparison.OrdinalIgnoreCase) ? "hu" : "und";
string resultMd = Path.Combine(outDir, bookName + ".hu.md");
string resultEpub = Path.Combine(outDir, bookName + ".hu.epub");
File.WriteAllText(resultMd, ToMarkdown(book.Title, translatedChapters), Encoding.UTF8);
EpubWriter.Write(resultEpub, book.Title, langCode, translatedChapters);

Console.WriteLine(stoppedByLimit
    ? $"Próbafordítás kész ({done}/{totalChunks} darab)."
    : "Kész az egész könyv.");
Console.WriteLine($"  {resultEpub}");
Console.WriteLine($"  {resultMd}");
return 0;

// ---------------------------------------------------------------- helpers

async Task<string> TranslateWithRetry(string source, string prev)
{
    for (int attempt = 1; ; attempt++)
    {
        try
        {
            var (text, tokens) = await llm.ChatAsync(systemPrompt, Prompts.User(source, prev));
            if (string.IsNullOrWhiteSpace(text)) throw new InvalidOperationException("Üres válasz jött a modelltől.");
            tokensNow += tokens;
            return text;
        }
        catch (Exception ex) when (attempt < 3)
        {
            Console.WriteLine($"\n  Hiba ({attempt}. próba): {ex.Message} – újrapróbálom 10 mp múlva...");
            await Task.Delay(TimeSpan.FromSeconds(10));
        }
    }
}

void PrintProgress()
{
    double secs = sw.Elapsed.TotalSeconds;
    string speed = translatedNow > 0 && secs > 0 ? $"{tokensNow / secs:F1} token/s" : "–";
    string eta = "–";
    if (translatedNow > 0)
    {
        var remaining = TimeSpan.FromSeconds(secs / translatedNow * (totalChunks - done));
        eta = $"{(int)remaining.TotalHours}ó {remaining.Minutes}p";
    }
    Console.Write($"\r  {done}/{totalChunks} darab  |  {speed}  |  hátravan kb. {eta}        ");
}

static List<string> SplitParagraphs(string text) =>
    Regex.Split(text.Replace("\r", ""), @"\n\s*\n")
         .Select(p => p.Trim())
         .Where(p => p.Length > 0)
         .ToList();

static string ToMarkdown(string title, IEnumerable<Chapter> chapters)
{
    var sb = new StringBuilder($"# {title}\n\n");
    int i = 0;
    foreach (var ch in chapters)
    {
        sb.Append($"\n---\n\n<!-- {++i}. rész -->\n\n");
        foreach (var p in ch.Paragraphs) sb.Append(p).Append("\n\n");
    }
    return sb.ToString();
}

namespace BookTranslator;

public sealed class Options
{
    public string Input { get; private set; } = "";
    public string Endpoint { get; private set; } = "http://localhost:8080";
    public string Model { get; private set; } = "local";
    public string From { get; private set; } = "English";
    public string To { get; private set; } = "Hungarian";
    public int Words { get; private set; } = 800;
    public string? Glossary { get; private set; }
    public string? OutDir { get; private set; }
    public int? Limit { get; private set; }
    public bool DryRun { get; private set; }
    public int PdfPagesPerChapter { get; private set; } = 15;
    public double Temperature { get; private set; } = 0.3;

    public static Options? Parse(string[] args)
    {
        if (args.Length == 0) return null;
        var o = new Options();
        for (int i = 0; i < args.Length; i++)
        {
            string a = args[i];
            string Next() => i + 1 < args.Length ? args[++i] : throw new ArgumentException($"Hiányzik az érték: {a}");
            switch (a.ToLowerInvariant())
            {
                case "--endpoint": o.Endpoint = Next(); break;
                case "--model": o.Model = Next(); break;
                case "--from": o.From = Next(); break;
                case "--to": o.To = Next(); break;
                case "--words": o.Words = int.Parse(Next()); break;
                case "--glossary": o.Glossary = Next(); break;
                case "--out": o.OutDir = Next(); break;
                case "--limit": o.Limit = int.Parse(Next()); break;
                case "--pdf-pages": o.PdfPagesPerChapter = int.Parse(Next()); break;
                case "--temperature": o.Temperature = double.Parse(Next(), System.Globalization.CultureInfo.InvariantCulture); break;
                case "--dry-run": o.DryRun = true; break;
                case "-h": case "--help": return null;
                default:
                    if (a.StartsWith("--")) throw new ArgumentException($"Ismeretlen kapcsoló: {a}");
                    o.Input = a; break;
            }
        }
        return string.IsNullOrEmpty(o.Input) ? null : o;
    }

    public static void PrintUsage() => Console.WriteLine("""
        Használat:
          BookTranslator <konyv.epub|konyv.pdf> [kapcsolók]

        Kapcsolók:
          --dry-run            Csak beolvas és számol, NEM fordít. Kiírja a kinyert szöveget (forras.md).
          --limit N            Csak az első N darabot fordítja le (próbához).
          --glossary FILE      Szójegyzék (nevek, kifejezések), soronként:  Eredeti = Magyar
          --out MAPPA          Kimeneti mappa (alap: <konyvnev>_forditas a könyv mellett)
          --words N            Egy darab mérete szavakban (alap: 800)
          --from NYELV         Forrásnyelv angolul (alap: English)
          --to NYELV           Célnyelv angolul (alap: Hungarian)
          --endpoint URL       llama-server címe (alap: http://localhost:8080)
          --model NÉV          Modellnév a kérésben (llama-server-nél mindegy)
          --temperature X      Kreativitás 0..1 (alap: 0.3)
          --pdf-pages N        PDF-nél ennyi oldal = egy "fejezet" (alap: 15)

        Megszakítás (Ctrl+C) után ugyanazzal a paranccsal újraindítva onnan folytatja, ahol abbahagyta.
        """);
}

namespace BookTranslator.App.Services;

public static class Plural
{
    /// <summary><c>1 line</c>, <c>0 lines</c>, <c>2 lines</c>.</summary>
    public static string Of(int count, string noun) => count == 1 ? $"1 {noun}" : $"{count} {noun}s";
}

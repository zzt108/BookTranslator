namespace BookTranslator.Core.Translation;

/// <summary>An answer that came back from a working server but cannot be used.</summary>
public abstract class BadAnswerException(string message) : Exception(message);

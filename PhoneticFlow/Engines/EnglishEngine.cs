namespace PhoneticFlow.Engines;

/// <summary>
/// Dictionary-based engine for English, backed by the embedded Lytspel dictionary
/// (~107,000 entries). This is a thin wrapper that allows <see cref="PhoneticDictionary"/>
/// to be used as an <see cref="IPhoneticEngine"/>.
/// </summary>
public sealed class EnglishEngine : IPhoneticEngine
{
    private readonly PhoneticDictionary _dictionary;

    /// <inheritdoc/>
    public Language Language => Language.English;

    /// <summary>
    /// Creates an engine backed by the specified dictionary, or by
    /// <see cref="PhoneticDictionary.Shared"/> when <paramref name="dictionary"/> is null.
    /// </summary>
    public EnglishEngine(PhoneticDictionary? dictionary = null) => _dictionary = dictionary ?? PhoneticDictionary.Shared;

    /// <inheritdoc/>
    public string? ConvertWord(string word, bool atSentenceStart = false) => _dictionary.Lookup(word, atSentenceStart);
}
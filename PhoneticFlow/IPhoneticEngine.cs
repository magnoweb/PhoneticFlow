namespace PhoneticFlow;

/// <summary>
/// Converts a single word from its written form to a phonetic representation.
///
/// Implementations are either dictionary-based (<see cref="Language.English"/>) or
/// rule-based (all other languages). Rule-based engines always produce output; they return
/// <c>null</c> only for null/empty input, never for "unknown" words, because there is no
/// fixed vocabulary — every word is processed through grapheme-to-phoneme rules.
/// </summary>
public interface IPhoneticEngine
{
    /// <summary>The language this engine handles.</summary>
    Language Language { get; }

    /// <summary>
    /// Converts a word to its phonetic form.
    /// </summary>
    /// <param name="word">The word to convert (any case).</param>
    /// <param name="atSentenceStart">
    /// Passed by <see cref="PhoneticConverter"/> to allow engines to apply
    /// sentence-initial rules (used by the English engine for pronoun "I" capitalisation).
    /// Rule-based engines may ignore this parameter.
    /// </param>
    /// <returns>
    /// The phonetic form of the word, or <c>null</c> if the input is null or empty.
    /// Dictionary-based engines may also return <c>null</c> for unknown words.
    /// </returns>
    string? ConvertWord(string word, bool atSentenceStart = false);
}
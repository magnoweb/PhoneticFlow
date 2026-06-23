using PhoneticFlow.Engines;

namespace PhoneticFlow;

/// <summary>
/// Creates <see cref="IPhoneticEngine"/> instances for supported languages.
/// </summary>
public static class PhoneticEngineFactory
{
    /// <summary>
    /// Returns an engine for the requested language.
    /// </summary>
    /// <param name="language">Target language.</param>
    /// <param name="dictionary">
    /// Optional dictionary for <see cref="Language.English"/>. Ignored for other languages.
    /// When null, <see cref="PhoneticDictionary.Shared"/> is used.
    /// </param>
    public static IPhoneticEngine Create(Language language, PhoneticDictionary? dictionary = null) =>
        language switch
        {
            Language.English    => new EnglishEngine(dictionary),
            Language.Spanish    => new SpanishEngine(),
            Language.Portuguese => new PortugueseEngine(),
            Language.French     => new FrenchEngine(),
            _ => throw new ArgumentOutOfRangeException(nameof(language), language,
                $"Language '{language}' is not supported. " +
                $"Supported values: {string.Join(", ", Enum.GetNames<Language>())}")
        };
}
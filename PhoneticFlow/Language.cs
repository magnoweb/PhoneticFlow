namespace PhoneticFlow;

/// <summary>Languages supported by PhoneticFlow.</summary>
public enum Language
{
    /// <summary>
    /// English — dictionary-based (Lytspel, ~107,000 entries).
    /// </summary>
    English,

    /// <summary>
    /// Spanish (Latin-American standard) — rule-based grapheme-to-phoneme conversion.
    /// Handles seseo (z/c → s), yeísmo (ll → y), silent h, v/b merger, and more.
    /// </summary>
    Spanish,

    /// <summary>
    /// Portuguese (Brazilian standard) — rule-based grapheme-to-phoneme conversion.
    /// Handles ch/nh/lh digraphs, ç, nasal vowels (ã/ão), BP palatalisation (ti/di),
    /// intervocalic s → z, and more.
    /// </summary>
    Portuguese,

    /// <summary>
    /// French — rule-based grapheme-to-phoneme conversion.
    /// Handles nasal vowels, silent final consonants, eau/ou/oi, ch, gn, and more.
    /// </summary>
    French,
}
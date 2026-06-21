namespace PhoneticFlow;

/// <summary>Classifies a token produced by <see cref="PhoneticConverter"/>'s tokenizer.</summary>
public enum TokenType
{
    /// <summary>A word (a run of letters, possibly containing internal apostrophes).</summary>
    Word,

    /// <summary>Whitespace, digits, or other non-word, non-URL punctuation.</summary>
    Punctuation,

    /// <summary>A URL or email address, which is left unconverted.</summary>
    Url,
}
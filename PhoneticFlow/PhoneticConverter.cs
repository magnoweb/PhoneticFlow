using System.Text;
using System.Text.RegularExpressions;

namespace PhoneticFlow;

/// <summary>
/// Converts plain text from traditional English spelling to Lytspel. Ported from
/// Lytspel's <c>conv.py</c> (the NLP/POS-tagging path, which required spaCy, is not
/// included — see <see cref="PhoneticDictionary"/> for how part-of-speech-ambiguous
/// words are resolved instead).
///
/// Instances are stateful (they track whether the next token starts a new sentence) and
/// are therefore not thread-safe. Create one <see cref="PhoneticConverter"/> per thread,
/// or per logical conversion job.
/// </summary>
public sealed class PhoneticConverter
{
    // Matches a word or non-word token.
    private static readonly Regex TokenRegex = new(
        "(" + PhoneticText.LowercaseLetterPattern + "(?:['’]?" + PhoneticText.LowercaseLetterPattern + ")*)",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    // Matches an arbitrary word at the start of a token (allowing non-ASCII and contractions).
    private static readonly Regex WordStartRegex = new(
        "^['’]?" + PhoneticText.LowercaseLetterPattern,
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    // Matches punctuation allowed in a URL or email address.
    private static readonly Regex UrlPunctuationRegex = new(
        @"^[-1-9$_.+!*'(),;/?:@=&<>[\]#%^{|}~]+$",
        RegexOptions.Compiled);

    // Heuristic used to detect the end of a sentence.
    private static readonly Regex EndsSentenceHeuristicRegex = new(
        "([.?!](\\s*[\"'“‘”’])?|:\\s*[\"'“‘]|>(\\s*[\"'“‘])?)\\s*$",
        RegexOptions.Compiled);

    private readonly PhoneticDictionary _dictionary;
    private readonly Dictionary<string, int>? _unknownWordCounts;
    private bool _atSentStart = true;

    /// <summary>Creates a new converter.</summary>
    /// <param name="dictionary">
    /// The dictionary to use. If omitted, the lazily-initialized <see cref="PhoneticDictionary.Shared"/>
    /// instance is used (recommended, to avoid reloading the dictionary repeatedly).
    /// </param>
    /// <param name="trackUnknownWords">
    /// Whether to keep a running count of words that had no dictionary entry. See <see cref="UnknownWordCounts"/>.
    /// </param>
    public PhoneticConverter(PhoneticDictionary? dictionary = null, bool trackUnknownWords = false)
    {
        _dictionary = dictionary ?? PhoneticDictionary.Shared;
        _unknownWordCounts = trackUnknownWords ? new Dictionary<string, int>(StringComparer.Ordinal) : null;
    }

    /// <summary>
    /// Running counts of words that had no dictionary entry, if <c>trackUnknownWords</c>
    /// was set to <c>true</c> in the constructor; otherwise <c>null</c>.
    /// </summary>
    public IReadOnlyDictionary<string, int>? UnknownWordCounts => _unknownWordCounts;

    /// <summary>Converts a block of text. Equivalent to <see cref="ConvertParagraph"/> with default options.</summary>
    public string Convert(string text) => ConvertParagraph(text);

    /// <summary>
    /// Resets sentence-boundary tracking, as if the next call to <see cref="ConvertParagraph"/>
    /// were the very first. Useful when reusing a converter instance across unrelated documents.
    /// </summary>
    public void Reset() => _atSentStart = true;

    /// <summary>
    /// Converts a paragraph of plain text.
    /// </summary>
    /// <param name="text">The text to convert.</param>
    /// <param name="testIfForeign">
    /// If true and a majority of the words in the paragraph are unknown, the paragraph is
    /// assumed to be written in a foreign language and is returned unchanged.
    /// </param>
    /// <param name="startsSentence">
    /// Whether this text fragment is likely to start a new sentence. If true, internal
    /// sentence-boundary tracking is reset accordingly before conversion.
    /// </param>
    public string ConvertParagraph(string text, bool testIfForeign = true, bool startsSentence = true)
    {
        if (string.IsNullOrEmpty(text))
        {
            if (startsSentence)
            {
                _atSentStart = true;
            }

            return text ?? string.Empty;
        }

        if (startsSentence)
        {
            _atSentStart = true;
        }

        List<(TokenType Type, string Text)> typedTokens = TypedTokenize(text);
        var outTokens = new List<string>(typedTokens.Count);
        TokenType? lastType = null;
        string lastTok = string.Empty;
        int knownWords = 0;
        int unknownWords = 0;
        Dictionary<string, int>? localUnknown = _unknownWordCounts is not null
            ? new Dictionary<string, int>(StringComparer.Ordinal)
            : null;

        foreach ((TokenType tokType, string token) in typedTokens)
        {
            if (tokType == TokenType.Word)
            {
                string? conv = _dictionary.Lookup(token, _atSentStart);

                if (conv is not null)
                {
                    knownWords++;
                    outTokens.Add(conv);
                }
                else
                {
                    unknownWords++;
                    outTokens.Add(token);

                    if (localUnknown is not null)
                    {
                        (string actualWord, _) = PhoneticDictionary.StripGenericContraction(token);
                        if (actualWord.Length > 1)
                        {
                            localUnknown[actualWord] = localUnknown.GetValueOrDefault(actualWord) + 1;
                        }
                    }
                }

                _atSentStart = false;
            }
            else
            {
                if (token == "-" && lastType == TokenType.Word)
                {
                    // Check if this forms a hyphenated prefix with the preceding token, e.g. "re-".
                    string? conv = _dictionary.Lookup(lastTok + token, _atSentStart);

                    if (conv is not null)
                    {
                        outTokens[^1] = conv;

                        if (localUnknown is not null && localUnknown.ContainsKey(lastTok))
                        {
                            localUnknown[lastTok]--;
                        }
                    }
                    else
                    {
                        outTokens.Add(token);
                    }
                }
                else
                {
                    outTokens.Add(token);
                    UpdateAtSentStart(token);
                }
            }

            lastType = tokType;
            lastTok = token;
        }

        if (!testIfForeign || unknownWords <= knownWords)
        {
            if (localUnknown is not null)
            {
                foreach ((string word, int count) in localUnknown)
                {
                    _unknownWordCounts![word] = _unknownWordCounts.GetValueOrDefault(word) + count;
                }
            }

            return string.Concat(outTokens);
        }

        // Looks foreign: return the original text unchanged. Note that sentence-boundary
        // tracking is intentionally left as mutated by the loop above, matching Lytspel.
        return text;
    }

    /// <summary>
    /// Checks whether a text fragment looks like it's written in a foreign language
    /// (true iff a majority of its words are unknown to the dictionary).
    /// </summary>
    public bool TextLooksForeign(string text)
    {
        List<string> tokens = TokenizeText(text);
        int known = 0;
        int unknown = 0;

        foreach (string token in tokens)
        {
            if (WordStartRegex.IsMatch(token))
            {
                string? conv = _dictionary.Lookup(token, _atSentStart);

                if (conv is not null)
                {
                    known++;
                }
                else
                {
                    unknown++;
                }
            }
        }

        return unknown > known;
    }

    /// <summary>
    /// Tokenizes a string, returning an array of words and punctuation. Words must start
    /// and end with a letter and may contain internal apostrophes.
    /// </summary>
    public static List<string> TokenizeText(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return new List<string>();
        }

        var result = new List<string>(TokenRegex.Split(text));

        if (result.Count > 0 && result[0].Length == 0)
        {
            result.RemoveAt(0);
        }

        if (result.Count > 0 && result[^1].Length == 0)
        {
            result.RemoveAt(result.Count - 1);
        }

        return result;
    }

    /// <summary>
    /// Tokenizes a string, returning a list of typed tokens. URL recognition is somewhat
    /// rough and a <see cref="TokenType.Url"/> token may not always identify the exact
    /// start and end points of a URL correctly, but it should be sufficient to distinguish
    /// words within URLs (which should NOT be converted) from other words. The Url token
    /// type is also used for email addresses.
    /// </summary>
    public static List<(TokenType Type, string Text)> TypedTokenize(string text)
    {
        List<string> rawTokens = TokenizeText(text);
        int rawTokenCount = rawTokens.Count;
        var result = new List<(TokenType, string)>();
        int i = 0;

        while (i < rawTokenCount)
        {
            string token = rawTokens[i];

            if (IsAlpha(token) && i + 4 < rawTokenCount)
            {
                string nextFirst = rawTokens[i + 1];
                string nextSecond = rawTokens[i + 2];
                string nextThird = rawTokens[i + 3];
                string nextFourth = rawTokens[i + 4];

                if (IsAlpha(nextSecond) && IsAlpha(nextFourth) &&
                    UrlPunctuationRegex.IsMatch(nextFirst) && UrlPunctuationRegex.IsMatch(nextThird))
                {
                    int extraTokenCount = 4;
                    bool looksGood = true;
                    int periodCount = (nextFirst.Contains('.') ? 1 : 0) + (nextThird.Contains('.') ? 1 : 0);
                    bool slashOrAtSeen = nextFirst.Contains('/') || nextFirst.Contains('@') ||
                                         nextThird.Contains('/') || nextThird.Contains('@');

                    while (looksGood)
                    {
                        if (i + extraTokenCount + 2 < rawTokenCount)
                        {
                            string nextXth = rawTokens[i + extraTokenCount + 1];
                            string nextYth = rawTokens[i + extraTokenCount + 2];

                            if (IsAlpha(nextYth) && UrlPunctuationRegex.IsMatch(nextXth))
                            {
                                extraTokenCount += 2;
                                periodCount += nextXth.Contains('.') ? 1 : 0;

                                if (!slashOrAtSeen)
                                {
                                    slashOrAtSeen = nextXth.Contains('/') || nextXth.Contains('@');
                                }
                            }
                            else
                            {
                                looksGood = false;
                            }
                        }
                        else
                        {
                            looksGood = false;
                        }
                    }

                    // A valid URL (or email) must contain at least two '.' (between
                    // alphabetic elements), or '.' as well as '/' or '@'.
                    if (periodCount >= 2 || (periodCount > 0 && slashOrAtSeen))
                    {
                        int nextI = i + extraTokenCount + 1;
                        string urlText = string.Concat(rawTokens.GetRange(i, nextI - i));
                        result.Add((TokenType.Url, urlText));
                        i = nextI;
                        continue;
                    }
                }
            }

            result.Add(WordStartRegex.IsMatch(token)
                ? (TokenType.Word, token)
                : (TokenType.Punctuation, token));
            i++;
        }

        return result;
    }

    /// <summary>
    /// Uses simple heuristics to determine whether a token seems to end a sentence:
    /// it ends in a dot, question, or exclamation mark (optionally followed by a quote
    /// mark); or a colon followed by an opening quote mark; or '&gt;' (a quoted-text
    /// marker), optionally followed by an opening quote mark. Whitespace is ignored.
    /// </summary>
    public static bool EndsSentence(string? token) =>
        !string.IsNullOrEmpty(token) && EndsSentenceHeuristicRegex.IsMatch(token);

    private static bool IsAlpha(string s)
    {
        if (s.Length == 0)
        {
            return false;
        }

        foreach (char c in s)
        {
            if (!char.IsLetter(c))
            {
                return false;
            }
        }

        return true;
    }

    private void UpdateAtSentStart(string token)
    {
        bool localValue = _atSentStart;

        if (localValue && ContainsDigit(token))
        {
            // Token contains digits, hence it is considered the first token of a new sentence.
            localValue = false;
        }

        _atSentStart = localValue || EndsSentence(token);
    }

    private static bool ContainsDigit(string token)
    {
        foreach (char c in token)
        {
            if (char.IsDigit(c))
            {
                return true;
            }
        }

        return false;
    }
}
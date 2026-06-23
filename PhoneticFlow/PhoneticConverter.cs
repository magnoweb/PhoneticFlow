using System.Text;
using System.Text.RegularExpressions;
using PhoneticFlow.Engines;

namespace PhoneticFlow;

/// <summary>
/// Converts plain text to its phonetic representation using the configured engine.
///
/// For <see cref="Language.English"/>, the engine is dictionary-based (Lytspel).
/// For other languages, the engine applies rule-based grapheme-to-phoneme conversion.
///
/// Use <see cref="PhoneticEngineFactory.Create"/> to build an engine for a specific
/// language, then pass it to the constructor:
/// <code>
/// var converter = new PhoneticConverter(PhoneticEngineFactory.Create(Language.Spanish));
/// string result = converter.Convert("Hola mundo.");
/// </code>
///
/// Instances are stateful (they track whether the next token starts a new sentence) and
/// are therefore not thread-safe. Create one <see cref="PhoneticConverter"/> per thread,
/// or per logical conversion job.
/// </summary>
public sealed class PhoneticConverter
{
    private static readonly Regex TokenRegex = new(
        "(" + PhoneticText.LowercaseLetterPattern + "(?:['\u2019]?" + PhoneticText.LowercaseLetterPattern + ")*)",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex WordStartRegex = new(
        "^['\u2019]?" + PhoneticText.LowercaseLetterPattern,
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex UrlPunctuationRegex = new(
        @"^[-1-9$_.+!*'(),;/?:@=&<>\[\]#%^{|}~]+$",
        RegexOptions.Compiled);

    private static readonly Regex EndsSentenceHeuristicRegex = new(
        @"([.?!](\s*[""\u2019\u2018'])?|:\s*[""\u2018']|>(\s*[""\u2018'])?)\s*$",
        RegexOptions.Compiled);

    private readonly IPhoneticEngine _engine;
    private readonly Dictionary<string, int>? _unknownWordCounts;
    private bool _atSentStart = true;

    /// <summary>Creates a converter backed by the specified engine.</summary>
    public PhoneticConverter(IPhoneticEngine engine, bool trackUnknownWords = false)
    {
        _engine = engine;
        _unknownWordCounts = trackUnknownWords
            ? new Dictionary<string, int>(StringComparer.Ordinal)
            : null;
    }

    /// <summary>
    /// Creates an English converter (backward-compatible constructor).
    /// Equivalent to <c>new PhoneticConverter(PhoneticEngineFactory.Create(Language.English))</c>.
    /// </summary>
    public PhoneticConverter(PhoneticDictionary? dictionary = null, bool trackUnknownWords = false)
        : this(new EnglishEngine(dictionary), trackUnknownWords)
    {
    }

    /// <summary>The language this converter is configured for.</summary>
    public Language Language => _engine.Language;

    /// <summary>
    /// Running counts of words with no engine output, when <c>trackUnknownWords</c>
    /// was set to <c>true</c>; otherwise <c>null</c>.
    /// </summary>
    public IReadOnlyDictionary<string, int>? UnknownWordCounts => _unknownWordCounts;

    /// <summary>Converts a block of text. Equivalent to <see cref="ConvertParagraph"/> with default options.</summary>
    public string Convert(string text) => ConvertParagraph(text);

    /// <summary>Resets sentence-boundary tracking.</summary>
    public void Reset() => _atSentStart = true;

    /// <summary>Converts a paragraph of plain text to its phonetic form.</summary>
    public string ConvertParagraph(string text, bool testIfForeign = true, bool startsSentence = true)
    {
        if (string.IsNullOrEmpty(text))
        {
            if (startsSentence) _atSentStart = true;
            return text ?? string.Empty;
        }

        if (startsSentence) _atSentStart = true;

        bool isRuleBased = _engine is not EnglishEngine;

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
                string? conv = _engine.ConvertWord(token, _atSentStart);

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
                            localUnknown[actualWord] = localUnknown.GetValueOrDefault(actualWord) + 1;
                    }
                }

                _atSentStart = false;
            }
            else
            {
                if (token == "-" && lastType == TokenType.Word && !isRuleBased)
                {
                    string? conv = _engine.ConvertWord(lastTok + token, _atSentStart);

                    if (conv is not null)
                    {
                        outTokens[^1] = conv;

                        if (localUnknown is not null && localUnknown.ContainsKey(lastTok))
                            localUnknown[lastTok]--;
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

        if (isRuleBased || !testIfForeign || unknownWords <= knownWords)
        {
            if (localUnknown is not null)
            {
                foreach ((string word, int count) in localUnknown)
                    _unknownWordCounts![word] = _unknownWordCounts.GetValueOrDefault(word) + count;
            }

            return string.Concat(outTokens);
        }

        return text;
    }

    /// <summary>
    /// Returns <c>true</c> if a majority of words in <paramref name="text"/> are
    /// unknown to the current engine. Always returns <c>false</c> for rule-based engines.
    /// </summary>
    public bool TextLooksForeign(string text)
    {
        if (_engine is not EnglishEngine) return false;

        int known = 0, unknown = 0;

        foreach (string token in TokenizeText(text))
        {
            if (!WordStartRegex.IsMatch(token)) continue;
            if (_engine.ConvertWord(token, _atSentStart) is not null) known++;
            else unknown++;
        }

        return unknown > known;
    }

    /// <summary>Splits text into word and non-word tokens.</summary>
    public static List<string> TokenizeText(string? text)
    {
        if (string.IsNullOrEmpty(text)) return [];

        var result = new List<string>(TokenRegex.Split(text));

        if (result.Count > 0 && result[0].Length == 0) result.RemoveAt(0);
        if (result.Count > 0 && result[^1].Length == 0) result.RemoveAt(result.Count - 1);

        return result;
    }

    /// <summary>Splits text into typed tokens (Word, Punctuation, Url).</summary>
    public static List<(TokenType Type, string Text)> TypedTokenize(string text)
    {
        List<string> rawTokens = TokenizeText(text);
        int count = rawTokens.Count;
        var result = new List<(TokenType, string)>();
        int i = 0;

        while (i < count)
        {
            string token = rawTokens[i];

            if (IsAlpha(token) && i + 4 < count)
            {
                string p1 = rawTokens[i + 1], p2 = rawTokens[i + 2],
                       p3 = rawTokens[i + 3], p4 = rawTokens[i + 4];

                if (IsAlpha(p2) && IsAlpha(p4) &&
                    UrlPunctuationRegex.IsMatch(p1) && UrlPunctuationRegex.IsMatch(p3))
                {
                    int extra = 4;
                    bool ok = true;
                    int dots = (p1.Contains('.') ? 1 : 0) + (p3.Contains('.') ? 1 : 0);
                    bool slashAt = p1.Contains('/') || p1.Contains('@') ||
                                   p3.Contains('/') || p3.Contains('@');

                    while (ok)
                    {
                        if (i + extra + 2 < count)
                        {
                            string nx = rawTokens[i + extra + 1], ny = rawTokens[i + extra + 2];

                            if (IsAlpha(ny) && UrlPunctuationRegex.IsMatch(nx))
                            {
                                extra += 2;
                                dots += nx.Contains('.') ? 1 : 0;
                                if (!slashAt) slashAt = nx.Contains('/') || nx.Contains('@');
                            }
                            else ok = false;
                        }
                        else ok = false;
                    }

                    if (dots >= 2 || (dots > 0 && slashAt))
                    {
                        int nextI = i + extra + 1;
                        result.Add((TokenType.Url, string.Concat(rawTokens.GetRange(i, nextI - i))));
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

    /// <summary>Returns <c>true</c> if <paramref name="token"/> appears to end a sentence.</summary>
    public static bool EndsSentence(string? token) =>
        !string.IsNullOrEmpty(token) && EndsSentenceHeuristicRegex.IsMatch(token);

    private static bool IsAlpha(string s)
    {
        if (s.Length == 0) return false;
        foreach (char c in s) if (!char.IsLetter(c)) return false;
        return true;
    }

    private void UpdateAtSentStart(string token)
    {
        bool v = _atSentStart;
        if (v && ContainsDigit(token)) v = false;
        _atSentStart = v || EndsSentence(token);
    }

    private static bool ContainsDigit(string token)
    {
        foreach (char c in token) if (char.IsDigit(c)) return true;
        return false;
    }
}
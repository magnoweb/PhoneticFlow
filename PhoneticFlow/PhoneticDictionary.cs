using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;

namespace PhoneticFlow;

/// <summary>
/// Resolves which spelling to use when a word has more than one Lytspel respelling
/// depending on its grammatical role (e.g. "abstract" as a noun/adjective vs. a verb).
/// </summary>
/// <param name="lowerWord">The lower-case, ASCII-normalized word being looked up.</param>
/// <param name="posVariants">The available part-of-speech-tagged spellings for this word.</param>
/// <returns>The chosen spelling. Must be one of the values in <paramref name="posVariants"/>.</returns>
public delegate string PosResolver(string lowerWord, IReadOnlyDictionary<string, string> posVariants);

/// <summary>
/// A dictionary mapping traditional English spelling ("tradspell") to Lytspel, the
/// simplified phonetic spelling system. Ported from Lytspel's <c>dict.py</c>.
///
/// Instances are thread-safe after construction (the dictionary is read-only once loaded).
/// </summary>
public sealed class PhoneticDictionary
{
    private static readonly Regex CapitalizedRegex = new("[A-Z].*[a-z]", RegexOptions.Compiled);
    private static readonly Regex InnerCapRegex = new(".[A-Z]", RegexOptions.Compiled);
    private static readonly Regex AllCapsRegex = new("^[-'A-Z]+$", RegexOptions.Compiled);
    private static readonly Regex UpperCaseRegex = new("^[A-Z]", RegexOptions.Compiled);
    private static readonly Regex SingleLetterContractionRegex = new("^'.$", RegexOptions.Compiled);
    private static readonly Regex IAndContractionsRegex = new("^(I$|I['’])", RegexOptions.Compiled);
    private static readonly Regex GenericContractionRegex =
        new(".['’](s|d|ll|re|ve)$", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    /// <summary>All-caps abbreviations that should be kept unchanged.</summary>
    private static readonly HashSet<string> CapAbbrevs = new(StringComparer.Ordinal)
    {
        "BIOS", "DE", "ETA", "GA", "HI", "LA", "MA", "ME", "MI", "OH", "PA", "US", "WA",
    };

    /// <summary>
    /// Fallback chain used when resolving a part-of-speech-ambiguous word and the
    /// preferred tag isn't available for that word (mirrors Lytspel's POS_FALLBACKS).
    /// </summary>
    private static readonly Dictionary<string, string> PosFallbacks = new(StringComparer.Ordinal)
    {
        ["aj"] = "n",
        ["av"] = "aj",
        ["n"] = "aj",
        ["prp"] = "aj",
        ["v"] = "n",
    };

    private static readonly Dictionary<char, string> AsciiReplacements = BuildAsciiReplacements();

    private static readonly Lazy<PhoneticDictionary> LazyShared = new(() => new PhoneticDictionary());

    // Each value is either a string (a single spelling) or a Dictionary<string,string>
    // (multiple spellings keyed by part-of-speech tag).
    private readonly Dictionary<string, object> _dict = new(StringComparer.Ordinal);

    // Maps original-case tradspell -> original-case Lytspel for words whose respelling
    // is MiXedCase and must be restored verbatim rather than via simple capitalization rules.
    private readonly Dictionary<string, string> _mixedDict = new(StringComparer.Ordinal);

    private readonly PosResolver _posResolver;

    /// <summary>
    /// A shared, lazily-initialized instance loaded from the embedded dictionary.
    /// Reusing this instance avoids reloading the ~100,000-entry dictionary repeatedly.
    /// </summary>
    public static PhoneticDictionary Shared => LazyShared.Value;

    /// <summary>Loads the dictionary embedded in this assembly.</summary>
    /// <param name="posResolver">
    /// Optional strategy for resolving part-of-speech-ambiguous words. If omitted, a
    /// deterministic default is used: the noun ("n") spelling is preferred, falling back
    /// through adjective/adverb/preposition/verb forms as needed. This is a known
    /// simplification compared to the original Lytspel, which uses real NLP-based
    /// part-of-speech tagging (spaCy) to choose correctly, e.g. for the pronoun "I"
    /// (respelled "Y") vs. other readings of "i". Supply your own resolver if you have
    /// access to POS-tagged input or a tagger.
    /// </param>
    public PhoneticDictionary(PosResolver? posResolver = null)
        : this(OpenEmbeddedDictionaryStream(), posResolver)
    {
    }

    /// <summary>Loads a dictionary from a custom CSV stream (UTF-8 encoded).</summary>
    public PhoneticDictionary(Stream csvStream, PosResolver? posResolver = null)
    {
        using var reader = new StreamReader(csvStream, Encoding.UTF8);
        _posResolver = posResolver ?? DefaultPosResolver;
        Load(reader);
    }

    /// <summary>Loads a dictionary from a custom CSV text reader.</summary>
    public PhoneticDictionary(TextReader reader, PosResolver? posResolver = null)
    {
        _posResolver = posResolver ?? DefaultPosResolver;
        Load(reader);
    }

    /// <summary>
    /// Looks up a word and returns its converted (Lytspel) form, or <c>null</c> if the
    /// word is unknown.
    ///
    /// Case is restored (lower, Capitalized, or ALL_CAPS). MixedCase is also restored,
    /// provided that both the input word and the dictionary entry use this case form
    /// (e.g. "JavaScript" -&gt; "JaavaScript").
    /// </summary>
    /// <param name="word">The word to look up (any case).</param>
    /// <param name="atSentStart">
    /// Whether this token is the first of a new sentence. Used to handle the case of the
    /// converted pronoun "I" and its contractions.
    /// </param>
    public string? Lookup(string word, bool atSentStart = false)
    {
        word = Asciify(word);
        (word, string contraction) = StripGenericContraction(word);

        string result;

        if (CapAbbrevs.Contains(word))
        {
            result = word;
        }
        else
        {
            string lower = word.ToLowerInvariant();

            if (lower is "'ll" or "'re" or "'ve")
            {
                // Contraction tokens produced by some tokenizers: discard the last letter.
                result = lower[..^1];
            }
            else if (SingleLetterContractionRegex.IsMatch(lower))
            {
                // Single-letter contraction token: return as is.
                result = lower;
            }
            else
            {
                string? simple = null;
                Dictionary<string, string>? posTagged = null;

                if (_dict.TryGetValue(lower, out object? entry))
                {
                    if (entry is string s)
                    {
                        simple = s;
                    }
                    else if (entry is Dictionary<string, string> map)
                    {
                        posTagged = map;
                    }
                }

                if (simple is null && posTagged is null)
                {
                    simple = FallbackLookup(lower);
                    if (simple is null)
                    {
                        return null; // Unknown word.
                    }
                }

                result = posTagged is not null ? _posResolver(lower, posTagged) : simple!;
            }

            result = RestoreCapitalization(result, word);

            if (!atSentStart && IAndContractionsRegex.IsMatch(word) && result != "I")
            {
                // Correct the case of the pronoun "I" and its contractions when not at
                // the start of a sentence.
                result = result.ToLowerInvariant();
            }
        }

        if (!string.IsNullOrEmpty(contraction))
        {
            if (contraction.Length == 3)
            {
                // Strip the final letter of two-letter contractions such as "'ll" or "'ve".
                contraction = contraction[..^1];
            }

            result += contraction;
        }

        return result.Replace('\'', '’'); // Replace normal by typographic apostrophe.
    }

    /// <summary>
    /// Tests whether a word is MiXed case: it contains at least one upper-case letter
    /// that's not the first letter, and at least one lower-case letter. The word must
    /// already be ASCII-fied for this to work correctly.
    /// </summary>
    public static bool IsMixedCase(string word) =>
        CapitalizedRegex.IsMatch(word) && InnerCapRegex.IsMatch(word);

    /// <summary>
    /// Converts a word to its ASCII equivalent: typographic apostrophes are replaced by
    /// normal ones, and diacritical letters are replaced by their closest ASCII equivalents.
    /// </summary>
    public static string Asciify(string word)
    {
        string result = word.Replace('’', '\'');

        if (!PhoneticText.NonAsciiLettersRegex.IsMatch(result))
        {
            return result;
        }

        var sb = new StringBuilder(result.Length);

        foreach (char letter in result)
        {
            if (letter < 128)
            {
                sb.Append(letter);
                continue;
            }

            char lowerLetter = char.ToLowerInvariant(letter);

            if (AsciiReplacements.TryGetValue(lowerLetter, out string? replacement))
            {
                sb.Append(letter != lowerLetter ? replacement.ToUpperInvariant() : replacement);
            }
            else
            {
                sb.Append(letter);
            }
        }

        return sb.ToString();
    }

    /// <summary>
    /// Strips the genitive ("'s") or a generic contraction (such as "'ve") from a word.
    /// Returns the stem and the stripped contraction (empty if there was none). Both
    /// simple and typographic apostrophes are recognized.
    /// </summary>
    public static (string Word, string Contraction) StripGenericContraction(string word)
    {
        Match match = GenericContractionRegex.Match(word);

        if (match.Success)
        {
            int idx = match.Index + 1;
            return (word[..idx], word[idx..]);
        }

        return (word, string.Empty);
    }

    /// <summary>
    /// Default <see cref="PosResolver"/>: prefers the noun ("n") spelling, then walks the
    /// same fallback chain Lytspel uses when a preferred tag isn't available, finally
    /// falling back to the alphabetically last entry.
    /// </summary>
    public static string DefaultPosResolver(string lowerWord, IReadOnlyDictionary<string, string> posVariants) =>
        ResolveWithFallbackChain(posVariants, "n");

    private static string ResolveWithFallbackChain(IReadOnlyDictionary<string, string> entries, string startPos)
    {
        var triedVariants = new List<string> { startPos };
        string pos = startPos;
        string? result;

        while (!entries.TryGetValue(pos, out result))
        {
            if (!PosFallbacks.TryGetValue(pos, out string? fallback) || triedVariants.Contains(fallback))
            {
                string lastKey = entries.Keys.OrderBy(k => k, StringComparer.Ordinal).Last();
                return entries[lastKey];
            }

            pos = fallback;
            triedVariants.Add(pos);
        }

        return result;
    }

    private string? FallbackLookup(string lcWord)
    {
        if (lcWord.StartsWith('\''))
        {
            if (_dict.TryGetValue(lcWord[1..], out object? entry) && entry is string s)
            {
                return "'" + s;
            }
        }
        else if (lcWord.EndsWith("in", StringComparison.Ordinal))
        {
            if (_dict.TryGetValue(lcWord + "g", out object? entry) && entry is string s &&
                s.EndsWith('g'))
            {
                return s[..^1];
            }
        }

        return null;
    }

    private string RestoreCapitalization(string converted, string word)
    {
        if (AllCapsRegex.IsMatch(word))
        {
            return converted.ToUpperInvariant();
        }

        if (_mixedDict.TryGetValue(word, out string? mixed))
        {
            return mixed;
        }

        if (UpperCaseRegex.IsMatch(word))
        {
            return char.ToUpperInvariant(converted[0]) + converted[1..];
        }

        return converted;
    }

    private void Load(TextReader reader)
    {
        var redirects = new Dictionary<string, string>(StringComparer.Ordinal);
        bool headerSkipped = false;

        foreach (string[] row in CsvParser.ReadRecords(reader))
        {
            if (!headerSkipped)
            {
                headerSkipped = true;
                continue; // Skip the "Traditional,POS,Redirect,Lytspel" header line.
            }

            if (row.Length == 1 && row[0].Length == 0)
            {
                continue; // Trailing blank record.
            }

            string? tradspell = GetElem(row, 0);
            string? pos = GetElem(row, 1);
            string? redirect = GetElem(row, 2);
            string? lytspel = GetElem(row, 3);

            if (!string.IsNullOrEmpty(tradspell) && !string.IsNullOrEmpty(lytspel))
            {
                string tsLower = tradspell.ToLowerInvariant();
                string lsLower = lytspel.ToLowerInvariant();

                if (!string.IsNullOrEmpty(pos))
                {
                    if (!_dict.TryGetValue(tsLower, out object? existing) ||
                        existing is not Dictionary<string, string> posDict)
                    {
                        posDict = new Dictionary<string, string>(StringComparer.Ordinal);
                        _dict[tsLower] = posDict;
                    }

                    posDict[pos] = lsLower;
                }
                else
                {
                    _dict[tsLower] = lsLower;
                }

                if (IsMixedCase(lytspel))
                {
                    _mixedDict[tradspell] = lytspel;
                }
            }
            else if (!string.IsNullOrEmpty(tradspell) && !string.IsNullOrEmpty(redirect))
            {
                redirects[tradspell.ToLowerInvariant()] = redirect.ToLowerInvariant();
            }

            // Otherwise: malformed row (e.g. blank line) - silently skipped.
        }

        // Resolve redirects (e.g. "abetter" -> "abettor").
        foreach ((string key, string target) in redirects)
        {
            if (_dict.TryGetValue(target, out object? value))
            {
                _dict[key] = value;
            }
        }
    }

    private static string? GetElem(string[] row, int idx) => idx < row.Length ? row[idx] : null;

    private static Stream OpenEmbeddedDictionaryStream()
    {
        Assembly assembly = typeof(PhoneticDictionary).Assembly;
        const string resourceName = "PhoneticFlow.Data.phoneticflow-dict.csv";
        Stream? stream = assembly.GetManifestResourceStream(resourceName);

        return stream ?? throw new InvalidOperationException(
            $"Embedded dictionary resource '{resourceName}' was not found in assembly " +
            $"'{assembly.FullName}'. The package may be corrupted.");
    }

    private static Dictionary<char, string> BuildAsciiReplacements()
    {
        var map = new Dictionary<char, string>();

        void Add(string chars, string replacement)
        {
            foreach (char c in chars)
            {
                map[c] = replacement;
            }
        }

        Add("áàăâǎåäãąāả", "a");
        Add("æ", "ae");
        Add("éèĕêěëẽęēẻ", "e");
        Add("íìĭîǐïĩįī", "i");
        Add("óòŏôǒöõøǫōỏ", "o");
        Add("œ", "oe");
        Add("úùŭûǔůüũųūủ", "u");
        Add("ýỳŷẙÿỹȳỷ", "y");
        Add("ćĉčċç", "c");
        Add("ďđ", "d");
        Add("ǵğĝǧġḡ", "g");
        Add("ĥȟḧħ", "h");
        Add("ĵǰ", "j");
        Add("ḱǩ", "k");
        Add("ĺľłḹ", "l");
        Add("ḿ", "m");
        Add("ńǹňñ", "n");
        Add("ṕ", "p");
        Add("ŕř", "r");
        Add("śŝšş", "s");
        Add("ß", "ss");
        Add("ťẗ", "t");
        Add("ṽ", "v");
        Add("ẃẁẘẅ", "w");
        Add("ẍ", "x");
        Add("źẑž", "z");

        return map;
    }
}
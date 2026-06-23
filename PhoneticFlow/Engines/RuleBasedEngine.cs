using System.Text;
using System.Text.RegularExpressions;

namespace PhoneticFlow.Engines;

/// <summary>
/// Base class for rule-based grapheme-to-phoneme (G2P) engines.
///
/// Rules are applied using a left-to-right transducer: at each position in the word,
/// rules are tried in order and the first matching rule is applied. This means:
/// <list type="bullet">
///   <item>Longer (more specific) patterns must come <em>before</em> shorter ones.</item>
///   <item>Digraph rules (e.g. "ch", "nh") must come before single-letter rules.</item>
///   <item>Context-sensitive rules (lookaheads) work correctly across the full word.</item>
/// </list>
///
/// Capitalization (first-letter capital, ALL-CAPS) is restored after conversion.
///
/// <para><b>Known limitations:</b> these engines implement simplified G2P rules suitable
/// for the most common patterns. Edge cases and loanwords may not be handled correctly.
/// Production use for a specific language should be validated by a linguist and backed
/// by a language-specific dictionary where accuracy is critical.</para>
/// </summary>
public abstract class RuleBasedEngine : IPhoneticEngine
{
    /// <inheritdoc/>
    public abstract Language Language { get; }

    /// <summary>
    /// Rules tried left-to-right at each character position. The first matching rule wins.
    /// Rules are matched case-sensitively against the lower-cased input.
    /// </summary>
    protected abstract (Regex Pattern, string Replacement)[] Rules { get; }

    /// <inheritdoc/>
    public string? ConvertWord(string word, bool atSentenceStart = false)
    {
        if (string.IsNullOrEmpty(word))
        {
            return null;
        }

        bool isAllCaps = IsAllUpperCase(word);
        bool startsWithCap = char.IsUpper(word[0]);

        string lower = word.ToLowerInvariant();
        string result = Transduce(lower);

        if (result.Length == 0)
        {
            return result;
        }

        if (isAllCaps)
        {
            return result.ToUpperInvariant();
        }

        if (startsWithCap)
        {
            return char.ToUpperInvariant(result[0]) + result[1..];
        }

        return result;
    }

    /// <summary>
    /// Applies the rules using a left-to-right transducer strategy: at each position,
    /// the first rule whose pattern matches at that exact position is applied.
    /// Characters that match no rule are copied as-is.
    /// </summary>
    private string Transduce(string lower)
    {
        var sb = new StringBuilder(lower.Length + 4);
        int i = 0;

        while (i < lower.Length)
        {
            bool matched = false;

            foreach ((Regex pattern, string replacement) in Rules)
            {
                Match m = pattern.Match(lower, i);

                if (m.Success && m.Index == i)
                {
                    sb.Append(m.Result(replacement));
                    i += m.Length;
                    matched = true;
                    break;
                }
            }

            if (!matched)
            {
                sb.Append(lower[i]);
                i++;
            }
        }

        return sb.ToString();
    }

    private static bool IsAllUpperCase(string word)
    {
        bool hasLetter = false;

        foreach (char c in word)
        {
            if (!char.IsLetter(c))
            {
                continue;
            }

            if (char.IsLower(c))
            {
                return false;
            }

            hasLetter = true;
        }

        return hasLetter;
    }
}
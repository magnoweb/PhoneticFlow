using System.Text.RegularExpressions;

namespace PhoneticFlow;

/// <summary>
/// Shared text constants and regular expressions used by both <see cref="PhoneticDictionary"/>
/// and <see cref="PhoneticConverter"/>. Ported from Lytspel's <c>dict.py</c> / <c>conv.py</c>.
/// </summary>
internal static class PhoneticText
{
    /// <summary>
    /// Non-ASCII letters which we know how to convert to ASCII (lower-case only).
    /// </summary>
    public const string HandledNonAsciiLetters = "áàăâǎåäãąāảæćĉčċçďđéèĕêěëẽęēẻǵğĝǧġḡĥȟḧħíìĭîǐïĩįīĵǰḱǩĺľłḹḿńǹňñ" +
                                                 "óòŏôǒöõøǫōỏœṕŕřśŝšşßťẗúùŭûǔůüũųūủṽẃẁẘẅẍýỳŷẙÿỹȳỷźẑž";

    /// <summary>Character class fragment matching a lower-case (or, with IgnoreCase, any-case) letter.</summary>
    public const string LowercaseLetterPattern = "[a-z" + HandledNonAsciiLetters + "]";

    /// <summary>Matches a non-ASCII letter which we know how to convert.</summary>
    public static readonly Regex NonAsciiLettersRegex = new("[" + HandledNonAsciiLetters + "]", RegexOptions.IgnoreCase | RegexOptions.Compiled);
}
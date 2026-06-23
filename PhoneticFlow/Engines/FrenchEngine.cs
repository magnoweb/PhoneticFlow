using System.Text.RegularExpressions;

namespace PhoneticFlow.Engines;

/// <summary>
/// Rule-based phonetic converter for French.
///
/// French has the most opaque orthography of the four languages in PhoneticFlow, with
/// many silent letters and complex vowel spellings. The rules implemented here cover the
/// most frequent patterns.
///
/// Key transformations:
/// <list type="bullet">
///   <item><b>eau / au</b> → o</item>
///   <item><b>ou</b> → u</item>
///   <item><b>eu / oeu</b> → ö (front rounded, approximated)</item>
///   <item><b>oi</b> → wa</item>
///   <item><b>ai / ei</b> → è</item>
///   <item><b>Nasal vowels:</b> an/am/en/em → aN; in/im/ain/ein/yn → iN; on/om → oN; un/um → uN</item>
///   <item><b>Silent final consonants:</b> most word-final s, t, d, x, z, p, nt are silent</item>
///   <item><b>Silent final e:</b> mute -e (marks pronunciation of preceding consonant)</item>
///   <item><b>ch</b> → sh (/ʃ/)</item>
///   <item><b>gn</b> → ny (/ɲ/)</item>
///   <item><b>ph</b> → f</item>
///   <item><b>qu</b> → k</item>
///   <item><b>g</b> before e/i/y → zh (/ʒ/ — like the "s" in "measure")</item>
///   <item><b>j</b> → zh (/ʒ/)</item>
///   <item><b>c</b> before e/i/y → s; <b>ç</b> → s; elsewhere → k</item>
///   <item><b>h</b> → silent (aspirate h treated identically to mute h for phonemic output)</item>
///   <item><b>ill / il</b> (after vowel) → y (/j/)</item>
///   <item><b>w</b> → v (in French-origin words; kept for loanwords handled by preceding rules)</item>
/// </list>
///
/// <b>Limitations:</b> liaison (cross-word sound changes), schwa elision, and some
/// irregular words are not handled. This is a simplified approximation.
/// </summary>
public sealed class FrenchEngine : RuleBasedEngine
{
    public override Language Language => Language.French;

    private static readonly (Regex, string)[] _rules =
    [
        // ── Silent word-final clusters (must come first, longest match) ────────────
        // -ent (3rd-person plural verb ending): completely silent
        (Regex(@"ent$"), ""),

        // -ment (adverb suffix): -ment → maN (nasalised)
        (Regex(@"ment$"), "maN"),

        // -tion / -sion → syoN / zyoN
        (Regex(@"tion$"), "syoN"),
        (Regex(@"sion$"), "zyoN"),

        // -nt → silent
        (Regex(@"nt$"), ""),

        // common silent final consonants: s, t, d, x, z, p
        (Regex(@"[stdxzp]$"), ""),

        // mute final e (after consonant): drop — but only when the word has at least one
        // other vowel, so monosyllables like "le", "de", "me", "se", "ne" keep their e.
        (Regex(@"(?<=[aeiouãõöèéêëàâùûôœ].{0,20})(?<=[^aeiouãõöèéêëàâùûôœ])e$"), ""),

        // ── Trigraphs / long vowel combinations ───────────────────────────────────
        // eau → o
        (Regex(@"eau"), "o"),

        // oeu / œu → ö
        (Regex(@"o?eu"), "ö"),

        // ── Nasal vowels (digraph VN) ──────────────────────────────────────────────
        // in / im / ain / ein / yn + non-vowel or end → iN
        (Regex(@"(?:ain|ein|in|im|yn)(?=[^aeiouèéêëàâùûôœöy]|$)"), "iN"),

        // an / am / en / em + non-vowel or end → aN
        (Regex(@"(?:an|am|en|em)(?=[^aeiouèéêëàâùûôœöy]|$)"), "aN"),

        // on / om + non-vowel or end → oN
        (Regex(@"o[nm](?=[^aeiouèéêëàâùûôœöy]|$)"), "oN"),

        // un / um + non-vowel or end → uN
        (Regex(@"u[nm](?=[^aeiouèéêëàâùûôœöy]|$)"), "uN"),

        // ── Remaining vowel digraphs ───────────────────────────────────────────────
        // ou → u
        (Regex(@"ou"), "u"),

        // oi → wa
        (Regex(@"oi"), "wa"),

        // ai / ei → è
        (Regex(@"[ae]i"), "è"),

        // au → o (without e, not already matched as eau)
        (Regex(@"au"), "o"),

        // ── ill / il patterns (palatal /j/ or /ij/) ─────────────────────────────
        // Vowel + ill → vowel + y
        (Regex(@"(?<=[aeiouèéêëàâùûôœö])ill"), "y"),
        // Vowel + il (word-final or before consonant) → vowel + y
        (Regex(@"(?<=[aeiouèéêëàâùûôœö])il(?=[^aeiouèéêëàâùûôœöy]|$)"), "y"),
        // ill after consonant → iy
        (Regex(@"ill"), "iy"),

        // ── Consonant digraphs ─────────────────────────────────────────────────────
        // ch → sh (/ʃ/)
        (Regex(@"ch"), "sh"),

        // gn → ny (/ɲ/)
        (Regex(@"gn"), "ny"),

        // ph → f
        (Regex(@"ph"), "f"),

        // qu → k (u always silent after q in French)
        (Regex(@"qu"), "k"),

        // gu before e/i → g (u silent)
        (Regex(@"gu(?=[eiy])"), "g"),

        // ── Single-letter context-sensitive ───────────────────────────────────────
        // g before e/i/y → zh (/ʒ/)
        (Regex(@"g(?=[eiy])"), "zh"),

        // c before e/i/y/ç-context → s
        (Regex(@"c(?=[eiy])"), "s"),

        // ç → s
        (Regex(@"ç"), "s"),

        // c elsewhere → k
        (Regex(@"c"), "k"),

        // j → zh (/ʒ/)
        (Regex(@"j"), "zh"),

        // h → silent (both mute h and aspirate h produce no phoneme in isolation)
        (Regex(@"h"), ""),

        // w → v (in French words; English loanwords with /w/ are an exception)
        (Regex(@"w"), "v"),

        // ── Accent normalisation ────────────────────────────────────────────────
        (Regex(@"[àâ]"), "a"),
        (Regex(@"[éèê]"), "e"),
        (Regex(@"[îï]"), "i"),
        (Regex(@"[ôœ]"), "o"),
        (Regex(@"[ùû]"), "u"),
    ];

    protected override (Regex Pattern, string Replacement)[] Rules => _rules;

    private static Regex Regex(string pattern) => new(pattern, RegexOptions.Compiled);
}
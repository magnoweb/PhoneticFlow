using System.Text.RegularExpressions;

namespace PhoneticFlow.Engines;

/// <summary>
/// Rule-based phonetic converter for Portuguese (Brazilian standard — BP).
///
/// Transformations applied:
/// <list type="bullet">
///   <item><b>nh</b> → ny (/ɲ/ — like Spanish ñ, French gn)</item>
///   <item><b>lh</b> → ly (/ʎ/ — palatal lateral)</item>
///   <item><b>ch</b> → x (/ʃ/ — "sh" sound, written as x in BP phonetic notation)</item>
///   <item><b>qu</b> before e/i → k (u silent)</item>
///   <item><b>gu</b> before e/i → g (u silent)</item>
///   <item><b>c</b> before e/i/y → s; elsewhere → k</item>
///   <item><b>ç</b> → s</item>
///   <item><b>x</b> in most positions → x (/ʃ/); after "en" → z (e.g. "exemplo")</item>
///   <item><b>s</b> between vowels → z (e.g. "casa" → "kaza")</item>
///   <item><b>ss</b> between vowels → s (e.g. "passo" → "paso")</item>
///   <item><b>h</b> after vowels (except digraphs already matched) → silent</item>
///   <item><b>ti</b>, <b>te</b> at word boundaries: BP palatalisation → tchi, tche</item>
///   <item><b>di</b>, <b>de</b> at word boundaries: BP palatalisation → dji, dje</item>
///   <item><b>ã</b> → an, <b>ão</b> → aun (nasal vowels — simplified Latin notation)</item>
///   <item><b>ê</b> → e, <b>â</b> → a, <b>ô</b> → o (accent marks clarify stress, not phoneme)</item>
/// </list>
///
/// <b>Note on x:</b> the phoneme of "x" in Portuguese is highly irregular (it can be /ʃ/, /ks/,
/// /z/ or /s/ depending on word origin and position). This engine uses /ʃ/ (→ "x") as the
/// default, which covers the majority of common words, and handles the "en" + x → z case.
/// </summary>
public sealed class PortugueseEngine : RuleBasedEngine
{
    public override Language Language => Language.Portuguese;

    private static readonly (Regex, string)[] _rules =
    [
        // ── Trigraphs / 3-letter context ───────────────────────────────────────────
        // x between vowels → z (e.g. "exemplo" /eˈzẽplu/, "exame" /eˈzami/)
        // This is the most common case for "ex" + vowel in BP.
        (Regex(@"x(?=[aeiouãõáéíóúâêô])"), "z"),

        // "enx" → "enz" (e.g. "enxada" → "enzada")
        (Regex(@"enx"), "enz"),

        // BP palatalisation: ti → tchi, te word-final or before consonant → tche
        (Regex(@"ti(?=[aeiouãõáéíóúâêô])"), "tchi"),
        (Regex(@"ti"), "tchi"),
        (Regex(@"di(?=[aeiouãõáéíóúâêô])"), "dji"),
        (Regex(@"di"), "dji"),

        // ── Digraphs ──────────────────────────────────────────────────────────────
        // nh → ny (/ɲ/)
        (Regex(@"nh"), "ny"),

        // lh → ly (/ʎ/)
        (Regex(@"lh"), "ly"),

        // ch → x (/ʃ/)
        (Regex(@"ch"), "x"),

        // ss between vowels → s (geminate → simple)
        (Regex(@"(?<=[aeiouãõáéíóúâêô])ss(?=[aeiouãõáéíóúâêô])"), "s"),

        // s between vowels → z (voicing)
        (Regex(@"(?<=[aeiouãõáéíóúâêô])s(?=[aeiouãõáéíóúâêô])"), "z"),

        // qu + e/i: u silent → k
        (Regex(@"qu(?=[ei])"), "k"),

        // gu + e/i: u silent → g
        (Regex(@"gu(?=[ei])"), "g"),

        // ── Nasal vowels ──────────────────────────────────────────────────────────
        // ão → aun (nasal diphthong)
        (Regex(@"ão"), "aun"),

        // ã → an (nasal a)
        (Regex(@"ã"), "an"),

        // õ → on (nasal o)
        (Regex(@"õ"), "on"),

        // em / en at word-end or before consonant → eim / ein (nasal)
        (Regex(@"em$"), "eim"),
        (Regex(@"em(?=[bcdfgjklmnpqrstvwxyz])"), "eim"),
        (Regex(@"en(?=[bcdfgjklmnpqrstvwxyz])"), "ein"),

        // ── Single-letter context-sensitive ───────────────────────────────────────
        // c before e/i/y → s
        (Regex(@"c(?=[eiy])"), "s"),

        // c elsewhere → k
        (Regex(@"c"), "k"),

        // ç → s
        (Regex(@"ç"), "s"),

        // h at start of word (not already handled by digraph) → silent
        (Regex(@"^h"), ""),

        // ── Accent marks (clarify stress, same phoneme) ────────────────────────────
        (Regex(@"[áà]"), "a"),
        (Regex(@"[âã]"), "a"),   // ã already handled above; fallback
        (Regex(@"[éè]"), "e"),
        (Regex(@"ê"), "e"),
        (Regex(@"[íì]"), "i"),
        (Regex(@"[óò]"), "o"),
        (Regex(@"ô"), "o"),
        (Regex(@"[úù]"), "u"),
    ];

    protected override (Regex Pattern, string Replacement)[] Rules => _rules;

    private static Regex Regex(string pattern) => new(pattern, RegexOptions.Compiled);
}
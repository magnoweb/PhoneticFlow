using System.Text.RegularExpressions;

namespace PhoneticFlow.Engines;

/// <summary>
/// Rule-based phonetic converter for Spanish (Latin-American standard).
///
/// Spanish is highly phonetic compared to English; most letters have a consistent
/// pronunciation. The main transformations applied here:
/// <list type="bullet">
///   <item><b>h</b> → silent (always)</item>
///   <item><b>ll</b> → y (yeísmo — the dominant standard in Latin America and urban Spain)</item>
///   <item><b>ñ</b> → ny</item>
///   <item><b>v</b> → b (identical phoneme in modern Spanish)</item>
///   <item><b>z</b> → s (seseo — Latin-American standard)</item>
///   <item><b>c</b> before e/i → s (seseo)</item>
///   <item><b>c</b> elsewhere → k</item>
///   <item><b>qu</b> before e/i → k (u is silent)</item>
///   <item><b>gu</b> before e/i → g (u is silent); <b>ü</b> keeps u audible</item>
///   <item><b>g</b> before e/i → j (the /x/ fricative)</item>
///   <item><b>x</b> before consonant → s; elsewhere → ks</item>
///   <item><b>rr</b> retained as-is (trilled r, meaningful to Spanish readers)</item>
///   <item><b>ch</b> retained as-is (/tʃ/, same as English "ch" in "church")</item>
/// </list>
///
/// Letters not listed above (a, e, i, o, u, b, d, f, k, l, m, n, p, r, s, t, w, y)
/// are already phonetically transparent in Spanish and are left unchanged.
/// </summary>
public sealed class SpanishEngine : RuleBasedEngine
{
    public override Language Language => Language.Spanish;

    // Rules are tried left-to-right at each character position.
    // Longer / more-specific patterns MUST come before shorter ones.
    private static readonly (Regex, string)[] _rules =
    [
        // ── Trigraphs ─────────────────────────────────────────────────────────────
        // güe / güi: diaeresis keeps the u audible → normalise to gue / gui
        (Regex(@"güe"), "gue"),
        (Regex(@"güi"), "gui"),

        // ── Digraphs ──────────────────────────────────────────────────────────────
        // qu + e/i: u is silent → k
        (Regex(@"qu(?=[ei])"), "k"),

        // gu + e/i: u is silent → g  (must precede the g+e/i rule below)
        (Regex(@"gu(?=[ei])"), "g"),

        // ch: /tʃ/ — keep as-is (same sound as English "ch")
        (Regex(@"ch"), "ch"),

        // ll: yeísmo → y
        (Regex(@"ll"), "y"),

        // rr: trilled r — keep (meaningful distinction for Spanish readers)
        (Regex(@"rr"), "rr"),

        // ── Single-letter context-sensitive ───────────────────────────────────────
        // g + e/i: /x/ fricative → j
        (Regex(@"g(?=[ei])"), "j"),

        // c + e/i: seseo → s
        (Regex(@"c(?=[ei])"), "s"),

        // c elsewhere: /k/
        (Regex(@"c"), "k"),

        // x before consonant: /s/  (e.g. "extra" → "estra")
        (Regex(@"x(?=[bcdfgjklmnpqrstvwyz])"), "s"),

        // x elsewhere: /ks/  (e.g. "examen" → "eksamen")
        (Regex(@"x"), "ks"),

        // ── Single-letter unconditional ────────────────────────────────────────────
        // h: always silent
        (Regex(@"h"), ""),

        // ñ: /ɲ/ → ny
        (Regex(@"ñ"), "ny"),

        // v = b in Spanish
        (Regex(@"v"), "b"),

        // z: seseo → s
        (Regex(@"z"), "s"),
    ];

    protected override (Regex Pattern, string Replacement)[] Rules => _rules;

    private static Regex Regex(string pattern) => new(pattern, RegexOptions.Compiled);
}
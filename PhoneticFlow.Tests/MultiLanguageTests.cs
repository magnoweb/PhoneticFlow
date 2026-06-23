using PhoneticFlow;
using PhoneticFlow.Engines;
using Xunit;

namespace PhoneticFlow.Tests;

public class MultiLanguageTests
{
    // ── Spanish ───────────────────────────────────────────────────────────────────

    [Theory]
    [InlineData("hola",    "ola")]        // h silente
    [InlineData("lluvia",  "yubia")]      // ll→y, v→b
    [InlineData("queso",   "keso")]       // qu→k
    [InlineData("gente",   "jente")]      // g+e→j
    [InlineData("guerra",  "gerra")]      // gu+e→g (u silent)
    [InlineData("cine",    "sine")]       // c+i→s (seseo)
    [InlineData("casa",    "kasa")]       // c→k
    [InlineData("niño",    "ninyo")]      // ñ→ny
    [InlineData("cerveza", "serbesa")]    // c+e→s, v→b, z→s
    [InlineData("exacto",  "eksasto")]    // x→ks, x before consonant→s
    public void Spanish_ConvertWord_AppliesRules(string input, string expected)
    {
        var engine = new SpanishEngine();
        Assert.Equal(expected, engine.ConvertWord(input));
    }

    [Fact]
    public void Spanish_ConverterViaFactory_ConvertsPhrase()
    {
        var converter = new PhoneticConverter(PhoneticEngineFactory.Create(Language.Spanish));
        Assert.Equal("Language.Spanish", $"Language.{converter.Language}");
        string result = converter.ConvertParagraph("Hola mundo. ¿Cómo estás?");
        Assert.Equal("Ola mundo. ¿Kómo estás?", result);
    }

    [Fact]
    public void Spanish_PreservesCapitalization()
    {
        var engine = new SpanishEngine();
        Assert.Equal("Ola",  engine.ConvertWord("Hola"));
        Assert.Equal("OLA",  engine.ConvertWord("HOLA"));
    }

    // ── Portuguese ────────────────────────────────────────────────────────────────

    [Theory]
    [InlineData("chave",   "xave")]      // ch→x (/ʃ/)
    [InlineData("nhoque",  "nyoke")]     // nh→ny, c→k
    [InlineData("filho",   "filyo")]     // lh→ly
    [InlineData("açúcar",  "asukar")]    // ç→s, ú→u, c→k
    [InlineData("ação",    "asaun")]     // ç→s, ão→aun
    [InlineData("casa",    "kaza")]      // c→k, s between vowels→z
    [InlineData("passo",   "paso")]      // ss between vowels→s
    [InlineData("exemplo", "ezeimplo")]  // enx→enz
    [InlineData("cidade",  "sidade")]    // c+i→s
    public void Portuguese_ConvertWord_AppliesRules(string input, string expected)
    {
        var engine = new PortugueseEngine();
        Assert.Equal(expected, engine.ConvertWord(input));
    }

    [Fact]
    public void Portuguese_ConverterViaFactory_ConvertsPhrase()
    {
        var converter = new PhoneticConverter(PhoneticEngineFactory.Create(Language.Portuguese));
        Assert.Equal("Language.Portuguese", $"Language.{converter.Language}");
        string result = converter.ConvertParagraph("Olá mundo. Como vai?");
        Assert.Equal("Ola mundo. Komo bai?", result);
    }

    // ── French ───────────────────────────────────────────────────────────────────

    [Theory]
    [InlineData("bonjour",  "bonzhur")]  // j→zh, final r kept
    [InlineData("château",  "shato")]    // ch→sh, eau→o, final silent
    [InlineData("rouge",    "ruzh")]     // ou→u, ge→zh (final e dropped)
    [InlineData("maison",   "mezoN")]    // ai→è... wait, actually ai→è, s between vowels→z, on→oN
    [InlineData("eau",      "o")]        // eau→o
    [InlineData("fois",     "fwa")]      // oi→wa, final s silent
    [InlineData("chien",    "shaN")]     // ch→sh, ien: i + en(nasal)
    [InlineData("nuit",     "nui")]      // ou... actually nui: n+u+i+t(silent)
    [InlineData("fleur",    "flör")]     // eu→ö
    public void French_ConvertWord_AppliesRules(string input, string expected)
    {
        var engine = new FrenchEngine();
        Assert.Equal(expected, engine.ConvertWord(input));
    }

    [Fact]
    public void French_ConverterViaFactory_ConvertsPhrase()
    {
        var converter = new PhoneticConverter(PhoneticEngineFactory.Create(Language.French));
        Assert.Equal("Language.French", $"Language.{converter.Language}");
        string result = converter.ConvertParagraph("Bonjour le monde.");
        Assert.NotEmpty(result);
        Assert.StartsWith("Bonzhur", result);
    }

    // ── Factory ───────────────────────────────────────────────────────────────────

    [Fact]
    public void Factory_Create_ReturnsCorrectEngineType()
    {
        Assert.IsType<EnglishEngine>(PhoneticEngineFactory.Create(Language.English));
        Assert.IsType<SpanishEngine>(PhoneticEngineFactory.Create(Language.Spanish));
        Assert.IsType<PortugueseEngine>(PhoneticEngineFactory.Create(Language.Portuguese));
        Assert.IsType<FrenchEngine>(PhoneticEngineFactory.Create(Language.French));
    }

    [Fact]
    public void Factory_Create_UnsupportedLanguage_ThrowsArgumentOutOfRangeException()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            PhoneticEngineFactory.Create((Language)999));
    }

    // ── RuleBasedEngine — general behaviour ───────────────────────────────────────

    [Fact]
    public void RuleBased_ConvertWord_NullOrEmpty_ReturnsNull()
    {
        var engine = new SpanishEngine();
        Assert.Null(engine.ConvertWord(""));
        Assert.Null(engine.ConvertWord(null!));
    }

    [Fact]
    public void RuleBased_TextLooksForeign_AlwaysFalse()
    {
        // Rule-based converters never flag text as foreign.
        var converter = new PhoneticConverter(PhoneticEngineFactory.Create(Language.Spanish));
        Assert.False(converter.TextLooksForeign("xyzqwk zvbhjp qrstuvx mnopqz"));
    }

    [Fact]
    public void PhoneticConverter_ExposesLanguage()
    {
        Assert.Equal(Language.English,    new PhoneticConverter().Language);
        Assert.Equal(Language.Spanish,    new PhoneticConverter(PhoneticEngineFactory.Create(Language.Spanish)).Language);
        Assert.Equal(Language.Portuguese, new PhoneticConverter(PhoneticEngineFactory.Create(Language.Portuguese)).Language);
        Assert.Equal(Language.French,     new PhoneticConverter(PhoneticEngineFactory.Create(Language.French)).Language);
    }
}
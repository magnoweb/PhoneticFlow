using PhoneticFlow;
using Xunit;

namespace PhoneticFlow.Tests;

public class PhoneticDictionaryTests
{
    private readonly PhoneticDictionary _dict = PhoneticFlow.PhoneticDictionary.Shared;

    [Theory]
    [InlineData("a", "a")]
    [InlineData("hello", "heló")]
    [InlineData("world", "wurld")]
    [InlineData("this", "thiss")]
    [InlineData("test", "test")]
    [InlineData("cannot", "cannot")]
    [InlineData("read", "reed")]
    public void Lookup_SimpleWords_ReturnsExpectedSpelling(string word, string expected)
    {
        Assert.Equal(expected, _dict.Lookup(word));
    }

    [Fact]
    public void Lookup_UnknownWord_ReturnsNull()
    {
        Assert.Null(_dict.Lookup("zzznotarealword123abcxyz"));
    }

    [Fact]
    public void Lookup_CapitalizedWord_RestoresCapitalization()
    {
        Assert.Equal("Heló", _dict.Lookup("Hello"));
    }

    [Fact]
    public void Lookup_AllCapsWord_ReturnsAllCaps()
    {
        Assert.Equal("HELÓ", _dict.Lookup("HELLO"));
    }

    [Fact]
    public void Lookup_Contraction_IsLookedUpAsSingleToken()
    {
        // "don't" is stored as a single dictionary entry, not split into "do" + "n't".
        Assert.Equal("doan’t", _dict.Lookup("don't"));
    }

    [Fact]
    public void Lookup_PosAmbiguousWord_DefaultsToNounReading()
    {
        // "abstract" has aj/n/v entries; aj and n share the spelling "ábstract",
        // while v is spelled "abstract". The default resolver prefers "n".
        Assert.Equal("ábstract", _dict.Lookup("abstract"));
    }

    [Fact]
    public void Lookup_WithCustomPosResolver_CanOverrideAmbiguousWords()
    {
        // A consumer-supplied resolver can pick a different reading, e.g. always
        // preferring the verb form when one is available.
        PosResolver preferVerb = (_, variants) =>
            variants.TryGetValue("v", out string? v) ? v : variants.Values.First();

        var dict = new PhoneticDictionary(preferVerb);

        Assert.Equal("abstract", dict.Lookup("abstract"));
    }

    [Fact]
    public void Asciify_ReplacesDiacriticsAndTypographicApostrophe()
    {
        Assert.Equal("cafe", PhoneticDictionary.Asciify("café"));
        Assert.Equal("don't", PhoneticDictionary.Asciify("don’t"));
    }

    [Fact]
    public void Asciify_PreservesCaseOfReplacement()
    {
        Assert.Equal("CAFE", PhoneticDictionary.Asciify("CAFÉ"));
    }

    [Fact]
    public void IsMixedCase_DetectsInnerCapitalLetters()
    {
        Assert.True(PhoneticDictionary.IsMixedCase("JavaScript"));
        Assert.False(PhoneticDictionary.IsMixedCase("Hello"));
        Assert.False(PhoneticDictionary.IsMixedCase("HELLO"));
        Assert.False(PhoneticDictionary.IsMixedCase("hello"));
    }

    [Theory]
    [InlineData("cats's", "cats", "'s")]
    [InlineData("we've", "we", "'ve")]
    [InlineData("hello", "hello", "")]
    public void StripGenericContraction_SplitsStemAndContraction(string input, string expectedWord, string expectedContraction)
    {
        (string word, string contraction) = PhoneticDictionary.StripGenericContraction(input);
        Assert.Equal(expectedWord, word);
        Assert.Equal(expectedContraction, contraction);
    }
}
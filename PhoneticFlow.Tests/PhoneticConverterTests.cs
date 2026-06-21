using PhoneticFlow;
using Xunit;

namespace PhoneticFlow.Tests;

public class PhoneticConverterTests
{
    [Fact]
    public void ConvertParagraph_SimpleSentence_ConvertsKnownWords()
    {
        var converter = new PhoneticConverter();

        string result = converter.ConvertParagraph("Hello world. This is a test.");

        Assert.Equal("Heló wurld. Thiss is a test.", result);
    }

    [Fact]
    public void ConvertParagraph_PreservesPunctuationAndWhitespace()
    {
        var converter = new PhoneticConverter();

        string result = converter.ConvertParagraph("Hello, world!");

        Assert.Equal("Heló, wurld!", result);
    }

    [Fact]
    public void ConvertParagraph_UnknownWord_IsLeftUnchanged()
    {
        var converter = new PhoneticConverter();

        string result = converter.ConvertParagraph("hello zzznotarealword123abcxyz");

        Assert.Contains("zzznotarealword123abcxyz", result);
    }

    [Fact]
    public void ConvertParagraph_ForeignLookingText_IsReturnedUnchanged()
    {
        var converter = new PhoneticConverter();
        const string foreignText = "xyzqwk zvbhjp qrstuvx mnopqz";

        string result = converter.ConvertParagraph(foreignText, testIfForeign: true);

        Assert.Equal(foreignText, result);
    }

    [Fact]
    public void ConvertParagraph_TrackUnknownWords_CountsThem()
    {
        var converter = new PhoneticConverter(trackUnknownWords: true);

        converter.ConvertParagraph("hello zzznotarealword zzznotarealword", testIfForeign: false);

        Assert.NotNull(converter.UnknownWordCounts);
        Assert.Equal(2, converter.UnknownWordCounts!["zzznotarealword"]);
    }

    [Fact]
    public void TokenizeText_SplitsWordsAndPunctuation()
    {
        List<string> tokens = PhoneticConverter.TokenizeText("Hello, world!");

        Assert.Equal(new[] { "Hello", ", ", "world", "!" }, tokens);
    }

    [Theory]
    [InlineData("Hello.", true)]
    [InlineData("Hello,", false)]
    [InlineData("Really?!", true)]
    [InlineData("hello", false)]
    public void EndsSentence_DetectsSentenceTerminators(string token, bool expected)
    {
        Assert.Equal(expected, PhoneticConverter.EndsSentence(token));
    }

    [Fact]
    public void TypedTokenize_RecognizesUrlsAndDoesNotSplitThem()
    {
        List<(TokenType Type, string Text)> tokens =
            PhoneticConverter.TypedTokenize("Visit https://example.com/path for more info.");

        Assert.Contains(tokens, t => t.Type == TokenType.Url && t.Text.Contains("example.com"));
    }

    [Fact]
    public void Reset_ClearsSentenceStartTracking()
    {
        var converter = new PhoneticConverter();
        converter.ConvertParagraph("Hello world.", startsSentence: true);
        converter.Reset();

        // After Reset, converting a fragment that doesn't start a new sentence still
        // behaves as if it does, since internal state was cleared.
        string result = converter.ConvertParagraph("hello", startsSentence: false);

        Assert.Equal("heló", result);
    }
}
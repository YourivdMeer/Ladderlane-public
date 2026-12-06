using System.Text.RegularExpressions;
using FactorySim.Core.Iec;
using FactorySim.Core.Localization;

namespace FactorySim.Core.Tests.Iec;

/// <summary>Plan 54: every message code has a text in both languages. The list of codes is read from <see cref="IecCodes"/>, so it grows with later blocks.</summary>
public class IecMessagesTests
{
    private static readonly string Folder = Path.Combine(AppContext.BaseDirectory, "lang");

    private static readonly IReadOnlyList<LanguageFile> Languages = LanguageFile.LoadFolder(Folder);

    private static IReadOnlyList<string> Codes() =>
        typeof(IecCodes).GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)
            .Where(f => f.IsLiteral && f.FieldType == typeof(string))
            .Select(f => (string)f.GetRawConstantValue()!)
            .ToList();

    [Fact]
    public void There_are_codes_and_each_has_the_shape_of_a_code()
    {
        IReadOnlyList<string> codes = Codes();
        Assert.NotEmpty(codes);
        Assert.All(codes, code => Assert.Matches(new Regex("^[STNRW][0-9]{3}$"), code));
    }

    [Fact]
    public void No_code_is_used_twice()
    {
        IReadOnlyList<string> codes = Codes();
        Assert.Equal(codes.Count, codes.Distinct().Count());
    }

    [Theory]
    [InlineData("nl")]
    [InlineData("en")]
    public void Every_code_has_a_text_in_each_language(string language)
    {
        LanguageFile file = Languages.Single(l => l.Code == language);
        var missing = Codes().Where(code => !file.Texts.ContainsKey(IecMessages.Key(code))).ToList();
        Assert.Empty(missing);
    }

    [Fact]
    public void Every_code_has_a_Dutch_text_in_code()
    {
        var missing = Codes().Where(code => IecMessages.DutchText(code) == code).ToList();
        Assert.Empty(missing);
    }

    [Fact]
    public void The_Dutch_file_says_the_same_as_the_Dutch_text_in_code()
    {
        LanguageFile dutch = Languages.Single(l => l.Code == "nl");
        var different = Codes().Where(code => dutch.Texts[IecMessages.Key(code)] != IecMessages.DutchText(code)).ToList();
        Assert.Empty(different);
    }

    [Theory]
    [InlineData("nl")]
    [InlineData("en")]
    public void Every_text_can_be_filled_in_with_its_values(string language)
    {
        var strings = new Strings(Languages, language);
        var origin = IecOrigin.At(1, 1, 1);
        foreach (string code in Codes())
        {
            var diagnostic = new IecDiagnostic(code, IecSeverity.Error, origin, new object?[] { "a", "b", "c", "d" });
            string text = IecMessages.Text(diagnostic, strings);
            Assert.False(string.IsNullOrWhiteSpace(text), code);
            Assert.DoesNotContain("{", text);
            Assert.DoesNotContain("plcmsg.", text);
        }
    }

    [Theory]
    [InlineData("a := 1\nbNext := 2;", ";")]
    [InlineData("a := (1 + 2\nbNext := 3;", ")")]
    [InlineData("IF a > 1\n  bNext := 1;\nEND_IF", "THEN")]
    [InlineData("WHILE a < 3\n  bNext := 1;\nEND_WHILE", "DO")]
    [InlineData("FOR i := 1 TO 3\n  bNext := 1;\nEND_FOR", "DO")]
    [InlineData("CASE x\n  1: bNext := 1;\nEND_CASE", "OF")]
    public void A_missing_closing_token_names_only_that_token_in_each_language(string source, string token)
    {
        // Plan 75: the message stands on the line where the token is missing, so it must not name the token on the next line.
        IecDiagnostic error = StParser.ParseBody(source).Diagnostics.First(d => d.Code == IecCodes.ClosingTokenMissing);
        string dutch = IecMessages.Text(error, new Strings(Languages, "nl"));
        string english = IecMessages.Text(error, new Strings(Languages, "en"));
        Assert.Equal($"Hier ontbreekt ‘{token}’.", dutch);
        Assert.Equal($"‘{token}’ is missing here.", english);
        Assert.DoesNotContain("bNext", dutch);
        Assert.DoesNotContain("bNext", english);
        Assert.Equal($"Hier ontbreekt ‘{token}’.", IecMessages.Text(error, Strings.Empty));
    }

    [Fact]
    public void The_text_follows_the_language()
    {
        var diagnostic = new IecDiagnostic(IecCodes.UnknownCharacter, IecSeverity.Error, IecOrigin.At(1, 1, 1), new object?[] { "?" });
        string dutch = IecMessages.Text(diagnostic, new Strings(Languages, "nl"));
        string english = IecMessages.Text(diagnostic, new Strings(Languages, "en"));
        Assert.Contains("?", dutch);
        Assert.Contains("?", english);
        Assert.NotEqual(dutch, english);
    }

    [Fact]
    public void Without_languages_the_Dutch_text_in_code_is_used()
    {
        var diagnostic = new IecDiagnostic(IecCodes.NumberTooLarge, IecSeverity.Error, IecOrigin.At(1, 1, 3), new object?[] { "999" });
        Assert.Equal("Het getal ‘999’ is te groot.", IecMessages.Text(diagnostic, Strings.Empty));
    }
}

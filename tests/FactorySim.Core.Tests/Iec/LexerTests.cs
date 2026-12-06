using FactorySim.Core.Iec;

namespace FactorySim.Core.Tests.Iec;

/// <summary>Plan 54: the ST lexer.</summary>
public class LexerTests
{
    private static List<Token> Tokens(string source) =>
        StLexer.Lex(source).Tokens.Where(t => t.Kind != TokenKind.EndOfFile).ToList();

    private static Token One(string source)
    {
        List<Token> tokens = Tokens(source);
        Assert.Single(tokens);
        return tokens[0];
    }

    [Fact]
    public void The_list_ends_with_an_end_of_file_token()
    {
        LexResult result = StLexer.Lex("a");
        Assert.Equal(TokenKind.EndOfFile, result.Tokens[^1].Kind);
        Assert.Equal(2, result.Tokens.Count);
    }

    [Fact]
    public void Keywords_in_any_case_are_keywords_and_keep_their_spelling()
    {
        Token token = One("End_If");
        Assert.Equal(TokenKind.Keyword, token.Kind);
        Assert.Equal("End_If", token.Text);
        Assert.Equal("END_IF", token.Upper);
        Assert.True(token.IsKeyword("END_IF"));
        Assert.Equal(TokenKind.Keyword, One("while").Kind);
        Assert.Equal(TokenKind.Keyword, One("PROGRAM").Kind);
    }

    [Fact]
    public void Names_are_identifiers_and_a_dotted_name_is_three_tokens()
    {
        Assert.Equal(TokenKind.Identifier, One("nCounter_2").Kind);
        Assert.Equal(TokenKind.Identifier, One("INT").Kind);
        List<Token> tokens = Tokens("IO.iStart");
        Assert.Equal(new[] { "IO", ".", "iStart" }, tokens.Select(t => t.Text));
        Assert.Equal(TokenKind.Symbol, tokens[1].Kind);
    }

    [Theory]
    [InlineData("42", 42UL, 10)]
    [InlineData("1_000_000", 1000000UL, 10)]
    [InlineData("2#1010_1010", 170UL, 2)]
    [InlineData("8#17", 15UL, 8)]
    [InlineData("16#FF", 255UL, 16)]
    [InlineData("16#1E5", 485UL, 16)]
    [InlineData("16#ff", 255UL, 16)]
    public void Whole_numbers(string text, ulong value, int numberBase)
    {
        Token token = One(text);
        Assert.Equal(TokenKind.Integer, token.Kind);
        Assert.Equal(value, token.IntegerValue);
        Assert.Equal(numberBase, token.Base);
        Assert.Equal(text, token.Text);
    }

    [Theory]
    [InlineData("3.14", 3.14)]
    [InlineData("0.5", 0.5)]
    [InlineData("1.5E3", 1500.0)]
    [InlineData("2.5e-2", 0.025)]
    [InlineData("1e2", 100.0)]
    [InlineData("1_0.5", 10.5)]
    public void Real_numbers(string text, double value)
    {
        Token token = One(text);
        Assert.Equal(TokenKind.Real, token.Kind);
        Assert.Equal(value, token.RealValue, 12);
    }

    [Fact]
    public void A_range_is_two_numbers_and_not_a_real()
    {
        List<Token> tokens = Tokens("1..5");
        Assert.Equal(new[] { TokenKind.Integer, TokenKind.Symbol, TokenKind.Integer }, tokens.Select(t => t.Kind));
        Assert.Equal("..", tokens[1].Text);
        Assert.Equal(5UL, tokens[2].IntegerValue);
    }

    [Fact]
    public void A_number_followed_by_a_dot_and_a_name_stays_a_whole_number()
    {
        List<Token> tokens = Tokens("3.x");
        Assert.Equal(TokenKind.Integer, tokens[0].Kind);
        Assert.Equal(".", tokens[1].Text);
    }

    [Fact]
    public void True_and_false_are_booleans_in_any_case()
    {
        Token yes = One("true");
        Token no = One("FALSE");
        Assert.Equal(TokenKind.Boolean, yes.Kind);
        Assert.True(yes.BoolValue);
        Assert.Equal(TokenKind.Boolean, no.Kind);
        Assert.False(no.BoolValue);
    }

    [Fact]
    public void A_typed_literal_carries_its_type()
    {
        Token five = One("INT#5");
        Assert.Equal(TokenKind.Integer, five.Kind);
        Assert.Equal("INT", five.TypeName);
        Assert.Equal(5UL, five.IntegerValue);

        Token hex = One("byte#16#FF");
        Assert.Equal("BYTE", hex.TypeName);
        Assert.Equal(255UL, hex.IntegerValue);
        Assert.Equal(16, hex.Base);

        Token negative = One("DINT#-7");
        Assert.True(negative.Negative);
        Assert.Equal(7UL, negative.IntegerValue);

        Token real = One("REAL#1.5");
        Assert.Equal(TokenKind.Real, real.Kind);
        Assert.Equal("REAL", real.TypeName);
        Assert.Equal(1.5, real.RealValue);

        Token flag = One("BOOL#TRUE");
        Assert.Equal(TokenKind.Boolean, flag.Kind);
        Assert.True(flag.BoolValue);
    }

    [Theory]
    [InlineData("T#5s", 5000L)]
    [InlineData("T#1.5s", 1500L)]
    [InlineData("TIME#250ms", 250L)]
    [InlineData("t#1m", 60000L)]
    [InlineData("T#1h30m", 5400000L)]
    [InlineData("T#1d2h3m4s5ms", 93784005L)]
    [InlineData("T#1S", 1000L)]
    [InlineData("T#2MS", 2L)]
    [InlineData("T#-5s", -5000L)]
    [InlineData("T#1_000ms", 1000L)]
    public void Time_literals(string text, long milliseconds)
    {
        Token token = One(text);
        Assert.Equal(TokenKind.Time, token.Kind);
        Assert.Equal(milliseconds, token.Milliseconds);
        Assert.Equal(text, token.Text);
    }

    [Theory]
    [InlineData(":=")]
    [InlineData("=>")]
    [InlineData("<=")]
    [InlineData(">=")]
    [InlineData("<>")]
    [InlineData("**")]
    [InlineData("..")]
    [InlineData("+")]
    [InlineData(";")]
    [InlineData("&")]
    public void Operators_take_the_longest_match(string text)
    {
        Token token = One(text);
        Assert.Equal(TokenKind.Symbol, token.Kind);
        Assert.Equal(text, token.Text);
    }

    [Fact]
    public void A_colon_before_an_equals_sign_is_one_assignment()
    {
        Assert.Equal(new[] { "x", ":=", "1", ";" }, Tokens("x:=1;").Select(t => t.Text));
        Assert.Equal(new[] { "x", ":", "INT" }, Tokens("x : INT").Select(t => t.Text));
    }

    [Fact]
    public void A_direct_address_is_one_token()
    {
        Token token = One("%IX0.2");
        Assert.Equal(TokenKind.DirectAddress, token.Kind);
        Assert.Equal("%IX0.2", token.Text);
        Assert.Equal(TokenKind.DirectAddress, One("%QW3").Kind);
    }

    [Fact]
    public void A_string_is_one_token()
    {
        Token token = One("'hello world'");
        Assert.Equal(TokenKind.String, token.Kind);
        Assert.Equal("'hello world'", token.Text);
    }

    [Fact]
    public void A_block_comment_is_skipped_also_over_lines()
    {
        LexResult result = StLexer.Lex("a (* one\r\n two *) b");
        Assert.Empty(result.Diagnostics);
        List<Token> tokens = result.Tokens.Where(t => t.Kind != TokenKind.EndOfFile).ToList();
        Assert.Equal(new[] { "a", "b" }, tokens.Select(t => t.Text));
        Assert.Equal(2, tokens[1].Origin.Line);
        Assert.Equal(9, tokens[1].Origin.Column);
    }

    [Fact]
    public void A_line_comment_runs_to_the_end_of_the_line()
    {
        List<Token> tokens = Tokens("a // x := 1;\nb");
        Assert.Equal(new[] { "a", "b" }, tokens.Select(t => t.Text));
        Assert.Equal(2, tokens[1].Origin.Line);
    }

    [Fact]
    public void A_comment_that_does_not_close_is_reported_at_its_start()
    {
        LexResult result = StLexer.Lex("a := 1;\n  (* never closes\nb := 2;");
        IecDiagnostic diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal(IecCodes.CommentNotClosed, diagnostic.Code);
        Assert.Equal(IecSeverity.Error, diagnostic.Severity);
        Assert.Equal(2, diagnostic.Origin.Line);
        Assert.Equal(3, diagnostic.Origin.Column);
        Assert.Equal(2, diagnostic.Origin.Length);
    }

    [Fact]
    public void A_pragma_is_skipped_with_a_warning()
    {
        LexResult result = StLexer.Lex("{attribute 'hide'} a");
        IecDiagnostic diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal(IecCodes.PragmaIgnored, diagnostic.Code);
        Assert.Equal(IecSeverity.Warning, diagnostic.Severity);
        Assert.Equal(1, diagnostic.Origin.Column);
        Assert.Equal(18, diagnostic.Origin.Length);
        Assert.False(result.HasErrors);
        Assert.Equal(new[] { "a" }, result.Tokens.Where(t => t.Kind != TokenKind.EndOfFile).Select(t => t.Text));
    }

    [Fact]
    public void A_pragma_that_does_not_close_is_an_error()
    {
        LexResult result = StLexer.Lex("x {oops");
        Assert.Contains(result.Diagnostics, d => d.Code == IecCodes.PragmaNotClosed && d.Origin.Column == 3);
    }

    [Fact]
    public void An_unknown_character_has_line_column_and_length()
    {
        LexResult result = StLexer.Lex("a := 1;\n  b := 2 ? 3;");
        IecDiagnostic diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal(IecCodes.UnknownCharacter, diagnostic.Code);
        Assert.Equal(IecSeverity.Error, diagnostic.Severity);
        Assert.Equal(2, diagnostic.Origin.Line);
        Assert.Equal(10, diagnostic.Origin.Column);
        Assert.Equal(1, diagnostic.Origin.Length);
        Assert.Equal("?", diagnostic.Args[0]);
        Assert.Contains(result.Tokens, t => t.Kind == TokenKind.Error && t.Text == "?");
    }

    [Fact]
    public void Lexing_goes_on_after_an_error()
    {
        LexResult result = StLexer.Lex("a ? b");
        Assert.Equal(new[] { "a", "?", "b" }, result.Tokens.Where(t => t.Kind != TokenKind.EndOfFile).Select(t => t.Text));
    }

    [Fact]
    public void A_whole_number_too_large_for_64_bits_is_an_error()
    {
        LexResult result = StLexer.Lex("99999999999999999999");
        IecDiagnostic diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal(IecCodes.NumberTooLarge, diagnostic.Code);
        Assert.Equal(1, diagnostic.Origin.Column);
        Assert.Equal(20, diagnostic.Origin.Length);
    }

    [Fact]
    public void A_digit_that_does_not_fit_the_base_is_an_error()
    {
        LexResult result = StLexer.Lex("2#1012");
        IecDiagnostic diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal(IecCodes.DigitNotInBase, diagnostic.Code);
        Assert.Equal("2", diagnostic.Args[0]);
        Assert.Equal(2, diagnostic.Args[1]);
        Assert.Equal(6, diagnostic.Origin.Column);
    }

    [Theory]
    [InlineData("T#")]
    [InlineData("T#5")]
    [InlineData("T#5x")]
    [InlineData("T#s")]
    public void A_broken_time_literal_is_an_error(string text)
    {
        LexResult result = StLexer.Lex(text);
        Assert.Contains(result.Diagnostics, d => d.Code == IecCodes.TimeLiteralInvalid);
    }

    [Fact]
    public void A_string_that_does_not_close_is_an_error()
    {
        LexResult result = StLexer.Lex("'abc\nx");
        Assert.Contains(result.Diagnostics, d => d.Code == IecCodes.StringNotClosed && d.Origin.Line == 1);
    }

    [Fact]
    public void A_typed_literal_with_a_wrong_value_is_an_error()
    {
        LexResult result = StLexer.Lex("INT#abc");
        Assert.Contains(result.Diagnostics, d => d.Code == IecCodes.TypedLiteralInvalid);
    }

    [Fact]
    public void Positions_are_one_based_and_a_tab_is_one_column()
    {
        List<Token> tokens = Tokens("a\n\tb := 1;");
        Assert.Equal(1, tokens[0].Origin.Line);
        Assert.Equal(1, tokens[0].Origin.Column);
        Assert.Equal(2, tokens[1].Origin.Line);
        Assert.Equal(2, tokens[1].Origin.Column);
        Assert.Equal(1, tokens[1].Origin.Length);
        Assert.Equal(4, tokens[2].Origin.Column);
        Assert.Equal(2, tokens[2].Origin.Length);
    }

    [Theory]
    [InlineData("\r\n")]
    [InlineData("\n")]
    [InlineData("\r")]
    public void Every_kind_of_line_break_counts_as_one(string newline)
    {
        List<Token> tokens = Tokens("a" + newline + "b" + newline + "c");
        Assert.Equal(new[] { 1, 2, 3 }, tokens.Select(t => t.Origin.Line));
        Assert.All(tokens, t => Assert.Equal(1, t.Origin.Column));
    }

    [Fact]
    public void The_pou_and_the_part_are_on_every_origin()
    {
        LexResult result = StLexer.Lex("a ?", "PLC_PRG", IecPart.Declaration);
        Assert.All(result.Tokens, t =>
        {
            Assert.Equal("PLC_PRG", t.Origin.Pou);
            Assert.Equal(IecPart.Declaration, t.Origin.Part);
        });
        Assert.Equal("PLC_PRG", result.Diagnostics[0].Origin.Pou);
    }

    [Fact]
    public void A_small_program_lexes_without_messages()
    {
        const string program = "PROGRAM PLC_PRG\r\nVAR\r\n  tOn : TON;\r\n  nCount : UDINT := 16#10;\r\nEND_VAR\r\n"
            + "(* sort *)\r\nIF IO.iAtPusher AND NOT bBusy THEN\r\n  nCount := nCount + 1; // count\r\n  CASE nCount OF 1..5: bBusy := TRUE; END_CASE\r\nEND_IF\r\n";
        LexResult result = StLexer.Lex(program, "PLC_PRG");
        Assert.Empty(result.Diagnostics);
        Assert.DoesNotContain(result.Tokens, t => t.Kind == TokenKind.Error);
    }
}

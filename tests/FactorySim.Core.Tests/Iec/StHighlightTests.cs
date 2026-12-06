using FactorySim.Core.Iec;

namespace FactorySim.Core.Tests.Iec;

/// <summary>Plan 62: the pieces of colour of ST source (1-based lines and columns, one piece never crosses a line).</summary>
public class StHighlightTests
{
    private static List<(string Text, StHighlightKind Kind)> Pieces(string source)
    {
        string[] lines = source.Replace("\r\n", "\n").Split('\n');
        return StHighlight.Spans(source)
            .Select(s => (lines[s.Line - 1].Substring(s.Column - 1, s.Length), s.Kind))
            .ToList();
    }

    private static StHighlightKind KindOf(string source, string text) =>
        Pieces(source).First(p => p.Text == text).Kind;

    [Theory]
    [InlineData("IF")]
    [InlineData("if")]
    [InlineData("End_If")]
    [InlineData("VAR_INPUT")]
    [InlineData("mod")]
    public void Keywords_are_keywords_in_every_spelling(string word)
    {
        Assert.Equal(StHighlightKind.Keyword, KindOf(word, word));
    }

    [Fact]
    public void Type_names_get_their_own_kind_and_other_names_none()
    {
        string source = "VAR\n  nCount : Int;\n  bOn : BOOL;\nEND_VAR";
        Assert.Equal(StHighlightKind.Type, KindOf(source, "Int"));
        Assert.Equal(StHighlightKind.Type, KindOf(source, "BOOL"));
        Assert.DoesNotContain(Pieces(source), p => p.Text == "nCount");
    }

    [Fact]
    public void Literals_have_kinds()
    {
        Assert.Equal(StHighlightKind.Number, KindOf("x := 42;", "42"));
        Assert.Equal(StHighlightKind.Number, KindOf("x := 16#FF;", "16#FF"));
        Assert.Equal(StHighlightKind.Number, KindOf("x := 1.5E3;", "1.5E3"));
        Assert.Equal(StHighlightKind.Number, KindOf("x := TRUE;", "TRUE"));
        Assert.Equal(StHighlightKind.Number, KindOf("t := T#2s300ms;", "T#2s300ms"));
        Assert.Equal(StHighlightKind.String, KindOf("s := 'abc';", "'abc'"));
    }

    [Fact]
    public void An_IO_name_is_one_piece_in_any_case()
    {
        Assert.Equal(StHighlightKind.IoVariable, KindOf("IO.bRun := TRUE;", "IO.bRun"));
        Assert.Equal(StHighlightKind.IoVariable, KindOf("io.bRun := TRUE;", "io.bRun"));
        Assert.Equal(StHighlightKind.IoVariable, KindOf("x := IO . bRun;", "IO . bRun"));
    }

    [Fact]
    public void A_line_comment_runs_to_the_end_of_the_line()
    {
        var pieces = Pieces("x := 1; // IF then\ny := 2;");
        Assert.Contains(("// IF then", StHighlightKind.Comment), pieces);
        Assert.DoesNotContain(pieces, p => p.Text == "IF");
    }

    [Fact]
    public void A_block_comment_that_began_on_an_earlier_line_colours_each_line_it_covers()
    {
        string source = "(* start\nIF x THEN\nend *) y := 1;";
        var spans = StHighlight.Spans(source).ToList();
        Assert.Contains(spans, s => s is { Line: 1, Column: 1, Length: 8, Kind: StHighlightKind.Comment });
        Assert.Contains(spans, s => s is { Line: 2, Column: 1, Length: 9, Kind: StHighlightKind.Comment });
        Assert.Contains(spans, s => s is { Line: 3, Column: 1, Length: 6, Kind: StHighlightKind.Comment });
        Assert.DoesNotContain(spans, s => s.Line == 2 && s.Kind == StHighlightKind.Keyword);
        Assert.Contains(spans, s => s is { Line: 3, Column: 13, Length: 1, Kind: StHighlightKind.Number });
    }

    [Fact]
    public void An_unclosed_block_comment_runs_to_the_end_of_the_text()
    {
        var spans = StHighlight.Spans("x := 1;\n(* nooit\nafgesloten").ToList();
        Assert.Contains(spans, s => s is { Line: 2, Kind: StHighlightKind.Comment });
        Assert.Contains(spans, s => s is { Line: 3, Kind: StHighlightKind.Comment });
    }

    [Fact]
    public void Comment_marks_inside_a_string_are_not_comments()
    {
        var pieces = Pieces("s := '(* no *)';");
        Assert.Contains(("'(* no *)'", StHighlightKind.String), pieces);
        Assert.DoesNotContain(pieces, p => p.Kind == StHighlightKind.Comment);
    }

    [Fact]
    public void A_pragma_has_the_comment_colour()
    {
        Assert.Equal(StHighlightKind.Comment, KindOf("{attribute 'x'}\ny := 1;", "{attribute 'x'}"));
    }

    [Fact]
    public void Spans_come_in_order_and_do_not_overlap_and_crlf_counts_as_one_line_end()
    {
        string source = "IF IO.bRun THEN // x\r\n  n := n + 1; (* y *)\r\nEND_IF;";
        var spans = StHighlight.Spans(source).ToList();
        for (int i = 1; i < spans.Count; i++)
        {
            var (a, b) = (spans[i - 1], spans[i]);
            Assert.True(a.Line < b.Line || (a.Line == b.Line && a.Column + a.Length <= b.Column));
        }

        Assert.Contains(spans, s => s is { Line: 3, Column: 1, Length: 6, Kind: StHighlightKind.Keyword });
    }

    [Fact]
    public void Empty_text_has_no_spans()
    {
        Assert.Empty(StHighlight.Spans(string.Empty));
    }
}

using FactorySim.Core.Iec;
using Xunit;

namespace FactorySim.Core.Tests.Iec;

/// <summary>Plan 65: replacing and finding a name in ST source, by the tokens of the lexer.</summary>
public class StRenameTests
{
    [Fact]
    public void A_qualified_name_is_replaced_without_case()
    {
        string text = "IF io.IATPUSHER THEN\n    IO.oPusher := TRUE;\nEND_IF;";
        Assert.Equal("IF IO.iAtEnd THEN\n    IO.oPusher := TRUE;\nEND_IF;", StRename.Apply(text, "IO.iAtPusher", "IO.iAtEnd"));
    }

    [Fact]
    public void A_name_in_a_comment_or_a_string_is_left_alone()
    {
        string text = "(* IO.iAtPusher *) // IO.iAtPusher\nx := IO.iAtPusher; s := 'IO.iAtPusher';";
        Assert.Equal("(* IO.iAtPusher *) // IO.iAtPusher\nx := IO.iNew; s := 'IO.iAtPusher';", StRename.Apply(text, "IO.iAtPusher", "IO.iNew"));
    }

    [Fact]
    public void A_name_without_a_point_matches_a_bare_name_only()
    {
        string text = "nCount := nCount + 1;\nIO.nCount := nCount;";
        Assert.Equal("nTotal := nTotal + 1;\nIO.nCount := nTotal;", StRename.Apply(text, "nCount", "nTotal"));
    }

    [Fact]
    public void A_longer_name_is_not_a_match()
    {
        string text = "a := IO.iAtPusher2; b := IO.iAtPusher;";
        Assert.Equal("a := IO.iAtPusher2; b := IO.iX;", StRename.Apply(text, "IO.iAtPusher", "IO.iX"));
    }

    [Fact]
    public void Lines_with_windows_line_ends_count_right()
    {
        string text = "a := 1;\r\nb := IO.iX;\r\n\r\nIF IO.iX THEN c := 2; END_IF;\r\n";
        Assert.Equal("a := 1;\r\nb := IO.iY;\r\n\r\nIF IO.iY THEN c := 2; END_IF;\r\n", StRename.Apply(text, "IO.iX", "IO.iY"));
        Assert.Equal(new[] { 2, 4 }, StRename.Lines(text, "IO.iX"));
    }

    [Fact]
    public void A_text_without_the_name_comes_back_unchanged()
    {
        string text = "x := 1;";
        Assert.Same(text, StRename.Apply(text, "IO.iX", "IO.iY"));
        Assert.Empty(StRename.Lines(text, "IO.iX"));
    }
}

using FactorySim.Core.Iec;
using Xunit;

namespace FactorySim.Core.Tests.Iec;

/// <summary>Plan 67: which variables stand on which line of a body, read from the origins of the syntax tree.</summary>
public class StWatchTests
{
    private static string Show(IReadOnlyDictionary<int, IReadOnlyList<string>> lines) =>
        string.Join(" | ", lines.OrderBy(pair => pair.Key).Select(pair => pair.Key + ": " + string.Join(", ", pair.Value)));

    [Fact]
    public void Each_line_lists_the_names_on_it_in_the_order_of_the_text_and_a_literal_is_no_name()
    {
        var lines = StWatch.VariablesPerLine("nCount := nCount + 1;\nbOn := IO.iStart AND TRUE;\n\nnWait := 5;");

        Assert.Equal("1: nCount | 2: bOn, IO.iStart | 4: nWait", Show(lines));
    }

    [Fact]
    public void A_dotted_name_is_one_name_as_it_is_written()
    {
        var lines = StWatch.VariablesPerLine("io.OConveyor := IO.iStart;");

        Assert.Equal(new[] { "io.OConveyor", "IO.iStart" }, lines[1]);
    }

    [Fact]
    public void A_line_with_more_than_one_statement_has_the_names_of_all_of_them()
    {
        var lines = StWatch.VariablesPerLine("a := b; c := d AND e;\nIF f THEN g := h; END_IF");

        Assert.Equal("1: a, b, c, d, e | 2: f, g, h", Show(lines));
    }

    [Fact]
    public void An_IF_over_several_lines_gives_every_condition_and_every_statement_its_own_line()
    {
        string body = "IF IO.iStop OR NOT IO.iSimRunning THEN\n    bRun := FALSE;\nELSIF IO.iStart THEN\n    bRun := TRUE;\nELSE\n    bIdle := TRUE;\nEND_IF\nnAfter := 1;";

        Assert.Equal("1: IO.iStop, IO.iSimRunning | 2: bRun | 3: IO.iStart | 4: bRun | 6: bIdle | 8: nAfter", Show(StWatch.VariablesPerLine(body)));
    }

    [Fact]
    public void A_condition_that_runs_over_two_lines_puts_each_name_on_the_line_where_it_stands()
    {
        string body = "IF bRun AND\n   IO.iAtPusher THEN\n    nStep := 10;\nEND_IF";

        Assert.Equal("1: bRun | 2: IO.iAtPusher | 3: nStep", Show(StWatch.VariablesPerLine(body)));
    }

    [Fact]
    public void The_same_name_twice_on_a_line_is_listed_once_with_its_first_spelling_and_again_on_the_next_line()
    {
        var lines = StWatch.VariablesPerLine("x := y + Y + x;\nz := Y;");

        Assert.Equal("1: x, y | 2: z, Y", Show(lines));
    }

    [Fact]
    public void The_name_of_a_function_is_not_a_variable_but_its_arguments_are()
    {
        var lines = StWatch.VariablesPerLine("x := ABS(y) + LIMIT(MN := lo, IN := z, MX := hi);");

        Assert.Equal(new[] { "x", "y", "lo", "z", "hi" }, lines[1]);
    }

    [Fact]
    public void A_name_in_a_comment_is_not_counted()
    {
        var lines = StWatch.VariablesPerLine("(* nHidden *) a := 1; // nAlso\n(* more\n   nMore *)\nb := 2;");

        Assert.Equal("1: a | 4: b", Show(lines));
    }

    [Fact]
    public void A_FOR_loop_lists_its_counter_and_limits_and_the_statements_inside()
    {
        string body = "FOR i := nFrom TO nTo BY nStep DO\n    nSum := nSum + i;\nEND_FOR";

        Assert.Equal("1: i, nFrom, nTo, nStep | 2: nSum, i", Show(StWatch.VariablesPerLine(body)));
    }

    [Fact]
    public void A_CASE_lists_its_selector_the_names_in_its_labels_and_the_branches()
    {
        string body = "CASE nStep OF\n    0: bA := TRUE;\n    nOther: bB := TRUE;\n    1..nMax:\n        bC := TRUE;\nELSE\n    bD := TRUE;\nEND_CASE";

        Assert.Equal("1: nStep | 2: bA | 3: nOther, bB | 4: nMax | 5: bC | 7: bD", Show(StWatch.VariablesPerLine(body)));
    }

    [Fact]
    public void WHILE_and_REPEAT_list_their_conditions()
    {
        string body = "WHILE nA < nB DO\n    nA := nA + 1;\nEND_WHILE\nREPEAT\n    nB := nB - 1;\nUNTIL nB = nC\nEND_REPEAT";

        Assert.Equal("1: nA, nB | 2: nA | 5: nB | 6: nB, nC", Show(StWatch.VariablesPerLine(body)));
    }

    [Fact]
    public void A_text_without_names_or_with_only_comments_gives_nothing()
    {
        Assert.Empty(StWatch.VariablesPerLine(string.Empty));
        Assert.Empty(StWatch.VariablesPerLine("(* nothing here *)\n;\nRETURN;"));
    }

    [Fact]
    public void A_text_with_a_mistake_still_gives_the_names_of_the_statements_that_were_read()
    {
        var lines = StWatch.VariablesPerLine("a := 1;\nb := ;\nc := d;");

        Assert.Equal(new[] { "a" }, lines[1]);
        Assert.Equal(new[] { "c", "d" }, lines[3]);
    }

    [Fact]
    public void The_lines_are_counted_from_one_and_windows_line_ends_count_as_one_line_each()
    {
        var lines = StWatch.VariablesPerLine("a := 1;\r\nb := a;\r\n\r\nc := b;");

        Assert.Equal("1: a | 2: b, a | 4: c, b", Show(lines));
    }

    [Fact]
    public void The_tree_overload_gives_the_same_as_the_text()
    {
        const string body = "IF a THEN\n    b := c;\nEND_IF";
        var tree = StParser.ParseBody(body);

        Assert.Equal(Show(StWatch.VariablesPerLine(body)), Show(StWatch.VariablesPerLine(tree.Value)));
    }
}

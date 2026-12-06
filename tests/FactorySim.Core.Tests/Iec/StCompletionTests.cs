using FactorySim.Core.Iec;

namespace FactorySim.Core.Tests.Iec;

/// <summary>Plan 63: what the editor offers while typing.</summary>
public class StCompletionTests
{
    private static readonly ExternalSymbol[] Symbols =
    {
        new("IO", "iStart", IecType.Bool, false, null, true),
        new("IO", "iStop", IecType.Bool, false, null, true),
        new("IO", "oConveyor", IecType.Bool),
        new("", "nStep", IecType.Int),
        new("", "bRun", IecType.Bool),
    };

    private static List<string> Texts(string text, int line, int column) =>
        StCompletion.At(text, line, column, Symbols).Select(i => i.Text).ToList();

    [Fact]
    public void After_IO_dot_only_the_io_variables_are_offered()
    {
        List<string> texts = Texts("IO.", 1, 4);
        Assert.Equal(new[] { "iStart", "iStop", "oConveyor" }.Order(StringComparer.Ordinal), texts.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void After_IO_dot_the_typed_letters_filter_and_lower_case_works()
    {
        Assert.Equal(new[] { "iStart", "iStop" }, Texts("io.iS", 1, 6).Order(StringComparer.Ordinal).ToArray());
        Assert.Equal(new[] { "iStart" }, Texts("IO.ista", 1, 8));
    }

    [Fact]
    public void A_name_that_is_no_list_gets_no_members()
    {
        Assert.Empty(Texts("nStep.", 1, 7));
    }

    [Fact]
    public void Without_a_dot_locals_keywords_and_standard_functions_are_offered()
    {
        List<string> texts = Texts("n", 1, 2);
        Assert.Contains("nStep", texts);
        Assert.Contains("NOT", texts);
        Assert.DoesNotContain("bRun", texts);
        Assert.DoesNotContain("iStart", texts);

        List<string> all = Texts(string.Empty, 1, 1);
        Assert.Contains("IF", all);
        Assert.Contains("ABS", all);
        Assert.Contains("IO", all);
        Assert.Contains("bRun", all);
        Assert.DoesNotContain("iStart", all);
    }

    [Fact]
    public void The_kind_of_each_item_is_set()
    {
        IReadOnlyList<StCompletionItem> items = StCompletion.At(string.Empty, 1, 1, Symbols);
        Assert.Equal(StCompletionKind.Variable, items.First(i => i.Text == "nStep").Kind);
        Assert.Equal(StCompletionKind.Keyword, items.First(i => i.Text == "IF").Kind);
        Assert.Equal(StCompletionKind.Function, items.First(i => i.Text == "ABS").Kind);
        Assert.Equal(StCompletionKind.Io, StCompletion.At("IO.", 1, 4, Symbols)[0].Kind);
    }

    [Fact]
    public void The_cursor_on_a_later_line_uses_that_line()
    {
        Assert.Equal(new[] { "iStart" }, Texts("a := 1;\nb := IO.iSta", 2, 14));
    }

    [Fact]
    public void Nothing_is_offered_in_a_comment_or_a_string()
    {
        Assert.Empty(Texts("// IO.", 1, 7));
        Assert.Empty(Texts("(* ni", 1, 6));
        Assert.Empty(Texts("x := 'IO.", 1, 10));
    }

    [Fact]
    public void Locals_come_from_the_declaration_text()
    {
        IReadOnlyList<ExternalSymbol> locals = StCompletion.LocalSymbols("VAR\n  nCount : INT;\n  bOn, bOff : BOOL;\nEND_VAR");
        Assert.Equal(new[] { "nCount", "bOn", "bOff" }, locals.Select(l => l.Name).ToArray());
        Assert.All(locals, l => Assert.Equal(string.Empty, l.Gvl));
        Assert.Equal(IecType.Int, locals[0].Type);
        IReadOnlyList<StCompletionItem> items = StCompletion.At("bO", 1, 3, locals);
        Assert.Equal(new[] { "bOff", "bOn" }, items.Where(i => i.Kind == StCompletionKind.Variable).Select(i => i.Text).Order(StringComparer.Ordinal).ToArray());
    }

    [Fact]
    public void Locals_of_a_broken_declaration_do_not_throw()
    {
        Assert.NotNull(StCompletion.LocalSymbols("VAR\n nA : ;\n nB : INT;\n"));
    }
}

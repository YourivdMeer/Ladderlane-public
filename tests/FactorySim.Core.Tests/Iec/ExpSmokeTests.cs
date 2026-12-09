using System.Text;
using FactorySim.Core.Iec;
using FactorySim.Core.V23;

namespace FactorySim.Core.Tests.Iec;

/// <summary>
/// Plan 56: the proof that the runtime also serves track B. The five synthetic <c>.exp</c> files go through the container, the
/// ST parser and the binder without an exception, and what the built-in PLC cannot do is reported on the right file line.
/// </summary>
public class ExpSmokeTests
{
    private static readonly string TestData = Path.Combine(FindRepoRoot(), "testdata", "v23-exp");

    public static IEnumerable<object[]> Files() =>
        new[] { "01_st_basis.exp", "02_timers_tellers.exp", "03_fb_types.exp", "04_sorteerscene.exp", "05_niet_ondersteund.exp" }
            .Select(f => new object[] { f });

    private static string FindRepoRoot()
    {
        string? dir = AppContext.BaseDirectory;
        while (dir is not null && !File.Exists(Path.Combine(dir, "FactorySim.sln")))
        {
            dir = Path.GetDirectoryName(dir);
        }

        return dir ?? throw new InvalidOperationException("repo root not found");
    }

    private sealed record Outcome(List<IecDiagnostic> Messages, int Programs);

    /// <summary>Parses and binds every POU and variable list of a file; the messages carry their file line.</summary>
    private static Outcome Run(string fileName)
    {
        string text = File.ReadAllText(Path.Combine(TestData, fileName), Encoding.Latin1);
        ExpContainer container = ExpContainer.Parse(text);
        var messages = new List<IecDiagnostic>();

        var externals = new List<ExternalSymbol>();
        foreach (ExpObject list in container.Objects.Where(o => o.Kind == ExpObjectKind.GlobalVariableList))
        {
            StParseResult<IReadOnlyList<VariableBlock>> blocks = StParser.ParseDeclarations(list.Declaration, list.Name);
            messages.AddRange(ExpLocations.Locate(blocks.Diagnostics, list, IecPart.Declaration, fileName));
            var globalMessages = new List<IecDiagnostic>();
            externals.AddRange(ExternalSymbol.FromBlocks(string.Empty, blocks.Value, globalMessages));
            messages.AddRange(ExpLocations.Locate(globalMessages, list, IecPart.Declaration, fileName));
        }

        int programs = 0;
        int boundAll = 0;
        foreach (ExpObject pou in container.Objects.Where(o => o.Kind is ExpObjectKind.Program or ExpObjectKind.FunctionBlock or ExpObjectKind.Function))
        {
            StParseResult<IReadOnlyList<VariableBlock>> declarations = StParser.ParseDeclarations(pou.Declaration, pou.Name);
            StParseResult<IReadOnlyList<Statement>> body = pou.BodyKind == ExpBodyKind.Text
                ? StParser.ParseBody(pou.Body, pou.Name)
                : new StParseResult<IReadOnlyList<Statement>>(Array.Empty<Statement>(), Array.Empty<IecDiagnostic>());
            messages.AddRange(ExpLocations.Locate(declarations.Diagnostics, pou, IecPart.Declaration, fileName));
            messages.AddRange(ExpLocations.Locate(body.Diagnostics, pou, IecPart.Body, fileName));

            // Until C3 the binder treats every POU as a program: a function block gets the messages of a program.
            BindResult bound = IecBinder.BindPou(pou.Name, declarations.Value, body.Value, externals);
            IReadOnlyList<IecDiagnostic> declarationMessages = bound.Diagnostics.Where(d => d.Origin.Part == IecPart.Declaration).ToList();
            IReadOnlyList<IecDiagnostic> bodyMessages = bound.Diagnostics.Where(d => d.Origin.Part == IecPart.Body).ToList();
            messages.AddRange(ExpLocations.Locate(declarationMessages, pou, IecPart.Declaration, fileName));
            messages.AddRange(ExpLocations.Locate(bodyMessages, pou, IecPart.Body, fileName));
            programs += pou.Kind == ExpObjectKind.Program ? bound.Programs.Count : 0;
            boundAll += bound.Programs.Count;
        }

        Assert.True(boundAll >= 1);
        return new Outcome(messages, programs);
    }

    [Theory]
    [MemberData(nameof(Files))]
    public void A_synthetic_export_goes_through_container_parser_and_binder_without_an_exception(string fileName)
    {
        Outcome outcome = Run(fileName);
        Assert.All(outcome.Messages, m => Assert.True(m.Origin.FileLine is >= 1, m.Code + " has no file line"));
        Assert.All(outcome.Messages, m => Assert.Equal(fileName, m.Origin.File));
        Assert.True(outcome.Programs >= 1);
    }

    [Fact]
    public void The_basic_export_binds_without_an_error()
    {
        Outcome outcome = Run("01_st_basis.exp");
        Assert.DoesNotContain(outcome.Messages, m => m.Severity == IecSeverity.Error && m.Code != IecCodes.AddressNotUsed);
    }

    [Theory]
    [InlineData("01_st_basis.exp")]
    [InlineData("02_timers_tellers.exp")]
    [InlineData("04_sorteerscene.exp")]
    public void The_plain_exports_have_no_syntax_error(string fileName)
    {
        Outcome outcome = Run(fileName);
        Assert.DoesNotContain(outcome.Messages, m => m.Code.StartsWith('S'));
    }

    [Theory]
    [InlineData("02_timers_tellers.exp")]
    [InlineData("04_sorteerscene.exp")]
    public void A_program_with_standard_blocks_does_not_say_they_come_in_a_later_version(string fileName)
    {
        // Plan 79: the standard blocks are built in. A program that uses them gets no message about them.
        Outcome outcome = Run(fileName);
        Assert.DoesNotContain(outcome.Messages, m => m.Code == IecCodes.StandardBlockLater);
        Assert.DoesNotContain(outcome.Messages, m => m.Code is IecCodes.StandardBlockName or IecCodes.BlockNeedsInstance);
    }

    private static bool Has(Outcome outcome, string code, int fileLine, IecPart part) =>
        outcome.Messages.Any(m => m.Code == code && m.Origin.FileLine == fileLine && m.Origin.Part == part && m.Origin.Pou == "PLC_PRG");

    [Fact]
    public void The_report_of_the_unsupported_export_names_rows_2_to_5_on_the_right_lines()
    {
        Outcome outcome = Run("05_niet_ondersteund.exp");

        // row 2: POINTER TO in the declaration, ADR and ^ in the body
        Assert.True(Has(outcome, IecCodes.NotPlanned, 25, IecPart.Declaration), "POINTER TO on line 25");
        Assert.True(Has(outcome, IecCodes.NotPlanned, 42, IecPart.Body), "ADR on line 42");
        Assert.True(Has(outcome, IecCodes.NotPlanned, 43, IecPart.Body), "^ on line 43");

        // row 3: SIZEOF
        Assert.True(Has(outcome, IecCodes.NotPlanned, 46, IecPart.Body), "SIZEOF on line 46");

        // row 4: bit access on a word is supported since plan 78: no message on that line any more
        Assert.False(outcome.Messages.Any(m => m.Origin.FileLine == 47 && m.Origin.Part == IecPart.Body && m.Origin.Pou == "PLC_PRG" && m.Severity == IecSeverity.Error), "wTeller.0 on line 47");

        // row 5: VAR RETAIN is only a warning
        IecDiagnostic retain = Assert.Single(outcome.Messages, m => m.Code == IecCodes.RetainIgnored && m.Origin.Pou == "PLC_PRG");
        Assert.Equal(28, retain.Origin.FileLine);
        Assert.Equal(IecSeverity.Warning, retain.Severity);
    }

    [Fact]
    public void The_library_block_and_the_unreachable_block_do_not_cause_follow_on_errors()
    {
        Outcome outcome = Run("05_niet_ondersteund.exp");

        // row 1 (library without source) is the import of track B; here the type is just unknown, once, on line 24
        Assert.Single(outcome.Messages, m => m.Code == IecCodes.UnknownType && m.Origin.FileLine == 24);
        Assert.DoesNotContain(outcome.Messages, m => m.Code is IecCodes.UnknownName or IecCodes.UnknownNameNoSuggestion);

        // the unreachable function block (row 7) is parsed and not bound; its pointer lines are not reported as errors of PLC_PRG
        Assert.DoesNotContain(outcome.Messages, m => m.Origin.Pou == "PLC_PRG" && m.Origin.FileLine is >= 8 and <= 14);
    }

    [Fact]
    public void The_global_list_gives_the_names_the_program_uses()
    {
        Outcome outcome = Run("01_st_basis.exp");
        Assert.DoesNotContain(outcome.Messages, m => m.Code is IecCodes.UnknownName or IecCodes.UnknownNameNoSuggestion);
    }
}

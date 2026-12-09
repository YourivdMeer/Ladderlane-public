using FactorySim.Core.Iec;
using FactorySim.Core.Plc;

namespace FactorySim.Core.Tests.Iec;

/// <summary>Plan 76: a project with more POUs (a program and function blocks), checked together and kept in a file.</summary>
public class FunctionBlockProjectTests
{
    private static readonly ExternalSymbol[] Io =
    {
        new("IO", "iStart", IecType.Bool, false, null, true),
        new("IO", "oLamp", IecType.Bool),
    };

    private static PlcPou Counter() => new(
        "Counter", PlcPouKind.FunctionBlock, PlcLanguage.St,
        "VAR_INPUT\n    nStep : INT := 1;\nEND_VAR\nVAR_OUTPUT\n    nValue : INT;\nEND_VAR\nVAR\n    nTotal : INT;\nEND_VAR",
        "nTotal := nTotal + nStep;\nnValue := nTotal;");

    private static PlcPou MainProgram(string declaration, string body) => new(PlcProject.MainName, PlcPouKind.Program, PlcLanguage.St, declaration, body);

    private static PlcProject Project(params PlcPou[] pous) => PlcProject.FromPous(pous, null);

    private static PlcProject Counting() => Project(
        MainProgram("VAR\n    a : Counter;\n    nX : INT;\nEND_VAR", "a(nStep := 2);\nnX := a.nValue;\nIO.oLamp := nX > 5;"),
        Counter());

    // ---- checking the project together ----

    [Fact]
    public void A_project_with_a_program_and_a_function_block_has_no_messages_and_runs()
    {
        PlcCompileResult result = PlcCheck.Compile(Counting(), Io);
        Assert.Empty(result.Diagnostics);
        PlcProgram program = result.Program!;
        Assert.Equal("PLC_PRG", program.Name);

        for (int i = 0; i < 3; i++)
        {
            Assert.True(program.Scan().Completed);
        }

        Assert.Equal(6L, program.Get("nX"));              // three scans of two
        Assert.Equal(true, program.Get("IO.oLamp"));
    }

    [Fact]
    public void The_function_block_can_stand_before_or_after_the_program_in_the_project()
    {
        PlcPou main = MainProgram("VAR\n    a : Counter;\nEND_VAR", "a();");
        Assert.Empty(PlcCheck.Run(Project(main, Counter()), Io));
        // FromPous puts PLC_PRG first; the order of the others is theirs
        PlcProject project = Project(Counter(), main);
        Assert.Equal(PlcProject.MainName, project.Pous[0].Name);
        Assert.Empty(PlcCheck.Run(project, Io));
    }

    [Fact]
    public void A_message_in_the_function_block_has_its_own_POU_and_part_and_comes_in_the_order_of_the_project()
    {
        PlcPou main = MainProgram("VAR\n    a : Counter;\n    nX : INT;\nEND_VAR", "a(nStepp := 1);\nnX := a.nValue;");
        PlcPou block = Counter();
        block.Body = "nTotal := nTotal + nStep;\nnValue := nMissing;";

        IReadOnlyList<IecDiagnostic> messages = PlcCheck.Run(Project(main, block), Io);

        Assert.Equal(new[] { IecCodes.BlockNoSuchParameter, IecCodes.UnknownNameNoSuggestion }, messages.Select(m => m.Code));
        Assert.Equal("PLC_PRG", messages[0].Origin.Pou);
        Assert.Equal(IecPart.Body, messages[0].Origin.Part);
        Assert.Equal(1, messages[0].Origin.Line);
        Assert.Equal("Counter", messages[1].Origin.Pou);
        Assert.Equal(IecPart.Body, messages[1].Origin.Part);
        Assert.Equal(2, messages[1].Origin.Line);
        Assert.Null(PlcCheck.Compile(Project(main, block), Io).Program);
    }

    [Fact]
    public void A_function_block_with_a_syntax_error_is_not_bound_and_the_program_that_uses_it_says_nothing_about_it()
    {
        PlcPou block = Counter();
        block.Body = "nTotal := ;\nnValue := nTotal;";
        PlcProject project = Project(MainProgram("VAR\n    a : Counter;\n    nX : INT;\nEND_VAR", "a(nStep := 1);\nnX := a.nValue;\na.nStep := 3;"), block);

        IecDiagnostic message = Assert.Single(PlcCheck.Run(project, Io));
        Assert.Equal("Counter", message.Origin.Pou);
        Assert.Equal(IecPart.Body, message.Origin.Part);
        Assert.Equal(IecSeverity.Error, message.Severity);
    }

    [Fact]
    public void A_block_that_contains_itself_is_reported_in_the_project_with_the_chain()
    {
        var block = new PlcPou("Loop", PlcPouKind.FunctionBlock, PlcLanguage.St, "VAR\n    inner : Loop;\nEND_VAR", "inner();");
        PlcProject project = Project(MainProgram("VAR\n    l : Loop;\nEND_VAR", "l();"), block);

        IecDiagnostic message = Assert.Single(PlcCheck.Run(project, Io));
        Assert.Equal(IecCodes.Recursion, message.Code);
        Assert.Equal("Loop → Loop", message.Args[0]);
        Assert.Equal("Loop", message.Origin.Pou);
        Assert.Equal(IecPart.Declaration, message.Origin.Part);
    }

    [Fact]
    public void A_standard_block_in_a_project_checks_without_a_message()
    {
        // Plan 79: TON is built in.
        PlcProject project = Project(MainProgram("VAR\n    t : TON;\n    a : Counter;\nEND_VAR", "a();\nt(IN := IO.iStart, PT := T#1s);"), Counter());
        Assert.Empty(PlcCheck.Run(project, Io));
    }

    [Fact]
    public void A_project_of_programs_only_gives_the_same_messages_as_before()
    {
        var other = new PlcPou("Other", PlcPouKind.Program, PlcLanguage.St, "VAR\n    n : INT;\nEND_VAR", "n := nMissing;");
        IReadOnlyList<IecDiagnostic> messages = PlcCheck.Run(Project(MainProgram("VAR\n    bRun : BOOL;\nEND_VAR", "bRun := TRUE;"), other), Io);
        IecDiagnostic message = Assert.Single(messages);
        Assert.Equal("Other", message.Origin.Pou);
    }

    // ---- the project in a file ----

    [Fact]
    public void A_project_with_function_blocks_goes_to_a_file_and_back()
    {
        PlcProject project = Counting();

        string json = PlcProjectFile.ToJson(project);
        PlcProject back = PlcProjectFile.FromJson(json);

        Assert.Equal(new[] { "PLC_PRG", "Counter" }, back.Pous.Select(p => p.Name));
        Assert.Equal(new[] { PlcPouKind.Program, PlcPouKind.FunctionBlock }, back.Pous.Select(p => p.Kind));
        PlcPou block = back.Pous[1];
        Assert.Equal(project.Pous[1].Declaration, block.Declaration);
        Assert.Equal(project.Pous[1].Body, block.Body);
        Assert.Contains("\"kind\": \"functionBlock\"", json);
        Assert.Equal(json, PlcProjectFile.ToJson(back));
        Assert.Empty(PlcCheck.Run(back, Io));
        Assert.True(back.HasProgram);
    }

    [Fact]
    public void A_project_with_a_function_block_is_version_2_and_one_of_programs_only_stays_version_1()
    {
        Assert.Contains("\"version\": 2", PlcProjectFile.ToJson(Counting()));
        Assert.Contains("\"version\": 1", PlcProjectFile.ToJson(new PlcProject()));
        Assert.Contains("\"version\": 1", PlcProjectFile.ToJson(Project(MainProgram("VAR\n\nEND_VAR", string.Empty), new PlcPou("Two", PlcPouKind.Program, PlcLanguage.St, "VAR\n\nEND_VAR", string.Empty))));
    }

    [Fact]
    public void A_file_of_the_earlier_version_still_loads_with_its_programs()
    {
        const string old = """
            { "format": "factorysim-plc", "version": 1, "pous": [
              { "name": "PLC_PRG", "kind": "program", "language": "st", "declaration": "VAR\n    n : INT;\nEND_VAR", "body": "n := n + 1;" } ] }
            """;

        PlcProject project = PlcProjectFile.FromJson(old);

        Assert.Equal(PlcPouKind.Program, Assert.Single(project.Pous).Kind);
        Assert.Empty(PlcCheck.Run(project, Io));
    }

    [Fact]
    public void A_version_higher_than_this_app_reads_is_refused_with_both_versions()
    {
        string text = PlcProjectFile.ToJson(Counting()).Replace("\"version\": 2", "\"version\": 5", StringComparison.Ordinal);

        PlcProjectException error = Assert.Throws<PlcProjectException>(() => PlcProjectFile.FromJson(text));

        Assert.Equal(PlcProjectFile.ReasonNewer, error.Key);
        Assert.Equal(new object?[] { 5, 4 }, error.Args);
    }

    [Fact]
    public void A_main_program_that_is_a_function_block_is_refused()
    {
        var wrong = new PlcPou(PlcProject.MainName, PlcPouKind.FunctionBlock, PlcLanguage.St, "VAR\n\nEND_VAR", string.Empty);
        string text = PlcProjectFile.ToJson(PlcProject.FromPous(new[] { wrong }, null));

        PlcProjectException error = Assert.Throws<PlcProjectException>(() => PlcProjectFile.FromJson(text));

        Assert.Equal(PlcProjectFile.ReasonNoMain, error.Key);
    }

    [Fact]
    public void A_copy_of_the_project_keeps_the_kind_of_every_POU()
    {
        PlcProject copy = Counting().Clone();
        Assert.Equal(new[] { PlcPouKind.Program, PlcPouKind.FunctionBlock }, copy.Pous.Select(p => p.Kind));
        Assert.False(copy.IsChanged);
    }
}

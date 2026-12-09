using FactorySim.Core.Iec;
using FactorySim.Core.Plc;

namespace FactorySim.Core.Tests.Iec;

/// <summary>Plan 77: a project with functions and data types, checked together and kept in a file (version 3).</summary>
public class FunctionTypeProjectTests
{
    private static readonly ExternalSymbol[] Io =
    {
        new("IO", "iStart", IecType.Bool, false, null, true),
        new("IO", "oLamp", IecType.Bool),
    };

    private static PlcPou MainProgram(string declaration, string body) => new(PlcProject.MainName, PlcPouKind.Program, PlcLanguage.St, declaration, body);

    private static PlcPou Function(string name, string returnType, string declaration, string body) =>
        new(name, PlcPouKind.Function, PlcLanguage.St, declaration, body, returnType);

    private static PlcPou DataType(string name, string text) => new(name, PlcPouKind.DataType, PlcLanguage.St, text, string.Empty);

    private static PlcProject Project(params PlcPou[] pous) => PlcProject.FromPous(pous, null);

    private static PlcPou Max2() => Function("Max2", "INT", "VAR_INPUT\n    a : INT;\n    b : INT;\nEND_VAR", "IF a > b THEN\n    Max2 := a;\nELSE\n    Max2 := b;\nEND_IF;");

    private static PlcProject Everything() => Project(
        MainProgram(
            "VAR\n    st : Pair;\n    e : Mode;\n    n : INT;\n    v : Speed;\nEND_VAR",
            "st.lo := 3;\nst.hi := Max2(st.lo, 8);\nIF st.hi > 5 THEN\n    e := Fast;\nEND_IF;\nn := Max2(a := st.hi, b := 1);\nv := n;\nIO.oLamp := e = Fast;"),
        Max2(),
        DataType("Pair", "STRUCT\n    lo : INT;\n    hi : INT := 9;\nEND_STRUCT"),
        DataType("Mode", "(Slow, Fast := 5)"),
        DataType("Speed", "INT := 100"));

    // ---- checking the project together ----

    [Fact]
    public void A_project_with_functions_and_types_has_no_messages_and_runs()
    {
        PlcCompileResult result = PlcCheck.Compile(Everything(), Io);
        Assert.Empty(result.Diagnostics);
        PlcProgram program = result.Program!;
        Assert.True(program.Scan().Completed);
        Assert.Equal(8L, program.Get("st.hi"));
        Assert.Equal(5L, program.Get("e"));                // Fast
        Assert.Equal(8L, program.Get("n"));
        Assert.Equal(8L, program.Get("v"));
        Assert.Equal(true, program.Get("IO.oLamp"));
        program.ColdStart();
        Assert.Equal(100L, program.Get("v"));              // the start value of the alias
        Assert.Equal(9L, program.Get("st.hi"));            // the start value of the field
    }

    [Fact]
    public void The_order_of_the_functions_and_types_in_the_project_does_not_matter()
    {
        PlcProject project = Project(DataType("Speed", "INT := 100"), Max2(), MainProgram("VAR\n    v : Speed;\nEND_VAR", "v := Max2(v, 3);"));
        Assert.Equal(PlcProject.MainName, project.Pous[0].Name);
        Assert.Empty(PlcCheck.Run(project, Io));
    }

    [Fact]
    public void A_message_in_a_function_or_a_type_has_its_own_POU_and_part_and_comes_in_the_order_of_the_project()
    {
        PlcPou function = Max2();
        function.Body = "Max2 := nMissing;";
        PlcPou type = DataType("Pair", "STRUCT\n    lo : Nope;\nEND_STRUCT");
        PlcProject project = Project(MainProgram("VAR\n    n : INT;\nEND_VAR", "n := Max2(1, 2, 3);"), function, type);

        IReadOnlyList<IecDiagnostic> messages = PlcCheck.Run(project, Io);

        Assert.Equal(new[] { IecCodes.WrongArgumentCount, IecCodes.UnknownNameNoSuggestion, IecCodes.UnknownType }, messages.Select(m => m.Code));
        Assert.Equal("PLC_PRG", messages[0].Origin.Pou);
        Assert.Equal("Max2", messages[1].Origin.Pou);
        Assert.Equal(IecPart.Body, messages[1].Origin.Part);
        Assert.Equal("Pair", messages[2].Origin.Pou);
        Assert.Equal(IecPart.Declaration, messages[2].Origin.Part);
        Assert.Null(PlcCheck.Compile(project, Io).Program);
    }

    [Fact]
    public void A_function_with_a_return_type_that_cannot_be_read_gets_a_message_in_that_function_and_is_not_bound()
    {
        PlcProject project = Project(MainProgram("VAR\n    n : INT;\nEND_VAR", "n := Max2(1, 2);"), Function("Max2", "INT;;", "VAR_INPUT\n    a : INT;\nEND_VAR", "Max2 := a;"));
        IReadOnlyList<IecDiagnostic> messages = PlcCheck.Run(project, Io);
        Assert.NotEmpty(messages);
        Assert.All(messages, m => Assert.Equal("Max2", m.Origin.Pou));
        Assert.Contains(messages, m => m.Code == IecCodes.UnexpectedToken);

        PlcProject empty = Project(MainProgram("VAR\n    n : INT;\nEND_VAR", "n := Max2(1);"), Function("Max2", string.Empty, "VAR_INPUT\n    a : INT;\nEND_VAR", "Max2 := a;"));
        Assert.Contains(PlcCheck.Run(empty, Io), m => m.Origin.Pou == "Max2" && m.Severity == IecSeverity.Error);
    }

    [Fact]
    public void A_data_type_with_a_syntax_error_is_known_by_its_name_and_the_program_that_uses_it_says_nothing_about_it()
    {
        PlcProject project = Project(MainProgram("VAR\n    p : Pair;\nEND_VAR", "p.lo := 1;"), DataType("Pair", "STRUCT\n    lo : INT\nEND_STRUCT"));
        IReadOnlyList<IecDiagnostic> messages = PlcCheck.Run(project, Io);
        Assert.NotEmpty(messages);
        Assert.All(messages, m => Assert.Equal("Pair", m.Origin.Pou));
    }

    [Fact]
    public void The_name_of_a_data_type_is_its_name_in_the_project_and_a_name_twice_or_a_built_in_name_is_reported()
    {
        // a project has one name for every POU of any kind, not case-sensitive (see PlcProject.FromPous)
        Assert.Throws<ArgumentException>(() => Project(MainProgram("VAR\n\nEND_VAR", string.Empty), DataType("Mode", "(Slow, Fast)"), Function("mode", "INT", string.Empty, string.Empty)));
        PlcProject reserved = Project(MainProgram("VAR\n    n : INT;\nEND_VAR", "n := 1;"), DataType("Word", "(Slow, Fast)"));
        Assert.Contains(IecCodes.TypeNameReserved, PlcCheck.Run(reserved, Io).Select(m => m.Code));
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
    public void A_project_with_functions_and_types_goes_to_a_file_and_back_unchanged()
    {
        PlcProject project = Everything();

        string json = PlcProjectFile.ToJson(project);
        PlcProject back = PlcProjectFile.FromJson(json);

        Assert.Equal(new[] { "PLC_PRG", "Max2", "Pair", "Mode", "Speed" }, back.Pous.Select(p => p.Name));
        Assert.Equal(
            new[] { PlcPouKind.Program, PlcPouKind.Function, PlcPouKind.DataType, PlcPouKind.DataType, PlcPouKind.DataType }, back.Pous.Select(p => p.Kind));
        Assert.Equal("INT", back.Pous[1].ReturnType);
        Assert.Equal(string.Empty, back.Pous[0].ReturnType);
        for (int i = 0; i < project.Pous.Count; i++)
        {
            Assert.Equal(project.Pous[i].Declaration, back.Pous[i].Declaration);
            Assert.Equal(project.Pous[i].Body, back.Pous[i].Body);
        }

        Assert.Contains("\"kind\": \"function\"", json);
        Assert.Contains("\"kind\": \"dataType\"", json);
        Assert.Contains("\"returnType\": \"INT\"", json);
        Assert.Equal(json, PlcProjectFile.ToJson(back));
        Assert.Empty(PlcCheck.Run(back, Io));
        Assert.True(back.HasProgram);
    }

    [Fact]
    public void A_project_with_a_function_or_a_type_is_version_3_a_block_makes_it_2_and_programs_only_stay_version_1()
    {
        Assert.Contains("\"version\": 3", PlcProjectFile.ToJson(Everything()));
        Assert.Contains("\"version\": 3", PlcProjectFile.ToJson(Project(MainProgram("VAR\n\nEND_VAR", string.Empty), DataType("Speed", "INT"))));
        Assert.Contains("\"version\": 3", PlcProjectFile.ToJson(Project(MainProgram("VAR\n\nEND_VAR", string.Empty), Max2())));
        var block = new PlcPou("Counter", PlcPouKind.FunctionBlock, PlcLanguage.St, "VAR\n    n : INT;\nEND_VAR", "n := n + 1;");
        Assert.Contains("\"version\": 2", PlcProjectFile.ToJson(Project(MainProgram("VAR\n\nEND_VAR", string.Empty), block)));
        Assert.Contains("\"version\": 1", PlcProjectFile.ToJson(new PlcProject()));
    }

    [Fact]
    public void A_project_without_functions_and_types_is_written_exactly_as_before()
    {
        const string expected =
            "{\n"
            + "  \"format\": \"factorysim-plc\",\n"
            + "  \"version\": 1,\n"
            + "  \"pous\": [\n"
            + "    {\n"
            + "      \"name\": \"PLC_PRG\",\n"
            + "      \"kind\": \"program\",\n"
            + "      \"language\": \"st\",\n"
            + "      \"declaration\": \"VAR\\n\\nEND_VAR\",\n"
            + "      \"body\": \"\"\n"
            + "    }\n"
            + "  ]\n"
            + "}\n";
        Assert.Equal(expected, PlcProjectFile.ToJson(new PlcProject()).Replace("\r\n", "\n", StringComparison.Ordinal));      // the line end is that of the system

        var block = new PlcPou("Counter", PlcPouKind.FunctionBlock, PlcLanguage.St, "VAR\n    n : INT;\nEND_VAR", "n := n + 1;");
        string withBlock = PlcProjectFile.ToJson(Project(MainProgram("VAR\n\nEND_VAR", string.Empty), block));
        Assert.DoesNotContain("returnType", withBlock, StringComparison.Ordinal);
        Assert.Contains("\"version\": 2", withBlock);
    }

    [Fact]
    public void Files_of_the_earlier_versions_still_load()
    {
        const string versionOne = """
            { "format": "factorysim-plc", "version": 1, "pous": [
              { "name": "PLC_PRG", "kind": "program", "language": "st", "declaration": "VAR\n    n : INT;\nEND_VAR", "body": "n := n + 1;" } ] }
            """;
        PlcProject one = PlcProjectFile.FromJson(versionOne);
        PlcPou only = Assert.Single(one.Pous);
        Assert.Equal(PlcPouKind.Program, only.Kind);
        Assert.Equal(string.Empty, only.ReturnType);
        Assert.Empty(PlcCheck.Run(one, Io));

        const string versionTwo = """
            { "format": "factorysim-plc", "version": 2, "pous": [
              { "name": "PLC_PRG", "kind": "program", "language": "st", "declaration": "VAR\n    c : Counter;\nEND_VAR", "body": "c();" },
              { "name": "Counter", "kind": "functionBlock", "language": "st", "declaration": "VAR\n    n : INT;\nEND_VAR", "body": "n := n + 1;" } ] }
            """;
        PlcProject two = PlcProjectFile.FromJson(versionTwo);
        Assert.Equal(2, two.Pous.Count);
        Assert.Empty(PlcCheck.Run(two, Io));
    }

    [Fact]
    public void A_file_made_by_hand_with_a_function_and_a_type_is_read_and_checked()
    {
        const string text = """
            { "format": "factorysim-plc", "version": 3, "pous": [
              { "name": "PLC_PRG", "kind": "program", "language": "st", "declaration": "VAR\n    m : Mode;\n    n : INT;\nEND_VAR", "body": "m := Fast;\nn := Twice(4);" },
              { "name": "Twice", "kind": "function", "language": "st", "returnType": "INT", "declaration": "VAR_INPUT\n    x : INT;\nEND_VAR", "body": "Twice := x * 2;" },
              { "name": "Mode", "kind": "dataType", "language": "st", "declaration": "(Slow, Fast)", "body": "" } ] }
            """;
        PlcProject project = PlcProjectFile.FromJson(text);
        PlcCompileResult result = PlcCheck.Compile(project, Io);
        Assert.Empty(result.Diagnostics);
        Assert.True(result.Program!.Scan().Completed);
        Assert.Equal(8L, result.Program.Get("n"));
        Assert.Equal(1L, result.Program.Get("m"));
    }

    [Fact]
    public void A_version_higher_than_this_app_reads_is_refused_with_both_versions()
    {
        string text = PlcProjectFile.ToJson(Everything()).Replace("\"version\": 3", "\"version\": 5", StringComparison.Ordinal);

        PlcProjectException error = Assert.Throws<PlcProjectException>(() => PlcProjectFile.FromJson(text));

        Assert.Equal(PlcProjectFile.ReasonNewer, error.Key);
        Assert.Equal(new object?[] { 5, 4 }, error.Args);
    }

    [Fact]
    public void A_main_program_that_is_a_function_or_a_type_is_refused()
    {
        foreach (PlcPouKind kind in new[] { PlcPouKind.Function, PlcPouKind.DataType })
        {
            var wrong = new PlcPou(PlcProject.MainName, kind, PlcLanguage.St, "VAR\n\nEND_VAR", string.Empty, kind == PlcPouKind.Function ? "INT" : string.Empty);
            string text = PlcProjectFile.ToJson(PlcProject.FromPous(new[] { wrong }, null));
            PlcProjectException error = Assert.Throws<PlcProjectException>(() => PlcProjectFile.FromJson(text));
            Assert.Equal(PlcProjectFile.ReasonNoMain, error.Key);
        }
    }

    [Fact]
    public void A_copy_of_the_project_keeps_the_kind_and_the_return_type_of_every_POU()
    {
        PlcProject copy = Everything().Clone();
        Assert.Equal(Everything().Pous.Select(p => p.Kind), copy.Pous.Select(p => p.Kind));
        Assert.Equal("INT", copy.Pous[1].ReturnType);
        Assert.False(copy.IsChanged);
    }

    [Fact]
    public void Changing_the_return_type_marks_the_project_as_changed()
    {
        PlcProject project = Everything();
        project.MarkSaved();
        project.Pous[1].ReturnType = "DINT";
        Assert.True(project.IsChanged);
        Assert.Equal("DINT", project.Pous[1].ReturnType);
    }

    [Fact]
    public void The_uses_of_an_I_O_variable_are_found_in_functions_and_types_like_in_any_POU()
    {
        PlcProject project = Project(
            MainProgram("VAR\n    n : INT;\nEND_VAR", "n := Twice(4);"),
            Function("Twice", "BOOL", "VAR_INPUT\n    x : INT;\nEND_VAR", "Twice := IO.iStart;"));
        var variable = new FactorySim.Core.Scenes.IoVariable(
            "IO", "iStart", "BOOL", true, new FactorySim.Core.Scenes.IoPoint(
                new FactorySim.Core.Tags.TagMapEntry("Start", FactorySim.Core.Tags.TagDirection.Sensor, FactorySim.Core.Tags.ModbusArea.Coil, 0, "%IX0.0", "IO.iStart"),
                null, string.Empty, string.Empty, null),
            null);
        IoUse use = Assert.Single(IoChanges.UsesOf(project, variable));
        Assert.Equal("Twice", use.Pou);
        Assert.Equal(IecPart.Body, use.Part);
    }
}

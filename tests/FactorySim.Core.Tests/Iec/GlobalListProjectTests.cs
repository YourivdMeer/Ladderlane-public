using FactorySim.Core.Iec;
using FactorySim.Core.Plc;

namespace FactorySim.Core.Tests.Iec;

/// <summary>
/// Plan 78: the lists of global variables in a project and in its file. A project with a list is written as version 4; a project without one is written exactly as before,
/// also when the default list <c>Globaal</c> is there and still empty. The files of versions 1, 2 and 3 load as they did.
/// </summary>
public class GlobalListProjectTests
{
    private static readonly ExternalSymbol[] Io =
    {
        new("IO", "iStart", IecType.Bool, false, null, true),
        new("IO", "oLamp", IecType.Bool),
    };

    private const string Variables = "VAR_GLOBAL\n    nCount : INT := 5;\n    aTab : ARRAY [1..3] OF INT := [10, 20, 30];\nEND_VAR";

    private static PlcPou MainProgram(string declaration = "VAR\n    n : INT;\nEND_VAR", string body = "Globaal.nCount := Globaal.nCount + 1;\nn := aTab[3] + nCount;") =>
        new(PlcProject.MainName, PlcPouKind.Program, PlcLanguage.St, declaration, body);

    private static PlcPou List(string name, string declaration) => new(name, PlcPouKind.GlobalList, PlcLanguage.St, declaration, string.Empty);

    private static PlcPou Block() => new("Tick", PlcPouKind.FunctionBlock, PlcLanguage.St, "VAR\n    n : INT;\nEND_VAR", "n := n + 1;");

    private static PlcPou Twice() => new("Twice", PlcPouKind.Function, PlcLanguage.St, "VAR_INPUT\n    x : INT;\nEND_VAR", "Twice := x * 2;", "INT");

    private static PlcProject WithList() => PlcProject.FromPous(new[] { MainProgram(), List("Globaal", Variables) }, null);

    private static string Json(params PlcPou[] pous) => PlcProjectFile.ToJson(PlcProject.FromPous(pous, null));

    // ---- the file ----

    [Fact]
    public void A_project_with_a_list_is_written_as_version_4_and_reads_back_the_same_and_runs()
    {
        PlcProject project = WithList();

        string json = PlcProjectFile.ToJson(project);

        Assert.Contains("\"version\": 4", json, StringComparison.Ordinal);
        Assert.Contains("\"kind\": \"globalList\"", json, StringComparison.Ordinal);
        PlcProject back = PlcProjectFile.FromJson(json);
        Assert.Equal(project.Pous.Select(p => (p.Name, p.Kind, p.Declaration, p.Body)), back.Pous.Select(p => (p.Name, p.Kind, p.Declaration, p.Body)));
        Assert.Equal(json, PlcProjectFile.ToJson(back));
        PlcCompileResult compiled = PlcCheck.Compile(back, Io);
        Assert.Empty(compiled.Diagnostics);
        Assert.True(compiled.Program!.Scan().Completed);
        Assert.Equal(36L, compiled.Program.Get("n"));                      // 30 + 6
        Assert.Equal(PlcProjectFile.VersionWithGlobalLists, PlcProjectFile.MaxVersion);
    }

    [Fact]
    public void A_project_gets_the_lowest_version_that_holds_everything_in_it()
    {
        Assert.Contains("\"version\": 1", Json(MainProgram()), StringComparison.Ordinal);
        Assert.Contains("\"version\": 2", Json(MainProgram(), Block()), StringComparison.Ordinal);
        Assert.Contains("\"version\": 3", Json(MainProgram(), Block(), Twice()), StringComparison.Ordinal);
        Assert.Contains("\"version\": 4", Json(MainProgram(), List("Globaal", Variables)), StringComparison.Ordinal);
        Assert.Contains("\"version\": 4", Json(MainProgram(), Block(), Twice(), List("Globaal", Variables)), StringComparison.Ordinal);
    }

    [Fact]
    public void A_project_without_variables_of_its_own_is_written_exactly_as_before_also_with_the_empty_default_list_in_memory()
    {
        PlcProject[] plain =
        {
            PlcProject.FromPous(new[] { MainProgram() }, null),
            PlcProject.FromPous(new[] { MainProgram(), Block() }, null),
            PlcProject.FromPous(new[] { MainProgram(), Block(), Twice() }, null),
        };
        foreach (PlcProject project in plain)
        {
            string before = PlcProjectFile.ToJson(project);
            Assert.NotNull(project.EnsureDefaultGlobalList());
            Assert.Contains(project.Pous, p => p.Kind == PlcPouKind.GlobalList);

            Assert.Equal(before, PlcProjectFile.ToJson(project));
            Assert.DoesNotContain("globalList", before, StringComparison.Ordinal);
        }

        // The same for the text of an empty list the way the window would hold it, and a list that was emptied again.
        PlcProject emptied = PlcProject.FromPous(new[] { MainProgram(), List("Globaal", "VAR_GLOBAL\nEND_VAR") }, null);
        Assert.Equal(Json(MainProgram()), PlcProjectFile.ToJson(emptied));
        var untouched = new PlcPou(PlcProject.MainName, PlcPouKind.Program, PlcLanguage.St, PlcProject.DefaultDeclaration, string.Empty);
        Assert.False(PlcProject.FromPous(new[] { untouched, List("Globaal", "VAR_GLOBAL\nEND_VAR") }, null).HasProgram);
    }

    [Fact]
    public void The_files_of_the_earlier_versions_still_load()
    {
        const string v1 = """{ "format": "factorysim-plc", "version": 1, "pous": [ { "name": "PLC_PRG", "kind": "program", "language": "st", "declaration": "VAR\nEND_VAR", "body": "" } ] }""";
        const string v2 = """
            { "format": "factorysim-plc", "version": 2, "pous": [
              { "name": "PLC_PRG", "kind": "program", "language": "st", "declaration": "VAR\n  t : Tick;\nEND_VAR", "body": "t();" },
              { "name": "Tick", "kind": "functionBlock", "language": "st", "declaration": "VAR\n  n : INT;\nEND_VAR", "body": "n := n + 1;" } ] }
            """;
        const string v3 = """
            { "format": "factorysim-plc", "version": 3, "pous": [
              { "name": "PLC_PRG", "kind": "program", "language": "st", "declaration": "VAR\n  n : INT;\nEND_VAR", "body": "n := Twice(4);" },
              { "name": "Twice", "kind": "function", "language": "st", "declaration": "VAR_INPUT\n  x : INT;\nEND_VAR", "body": "Twice := x * 2;", "returnType": "INT" } ] }
            """;

        Assert.Single(PlcProjectFile.FromJson(v1).Pous);
        Assert.Equal(2, PlcProjectFile.FromJson(v2).Pous.Count);
        PlcProject three = PlcProjectFile.FromJson(v3);
        PlcCompileResult compiled = PlcCheck.Compile(three, Io);
        Assert.Empty(compiled.Diagnostics);
        compiled.Program!.Scan();
        Assert.Equal(8L, compiled.Program.Get("n"));
    }

    [Fact]
    public void A_file_made_by_hand_with_a_list_and_an_array_loads_checks_and_runs()
    {
        const string text = """
            { "format": "factorysim-plc", "version": 4, "pous": [
              { "name": "PLC_PRG", "kind": "program", "language": "st", "declaration": "VAR\n  a : ARRAY [0..2] OF INT := [1, 2, 3];\n  n : INT;\nEND_VAR", "body": "n := a[2] + Motor.nSpeed;\nMotor.aSteps[1] := n;" },
              { "name": "Motor", "kind": "globalList", "language": "st", "declaration": "VAR_GLOBAL\n  nSpeed : INT := 40;\n  aSteps : ARRAY [0..1] OF INT;\nEND_VAR", "body": "" } ] }
            """;

        PlcProject project = PlcProjectFile.FromJson(text);
        PlcCompileResult compiled = PlcCheck.Compile(project, Io);

        Assert.Empty(compiled.Diagnostics);
        Assert.True(compiled.Program!.Scan().Completed);
        Assert.Equal(43L, compiled.Program.Get("n"));
        Assert.Equal(43L, compiled.Program.Get("Motor.aSteps[1]"));
        Assert.Equal(PlcPouKind.GlobalList, project.Pous.Single(p => p.Name == "Motor").Kind);
    }

    // ---- the default list ----

    [Fact]
    public void The_default_list_is_made_on_request_and_is_no_program_until_it_has_a_variable()
    {
        var project = new PlcProject();
        string fresh = PlcProjectFile.ToJson(project);
        Assert.DoesNotContain(project.Pous, p => p.Kind == PlcPouKind.GlobalList);        // a new project does not hold it yet

        PlcPou list = project.EnsureDefaultGlobalList()!;

        Assert.Equal("Globaal", list.Name);
        Assert.Equal(PlcPouKind.GlobalList, list.Kind);
        Assert.Same(list, project.EnsureDefaultGlobalList());
        Assert.Equal(2, project.Pous.Count);
        Assert.False(project.HasProgram);
        Assert.False(project.IsChanged);
        Assert.Equal(fresh, PlcProjectFile.ToJson(project));

        list.Declaration = "VAR_GLOBAL\n    nA : INT;\nEND_VAR";

        Assert.True(project.IsChanged);
        Assert.True(project.HasProgram);
        Assert.Contains("\"version\": 4", PlcProjectFile.ToJson(project), StringComparison.Ordinal);
    }

    [Fact]
    public void The_default_list_is_the_first_list_the_project_has_and_gives_way_to_a_unit_with_its_name()
    {
        PlcProject withMotor = PlcProject.FromPous(new[] { MainProgram(), List("Motor", Variables) }, null);
        Assert.Equal("Motor", withMotor.EnsureDefaultGlobalList()!.Name);
        Assert.Equal(2, withMotor.Pous.Count);

        var taken = new PlcPou("Globaal", PlcPouKind.FunctionBlock, PlcLanguage.St, "VAR\nEND_VAR", string.Empty);
        PlcProject blocked = PlcProject.FromPous(new[] { MainProgram(), taken }, null);
        Assert.Null(blocked.EnsureDefaultGlobalList());
        Assert.Equal(2, blocked.Pous.Count);
    }

    [Fact]
    public void A_copy_of_a_project_keeps_its_lists()
    {
        PlcProject copy = WithList().Clone();
        Assert.Equal(PlcPouKind.GlobalList, copy.Pous.Single(p => p.Name == "Globaal").Kind);
        Assert.Equal(Variables, copy.Pous.Single(p => p.Name == "Globaal").Declaration);
        Assert.True(copy.HasProgram);
    }

    [Fact]
    public void Saving_with_the_scene_writes_no_program_file_for_an_empty_default_list_and_one_for_a_list_with_a_variable()
    {
        string folder = Path.Combine(Path.GetTempPath(), "fs-plan78-" + Guid.NewGuid().ToString("N"));
        try
        {
            var project = new PlcProject();
            project.EnsureDefaultGlobalList();
            string scene = Path.Combine(folder, "a.fsscene.json");

            Assert.False(PlcProjectFile.SaveWithScene(scene, "{}", project));
            Assert.False(File.Exists(PlcProjectFile.PathFor(scene)));

            project.EnsureDefaultGlobalList()!.Declaration = Variables;
            Assert.True(PlcProjectFile.SaveWithScene(scene, "{}", project));
            Assert.Contains("\"version\": 4", File.ReadAllText(PlcProjectFile.PathFor(scene)), StringComparison.Ordinal);
        }
        finally
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, true);
            }
        }
    }
}

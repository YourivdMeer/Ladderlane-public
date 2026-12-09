using System.Text.Json;
using FactorySim.Core.Localization;
using FactorySim.Core.Plc;
using FactorySim.Core.Scenes;
using FactorySim.Core.Tags;
using Xunit;

namespace FactorySim.Core.Tests.Iec;

/// <summary>Plan 68: the program of the built-in PLC as a file next to the scene (<c>factorysim-plc</c>, version 1).</summary>
public class PlcProjectFileTests : IDisposable
{
    private static readonly AssetCatalog Catalog =
        AssetCatalog.FromJson(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "catalog.json")));

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "factorysim_plcfile_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    private static PlcProject Typed()
    {
        var project = new PlcProject();
        project.Main.Declaration = "VAR\n    nCount : INT;\nEND_VAR";
        project.Main.Body = "nCount := nCount + 1;\n(* één regel commentaar met é en \"aanhalingstekens\" *)\n";
        return project;
    }

    private static IReadOnlyList<IoVariable> MvpIo(out Scene scene)
    {
        scene = Scene.FromJson(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "mvp_sorting.fsscene.json")));
        return IoVariables.Build(IoList.Build(scene, Catalog, SceneTags.Build(scene, Catalog)));
    }

    private string SceneFile(string name = "lijn.fsscene.json") => Path.Combine(_folder, name);

    // ---------------------------------------------------------------- the format

    [Fact]
    public void A_project_goes_to_JSON_and_back_with_the_same_texts()
    {
        PlcProject project = Typed();

        PlcProject back = PlcProjectFile.FromJson(PlcProjectFile.ToJson(project));

        PlcPou pou = Assert.Single(back.Pous);
        Assert.Equal("PLC_PRG", pou.Name);
        Assert.Equal(PlcPouKind.Program, pou.Kind);
        Assert.Equal(PlcLanguage.St, pou.Language);
        Assert.Equal(project.Main.Declaration, pou.Declaration);
        Assert.Equal(project.Main.Body, pou.Body);
        Assert.Same(back.Main, pou);
        Assert.False(back.IsChanged);
        Assert.Null(back.LoadedIo);
    }

    [Fact]
    public void The_file_names_its_format_and_version()
    {
        using JsonDocument document = JsonDocument.Parse(PlcProjectFile.ToJson(Typed()));
        JsonElement root = document.RootElement;

        Assert.Equal("factorysim-plc", root.GetProperty("format").GetString());
        Assert.Equal(1, root.GetProperty("version").GetInt32());
        Assert.Equal("PLC_PRG", root.GetProperty("pous")[0].GetProperty("name").GetString());
        Assert.False(root.TryGetProperty("io", out _));            // nothing was loaded: no I/O in the file
    }

    [Fact]
    public void Writing_the_read_file_again_gives_the_same_text()
    {
        string first = PlcProjectFile.ToJson(Typed());

        Assert.Equal(first, PlcProjectFile.ToJson(PlcProjectFile.FromJson(first)));
    }

    [Fact]
    public void The_loaded_IO_goes_back_and_forth_without_loss()
    {
        IReadOnlyList<IoVariable> io = MvpIo(out _);
        PlcProject project = Typed();
        project.LoadedIo = io;

        PlcProject back = PlcProjectFile.FromJson(PlcProjectFile.ToJson(project));

        Assert.NotNull(back.LoadedIo);
        Assert.Equal(io.Count, back.LoadedIo!.Count);
        for (int i = 0; i < io.Count; i++)
        {
            Assert.Equal(io[i], back.LoadedIo[i]);                   // records: equal by value, tag entry and all
        }

        Assert.True(IoVariables.Diff(io, back.LoadedIo).IsEmpty);
    }

    [Fact]
    public void A_file_that_is_not_a_program_is_refused_with_a_clear_message()
    {
        PlcProjectException notJson = Assert.Throws<PlcProjectException>(() => PlcProjectFile.FromJson("{ not json"));
        Assert.Equal(PlcProjectFile.ReasonNotJson, notJson.Key);
        Assert.Contains("JSON", notJson.Message);

        PlcProjectException scene = Assert.Throws<PlcProjectException>(() =>
            PlcProjectFile.FromJson(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "mvp_sorting.fsscene.json"))));
        Assert.Equal(PlcProjectFile.ReasonNotProgram, scene.Key);
        Assert.Contains("program", scene.Message, StringComparison.OrdinalIgnoreCase);

        Assert.Equal(PlcProjectFile.ReasonNotProgram, Assert.Throws<PlcProjectException>(() => PlcProjectFile.FromJson("null")).Key);
        Assert.Equal(PlcProjectFile.ReasonNotJson, Assert.Throws<PlcProjectException>(() => PlcProjectFile.FromJson("[]")).Key);
        Assert.Equal(PlcProjectFile.ReasonNotJson, Assert.Throws<PlcProjectException>(() => PlcProjectFile.FromJson(string.Empty)).Key);
    }

    [Fact]
    public void A_newer_version_is_refused_and_the_message_names_both_versions()
    {
        string text = PlcProjectFile.ToJson(Typed()).Replace("\"version\": 1", "\"version\": 5", StringComparison.Ordinal);

        PlcProjectException error = Assert.Throws<PlcProjectException>(() => PlcProjectFile.FromJson(text));

        Assert.Equal(PlcProjectFile.ReasonNewer, error.Key);
        Assert.Equal(new object?[] { 5, 4 }, error.Args);              // the file's version and the highest version this app reads (4 since plan 78)
        Assert.Contains("newer", error.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void A_file_without_PLC_PRG_or_with_a_repeated_name_is_refused()
    {
        string none = PlcProjectFile.ToJson(Typed()).Replace("\"PLC_PRG\"", "\"Other\"", StringComparison.Ordinal);
        PlcProjectException missing = Assert.Throws<PlcProjectException>(() => PlcProjectFile.FromJson(none));
        Assert.Equal(PlcProjectFile.ReasonNoMain, missing.Key);
        Assert.Equal(new object?[] { "PLC_PRG" }, missing.Args);

        const string twice = """
            { "format": "factorysim-plc", "version": 1, "pous": [
              { "name": "PLC_PRG", "kind": "program", "language": "st", "declaration": "", "body": "" },
              { "name": "plc_prg", "kind": "program", "language": "st", "declaration": "", "body": "" } ] }
            """;
        Assert.Equal(PlcProjectFile.ReasonDuplicate, Assert.Throws<PlcProjectException>(() => PlcProjectFile.FromJson(twice)).Key);

        const string empty = """{ "format": "factorysim-plc", "version": 1, "pous": [] }""";
        Assert.Equal(PlcProjectFile.ReasonNoMain, Assert.Throws<PlcProjectException>(() => PlcProjectFile.FromJson(empty)).Key);
    }

    [Fact]
    public void PLC_PRG_comes_first_whatever_the_order_in_the_file()
    {
        const string text = """
            { "format": "factorysim-plc", "version": 1, "pous": [
              { "name": "Helper", "kind": "program", "language": "st", "declaration": "a", "body": "b" },
              { "name": "PLC_PRG", "kind": "program", "language": "st", "declaration": "c", "body": "d" } ] }
            """;

        PlcProject project = PlcProjectFile.FromJson(text);

        Assert.Equal("PLC_PRG", project.Main.Name);
        Assert.Equal("c", project.Main.Declaration);
        Assert.Equal(new[] { "PLC_PRG", "Helper" }, project.Pous.Select(p => p.Name).ToArray());
        Assert.False(project.IsChanged);
    }

    [Fact]
    public void Every_reason_has_a_text_in_every_language_with_the_placeholders_of_its_arguments()
    {
        IReadOnlyList<LanguageFile> languages = LanguageFile.LoadFolder(Path.Combine(AppContext.BaseDirectory, "lang"));
        Assert.NotEmpty(languages);
        foreach (LanguageFile language in languages)
        {
            foreach (string key in PlcProjectFile.ReasonKeys)
            {
                Assert.True(language.Texts.ContainsKey(key), $"{language.Code}: no text for {key}");
            }
        }

        // The keys that the reader really throws are all in the list, and a message with arguments has the holes for them.
        var thrown = new List<PlcProjectException>
        {
            Assert.Throws<PlcProjectException>(() => PlcProjectFile.FromJson("{ not json")),
            Assert.Throws<PlcProjectException>(() => PlcProjectFile.FromJson("null")),
            Assert.Throws<PlcProjectException>(() => PlcProjectFile.FromJson(PlcProjectFile.ToJson(Typed()).Replace("\"version\": 1", "\"version\": 5", StringComparison.Ordinal))),
            Assert.Throws<PlcProjectException>(() => PlcProjectFile.FromJson(PlcProjectFile.ToJson(Typed()).Replace("\"PLC_PRG\"", "\"X\"", StringComparison.Ordinal))),
            Assert.Throws<PlcProjectException>(() => PlcProjectFile.FromJson(
                """{ "format": "factorysim-plc", "version": 1, "pous": [ { "name": "PLC_PRG" } ] }""")),
            Assert.Throws<PlcProjectException>(() => PlcProjectFile.FromJson(
                """{ "format": "factorysim-plc", "version": 1, "pous": [ { "kind": "program", "language": "st" } ] }""")),
        };
        Assert.All(thrown, problem => Assert.Contains(problem.Key, PlcProjectFile.ReasonKeys));
        foreach (PlcProjectException problem in thrown)
        {
            foreach (LanguageFile language in languages)
            {
                string text = language.Texts[problem.Key];
                for (int i = 0; i < problem.Args.Length; i++)
                {
                    Assert.Contains("{" + i + "}", text);
                }
            }
        }
    }

    // ---------------------------------------------------------------- the name

    [Theory]
    [InlineData("user://scenes/mijn_lijn.fsscene.json", "user://scenes/mijn_lijn.fsplc.json")]
    [InlineData("res://scenes/mvp_sorting.fsscene.json", "res://scenes/mvp_sorting.fsplc.json")]
    [InlineData("user://levels/oud.fslevel.json", "user://levels/oud.fsplc.json")]
    [InlineData(@"C:\Users\x\Documents\lijn.fsscene.json", @"C:\Users\x\Documents\lijn.fsplc.json")]
    [InlineData("user://scenes/lijn.v2.final.fsscene.json", "user://scenes/lijn.v2.final.fsplc.json")]
    [InlineData("user://scenes/LIJN.FSSCENE.JSON", "user://scenes/LIJN.fsplc.json")]
    public void The_program_of_a_scene_has_the_name_of_the_scene_with_another_extension(string scene, string program)
    {
        Assert.Equal(program, PlcProjectFile.PathFor(scene));
    }

    [Fact]
    public void The_program_file_is_not_a_scene_file()
    {
        Assert.False(ScenePaths.IsSceneFile(PlcProjectFile.PathFor("user://scenes/lijn.fsscene.json")));
    }

    // ---------------------------------------------------------------- what is a program

    [Fact]
    public void A_new_project_has_no_program_and_every_change_makes_one()
    {
        Assert.False(new PlcProject().HasProgram);

        var body = new PlcProject();
        body.Main.Body = "x := 1;";
        Assert.True(body.HasProgram);

        var declaration = new PlcProject();
        declaration.Main.Declaration = "VAR\n  x : INT;\nEND_VAR";
        Assert.True(declaration.HasProgram);

        var loaded = new PlcProject { LoadedIo = MvpIo(out _) };
        Assert.True(loaded.HasProgram);

        Assert.False(PlcProjectFile.FromJson(PlcProjectFile.ToJson(new PlcProject())).HasProgram);
    }

    // ---------------------------------------------------------------- saving beside the scene

    [Fact]
    public void Saving_writes_the_scene_and_the_program_next_to_it()
    {
        string path = SceneFile();
        const string sceneJson = "{ \"scene\": true }\n";

        bool written = PlcProjectFile.SaveWithScene(path, sceneJson, Typed());

        Assert.True(written);
        Assert.Equal(sceneJson, File.ReadAllText(path));
        string programFile = Path.Combine(_folder, "lijn.fsplc.json");
        Assert.True(File.Exists(programFile));
        Assert.Equal(PlcProjectFile.ToJson(Typed()), File.ReadAllText(programFile));
        Assert.Equal(PlcProjectFile.ToJson(Typed()), File.ReadAllText(PlcProjectFile.PathFor(path)));
        Assert.Empty(Directory.GetFiles(_folder, "*.tmp"));           // no half file left behind
    }

    [Fact]
    public void The_scene_file_is_the_same_bytes_with_or_without_a_program()
    {
        IReadOnlyList<IoVariable> io = MvpIo(out Scene scene);
        string sceneJson = scene.ToJson();
        string without = SceneFile("zonder.fsscene.json");
        string with = SceneFile("met.fsscene.json");
        var program = Typed();
        program.LoadedIo = io;

        PlcProjectFile.SaveWithScene(without, sceneJson, new PlcProject());
        PlcProjectFile.SaveWithScene(with, sceneJson, program);

        Assert.Equal(File.ReadAllBytes(without), File.ReadAllBytes(with));
        Assert.Equal(System.Text.Encoding.UTF8.GetBytes(sceneJson), File.ReadAllBytes(with));
        using JsonDocument document = JsonDocument.Parse(File.ReadAllText(with));
        Assert.False(document.RootElement.TryGetProperty("plc", out _));
        Assert.Equal(Scene.FromJson(sceneJson).ToJson(), sceneJson);   // the scene model never learned about the program
    }

    [Fact]
    public void A_scene_without_a_program_gets_no_program_file()
    {
        string path = SceneFile();

        bool written = PlcProjectFile.SaveWithScene(path, "{}\n", new PlcProject());

        Assert.False(written);
        Assert.True(File.Exists(path));
        Assert.False(File.Exists(PlcProjectFile.PathFor(path)));
    }

    [Fact]
    public void An_empty_program_overwrites_a_program_file_that_is_there()
    {
        string path = SceneFile();
        PlcProjectFile.SaveWithScene(path, "{}\n", Typed());

        bool written = PlcProjectFile.SaveWithScene(path, "{}\n", new PlcProject());       // the program was cleared

        Assert.True(written);
        Assert.False(PlcProjectFile.FromJson(File.ReadAllText(PlcProjectFile.PathFor(path))).HasProgram);
    }

    [Fact]
    public void Saving_creates_the_folder_and_replaces_an_older_program()
    {
        string path = Path.Combine(_folder, "diep", "ergens", "lijn.fsscene.json");
        PlcProjectFile.SaveWithScene(path, "{}\n", Typed());
        PlcProject second = Typed();
        second.Main.Body = "nCount := 7;";

        PlcProjectFile.SaveWithScene(path, "{}\n", second);

        Assert.Equal("nCount := 7;", PlcProjectFile.FromJson(File.ReadAllText(PlcProjectFile.PathFor(path))).Main.Body);
    }

    // ---------------------------------------------------------------- looking at a file

    [Fact]
    public void Inspect_tells_missing_valid_and_broken_apart()
    {
        Assert.Equal(PlcFileStatus.Missing, PlcProjectFile.Inspect(null).Status);

        PlcFileCheck valid = PlcProjectFile.Inspect(PlcProjectFile.ToJson(Typed()));
        Assert.Equal(PlcFileStatus.Valid, valid.Status);
        Assert.Null(valid.Error);

        PlcFileCheck broken = PlcProjectFile.Inspect("{ half a file");
        Assert.Equal(PlcFileStatus.Broken, broken.Status);
        Assert.False(string.IsNullOrWhiteSpace(broken.Error));
        Assert.Equal(PlcProjectFile.ReasonNotJson, broken.Problem!.Key);

        Assert.Equal(PlcFileStatus.Broken, PlcProjectFile.Inspect(PlcProjectFile.ToJson(Typed()).Replace("\"version\": 1", "\"version\": 9", StringComparison.Ordinal)).Status);
    }

    [Fact]
    public void InspectBeside_reads_the_program_file_of_a_scene_path()
    {
        string path = SceneFile();
        Assert.Equal(PlcFileStatus.Missing, PlcProjectFile.InspectBeside(path).Status);

        Directory.CreateDirectory(_folder);
        File.WriteAllText(PlcProjectFile.PathFor(path), "kapot");
        Assert.Equal(PlcFileStatus.Broken, PlcProjectFile.InspectBeside(path).Status);

        PlcProjectFile.SaveWithScene(path, "{}\n", Typed());
        Assert.Equal(PlcFileStatus.Valid, PlcProjectFile.InspectBeside(path).Status);
    }
}

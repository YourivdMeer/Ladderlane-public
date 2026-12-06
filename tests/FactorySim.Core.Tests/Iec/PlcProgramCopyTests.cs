using FactorySim.Core.Plc;
using FactorySim.Core.Scenes;
using Xunit;

namespace FactorySim.Core.Tests.Iec;

/// <summary>
/// Plan 69: a program on its own. <em>Programma opslaan als</em> writes a copy under a name of the user's choice and leaves the program
/// file of the scene alone; <em>Programma openen</em> reads such a file in the scene that is open, and the I/O comparison of plan 65 shows
/// what does not fit.
/// </summary>
public class PlcProgramCopyTests : IDisposable
{
    private static readonly AssetCatalog Catalog =
        AssetCatalog.FromJson(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "catalog.json")));

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "factorysim_plccopy_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    private static Scene Mvp() =>
        Scene.FromJson(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "mvp_sorting.fsscene.json")));

    private static IReadOnlyList<IoVariable> VariablesOf(Scene scene) =>
        IoVariables.Build(IoList.Build(scene, Catalog, SceneTags.Build(scene, Catalog)));

    private static PlcProject Typed(IReadOnlyList<IoVariable>? loaded = null)
    {
        var project = new PlcProject { LoadedIo = loaded };
        project.Main.Declaration = "VAR\n    nCount : INT;\nEND_VAR";
        project.Main.Body = "IF IO.iAtPusher THEN\n    nCount := nCount + 1;\nEND_IF;\nIO.oConveyor := IO.iStart;";
        return project;
    }

    // ---------------------------------------------------------------- the name of a copy

    [Theory]
    [InlineData("kopie", "kopie.fsplc.json")]
    [InlineData("kopie.fsplc.json", "kopie.fsplc.json")]
    [InlineData("KOPIE.FSPLC.JSON", "KOPIE.FSPLC.JSON")]
    [InlineData("kopie.json", "kopie.fsplc.json")]
    [InlineData("kopie.fsscene.json", "kopie.fsplc.json")]
    [InlineData("mijn.lijn.v2", "mijn.lijn.v2.fsplc.json")]
    [InlineData(@"C:\Users\x\Documents\kopie", @"C:\Users\x\Documents\kopie.fsplc.json")]
    public void A_copy_always_gets_the_extension_of_a_program_file_and_never_a_double_one(string chosen, string expected)
    {
        Assert.Equal(expected, PlcProjectFile.WithProgramExtension(chosen));
    }

    // ---------------------------------------------------------------- saving a copy

    [Fact]
    public void A_copy_has_the_texts_and_the_loaded_IO_of_the_program_and_reads_back_without_loss()
    {
        IReadOnlyList<IoVariable> io = VariablesOf(Mvp());
        PlcProject project = Typed(io);
        string path = Path.Combine(_folder, "kopie.fsplc.json");

        PlcProjectFile.SaveCopy(path, project);

        PlcProject back = PlcProjectFile.FromJson(File.ReadAllText(path));
        Assert.Equal(project.Main.Declaration, back.Main.Declaration);
        Assert.Equal(project.Main.Body, back.Main.Body);
        Assert.Equal(io, back.LoadedIo);
        Assert.Equal(PlcProjectFile.ToJson(project), File.ReadAllText(path));
        Assert.Empty(Directory.GetFiles(_folder, "*.tmp"));              // no half file left behind
    }

    [Fact]
    public void A_copy_creates_the_folder_replaces_an_older_copy_and_changes_nothing_of_the_program()
    {
        PlcProject project = Typed();
        string path = Path.Combine(_folder, "ergens", "diep", "kopie.fsplc.json");
        PlcProjectFile.SaveCopy(path, project);
        project.Main.Body = "nCount := 7;";
        project.MarkSaved();

        PlcProjectFile.SaveCopy(path, project);

        Assert.Equal("nCount := 7;", PlcProjectFile.FromJson(File.ReadAllText(path)).Main.Body);
        Assert.False(project.IsChanged);                                  // a copy is not the save of the scene
    }

    [Fact]
    public void A_copy_leaves_the_program_file_of_the_scene_as_it_was()
    {
        string scene = Path.Combine(_folder, "lijn.fsscene.json");
        PlcProjectFile.SaveWithScene(scene, "{}\n", Typed());
        byte[] before = File.ReadAllBytes(PlcProjectFile.PathFor(scene));
        PlcProject other = Typed();
        other.Main.Body = "(* een andere versie *)";

        PlcProjectFile.SaveCopy(Path.Combine(_folder, "andere.fsplc.json"), other);

        Assert.Equal(before, File.ReadAllBytes(PlcProjectFile.PathFor(scene)));
        Assert.Equal(new[] { "andere.fsplc.json", "lijn.fsplc.json", "lijn.fsscene.json" },
            Directory.GetFiles(_folder).Select(Path.GetFileName).Order(StringComparer.Ordinal).ToArray());
    }

    // ---------------------------------------------------------------- opening in another scene

    [Fact]
    public void The_program_of_another_scene_opened_here_shows_the_differences_of_the_IO_list()
    {
        // The copy was made in scene A (the MVP scene). Scene B is the same line with one more photo-eye and the photo-eye
        // in front of the pusher renamed, and without the high photo-eye.
        Scene a = Mvp();
        IReadOnlyList<IoVariable> loaded = VariablesOf(a);
        string path = Path.Combine(_folder, "uit-a.fsplc.json");
        PlcProjectFile.SaveCopy(path, Typed(loaded));
        Scene b = Mvp();
        b.Add(Catalog.Find("diffuse_sensor")!, -2.0, 3.0);
        b.Rename("eye-low", "At ram");
        b.Remove("eye-high");
        IReadOnlyList<IoVariable> now = VariablesOf(b);

        PlcProject opened = PlcProjectFile.FromJson(File.ReadAllText(path));
        IoChangeSet changes = IoChanges.Build(opened, opened.LoadedIo, now);

        Assert.Equal(IoVariables.Diff(loaded, now).Added.Count, changes.NewCount);
        Assert.Equal(1, changes.NewCount);
        Assert.Equal(1, changes.RenamedCount);
        Assert.Equal(1, changes.GoneCount);
        Assert.Equal("IO.iAtPusher", Assert.Single(changes.Diff.Renamed).Old.FullName);
        Assert.Equal("IO.iHighBox", Assert.Single(changes.Gone).Variable.FullName);
        Assert.False(changes.IsEmpty);
        Assert.False(opened.IsChanged);                                   // the texts were read, not typed
    }

    [Fact]
    public void The_program_of_the_same_scene_opened_again_shows_no_difference()
    {
        IReadOnlyList<IoVariable> loaded = VariablesOf(Mvp());
        string path = Path.Combine(_folder, "zelfde.fsplc.json");
        PlcProjectFile.SaveCopy(path, Typed(loaded));

        PlcProject opened = PlcProjectFile.FromJson(File.ReadAllText(path));

        Assert.True(IoChanges.Build(opened, opened.LoadedIo, VariablesOf(Mvp())).IsEmpty);
    }
}

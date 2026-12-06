using FactorySim.Core.Iec;
using FactorySim.Core.Plc;
using FactorySim.Core.Scenes;
using Xunit;

namespace FactorySim.Core.Tests.Iec;

/// <summary>Plan 69: which example programs (<c>plc/voorbeelden/*.st</c>) fit a scene: all the <c>IO.</c> names they use must exist in it.</summary>
public class PlcExamplesTests
{
    private static readonly AssetCatalog Catalog =
        AssetCatalog.FromJson(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "catalog.json")));

    private static IReadOnlyList<IoVariable> VariablesOf(Scene scene) =>
        IoVariables.Build(IoList.Build(scene, Catalog, SceneTags.Build(scene, Catalog)));

    private static Scene Mvp() =>
        Scene.FromJson(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "mvp_sorting.fsscene.json")));

    private static string ExamplesFolder()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "FactorySim.sln")))
        {
            directory = directory.Parent;
        }

        Assert.NotNull(directory);
        return Path.Combine(directory!.FullName, "src", "FactorySim.App", "plc", "voorbeelden");
    }

    [Fact]
    public void The_names_are_the_IO_names_of_the_code_once_each_without_those_in_comments_and_strings()
    {
        const string text = "(* IO.oFake *)\nIO.oConveyor := io.iStart AND IO.iStart;\n// IO.oNope\nx := 'IO.oString';\nbRun := IO . oRunLamp;\nnIO := 1;";

        IReadOnlyList<string> names = PlcExamples.IoNames(text);

        Assert.Equal(new[] { "oConveyor", "iStart", "oRunLamp" }, names);
    }

    [Fact]
    public void A_name_that_is_not_after_IO_is_not_an_IO_name()
    {
        Assert.Empty(PlcExamples.IoNames("Motor.oConveyor := TRUE;\nbRun := iStart;\nIO := 1;"));
    }

    [Fact]
    public void The_sorter_fits_the_MVP_scene_and_nothing_is_missing()
    {
        string text = File.ReadAllText(Path.Combine(ExamplesFolder(), "sorteren.st"));

        Assert.True(PlcExamples.Fits(text, VariablesOf(Mvp())));
        Assert.Empty(PlcExamples.Missing(text, VariablesOf(Mvp())));
    }

    [Fact]
    public void An_example_does_not_fit_when_one_name_is_missing_or_when_the_scene_has_no_I_O()
    {
        string text = File.ReadAllText(Path.Combine(ExamplesFolder(), "sorteren.st"));
        Scene scene = Mvp();
        scene.Remove("eye-low");                                                              // the photo-eye in front of the pusher

        IReadOnlyList<string> missing = PlcExamples.Missing(text, VariablesOf(scene));

        Assert.Equal(new[] { "iAtPusher" }, missing);
        Assert.False(PlcExamples.Fits(text, VariablesOf(scene)));
        Assert.False(PlcExamples.Fits(text, Array.Empty<IoVariable>()));
        Assert.Equal(PlcExamples.IoNames(text).Count, PlcExamples.Missing(text, Array.Empty<IoVariable>()).Count);
    }

    [Fact]
    public void The_names_are_compared_without_regard_to_case()
    {
        Assert.True(PlcExamples.Fits("IO.ISTART := TRUE; io.OCONVEYOR := TRUE;", VariablesOf(Mvp())));
    }

    [Fact]
    public void An_example_that_uses_no_IO_name_fits_every_scene()
    {
        Assert.True(PlcExamples.Fits("PROGRAM P\nVAR\n    n : INT;\nEND_VAR\nn := n + 1;", Array.Empty<IoVariable>()));
    }

    [Fact]
    public void The_title_is_the_name_of_the_program_or_else_the_name_of_the_file()
    {
        Assert.Equal("Sorteren", PlcExamples.TitleOf("sorteren.st", File.ReadAllText(Path.Combine(ExamplesFolder(), "sorteren.st"))));
        Assert.Equal("Start-stop", PlcExamples.TitleOf("start-stop.st", "VAR\nEND_VAR\nx := 1;"));
        Assert.Equal("Zonder naam", PlcExamples.TitleOf("zonder naam.ST", string.Empty));
    }

    [Fact]
    public void Every_example_in_the_app_is_a_program_that_the_import_accepts_and_that_fits_the_MVP_scene_without_a_message()
    {
        string[] files = Directory.GetFiles(ExamplesFolder(), "*.st");
        Assert.NotEmpty(files);
        IReadOnlyList<ExternalSymbol> symbols = IoVariables.ToSymbols(VariablesOf(Mvp()), new List<IecDiagnostic>());
        foreach (string file in files)
        {
            string text = File.ReadAllText(file);
            StFileContent content = StFile.Import(text);                       // throws when it is not a program
            var project = new PlcProject();
            project.Main.Declaration = content.Declaration;
            project.Main.Body = content.Body;
            Assert.True(PlcExamples.Fits(text, VariablesOf(Mvp())), Path.GetFileName(file));
            Assert.Empty(PlcCheck.Run(project, symbols));
        }
    }
}

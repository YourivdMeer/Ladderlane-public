using FactorySim.Core.Iec;
using FactorySim.Core.Localization;
using FactorySim.Core.Plc;
using FactorySim.Core.Scenes;
using Xunit;

namespace FactorySim.Core.Tests.Iec;

/// <summary>
/// Plan 69: which example programs (<c>plc/voorbeelden/&lt;language&gt;/*.st</c>) fit a scene: all the <c>IO.</c> names they use must exist in it.
/// The menu shows the folder of the UI language, or else that of English.
/// </summary>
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

    private const string DutchSorter = "nl/sorteren.st";

    private const string EnglishSorter = "en/sorting.st";

    private static string Example(string relative) => Path.Combine(ExamplesFolder(), relative);

    private static IReadOnlyList<string> LanguageCodes() =>
        LanguageFile.LoadFolder(Path.Combine(AppContext.BaseDirectory, "lang")).Select(language => language.Code).ToList();

    [Theory]
    [InlineData("nl", "nl")]
    [InlineData("en", "en")]
    [InlineData("de", "en")]                // a language without examples gets the English ones
    [InlineData("", "en")]
    public void The_examples_are_those_of_the_active_language_or_else_English(string active, string expected)
    {
        Assert.Equal(expected, PlcExamples.LanguageOf(new[] { "en", "nl" }, active));
    }

    [Fact]
    public void Without_English_examples_the_first_language_is_taken_and_without_any_there_is_none()
    {
        Assert.Equal("fr", PlcExamples.LanguageOf(new[] { "nl", "fr" }, "de"));
        Assert.Null(PlcExamples.LanguageOf(Array.Empty<string>(), "nl"));
    }

    [Fact]
    public void The_examples_lie_in_one_folder_per_language_of_the_app_and_none_lies_loose()
    {
        string[] folders = Directory.GetDirectories(ExamplesFolder()).Select(Path.GetFileName).ToArray()!;

        Assert.Empty(Directory.GetFiles(ExamplesFolder(), "*.st"));        // a loose file would not be in the menu of any language
        Assert.Contains("en", folders);
        Assert.Contains("nl", folders);
        Assert.Empty(folders.Except(LanguageCodes()));
    }

    [Fact]
    public void Every_language_has_as_many_examples_as_English()
    {
        int english = Directory.GetFiles(Example("en"), "*.st").Length;
        foreach (string folder in Directory.GetDirectories(ExamplesFolder()))
        {
            Assert.True(Directory.GetFiles(folder, "*.st").Length == english, $"{Path.GetFileName(folder)} has not the {english} examples of en");
        }
    }

    [Fact]
    public void The_English_sorter_is_the_Dutch_one_with_other_comments_and_another_name()
    {
        static List<(TokenKind Kind, string Text)> Code(string text) =>
            StLexer.Lex(text).Tokens.Where((_, index) => index != 1).Select(token => (token.Kind, token.Text)).ToList();

        string dutch = File.ReadAllText(Example(DutchSorter));
        string english = File.ReadAllText(Example(EnglishSorter));

        Assert.Equal("Sorteren", PlcExamples.TitleOf("sorteren.st", dutch));
        Assert.Equal("Sorting", PlcExamples.TitleOf("sorting.st", english));
        Assert.Equal(Code(dutch), Code(english));
        Assert.NotEqual(dutch, english);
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
        string text = File.ReadAllText(Example(DutchSorter));

        Assert.True(PlcExamples.Fits(text, VariablesOf(Mvp())));
        Assert.Empty(PlcExamples.Missing(text, VariablesOf(Mvp())));
    }

    [Fact]
    public void An_example_does_not_fit_when_one_name_is_missing_or_when_the_scene_has_no_I_O()
    {
        string text = File.ReadAllText(Example(DutchSorter));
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
        Assert.Equal("Sorteren", PlcExamples.TitleOf("sorteren.st", File.ReadAllText(Example(DutchSorter))));
        Assert.Equal("Start-stop", PlcExamples.TitleOf("start-stop.st", "VAR\nEND_VAR\nx := 1;"));
        Assert.Equal("Zonder naam", PlcExamples.TitleOf("zonder naam.ST", string.Empty));
    }

    [Fact]
    public void Every_example_in_the_app_is_a_program_that_the_import_accepts_and_that_fits_the_MVP_scene_without_a_message()
    {
        string[] files = Directory.GetFiles(ExamplesFolder(), "*.st", SearchOption.AllDirectories);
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

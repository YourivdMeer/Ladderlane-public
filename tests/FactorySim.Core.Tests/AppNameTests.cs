using System.Text.RegularExpressions;
using FactorySim.Core.Diagnostics;
using FactorySim.Core.Localization;
using FactorySim.Core.Plc;
using FactorySim.Core.Scenes;
using FactorySim.Core.Settings;

namespace FactorySim.Core.Tests;

/// <summary>
/// Plan 86: the app is called Ladderlane. The old name stays only where it is a name from the code (namespaces,
/// assemblies, the token header of the test API) or a file format; no text of the app spells it any more.
/// </summary>
public class AppNameTests
{
    private static readonly Regex CodeNames = new(@"FactorySim\.(App|Core)(\.\w+)*|FactorySim\.sln|X-FactorySim-Token");

    private static readonly Regex OldName = new(@"factory ?sim", RegexOptions.IgnoreCase);

    private static readonly string RepoRoot = FindRepoRoot();

    private static bool NamesTheOldProduct(string text) => OldName.IsMatch(CodeNames.Replace(text, string.Empty));

    [Fact]
    public void The_app_is_called_Ladderlane() => Assert.Equal("Ladderlane", AppInfo.Name);

    [Fact]
    public void Project_godot_carries_the_name_of_the_app()
    {
        string project = File.ReadAllText(Path.Combine(RepoRoot, "src", "FactorySim.App", "project.godot"));

        Assert.Matches(new Regex($"^config/name=\"{AppInfo.Name}\"\\s*$", RegexOptions.Multiline), project);
        Assert.Matches(new Regex($"^config/custom_user_dir_name=\"{AppInfo.Name}\"\\s*$", RegexOptions.Multiline), project);
    }

    [Theory]
    [InlineData("nl")]
    [InlineData("en")]
    public void No_text_of_a_language_names_the_old_product(string code)
    {
        LanguageFile language = LanguageFile.LoadFolder(Path.Combine(AppContext.BaseDirectory, "lang")).Single(l => l.Code == code);

        var old = language.Texts.Where(text => NamesTheOldProduct(text.Value)).Select(text => $"{text.Key}: {text.Value}").ToList();

        Assert.Empty(old);
    }

    [Fact]
    public void No_text_the_app_writes_or_shows_names_the_old_product()
    {
        AssetCatalog catalog = AssetCatalog.FromJson(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "catalog.json")));
        Scene scene = Scene.FromJson(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "mvp_sorting.fsscene.json")));
        var texts = new Dictionary<string, string>
        {
            ["window title"] = AppInfo.WindowTitle("x"),
            ["network note"] = AppInfo.NetworkNote,
            ["trademark note"] = AppInfo.TrademarkNote,
            ["licence note"] = AppInfo.LicenceNote,
            ["welcome"] = Welcome.Title + Welcome.Intro + string.Concat(Welcome.Steps) + Welcome.Outro,
            ["crash title"] = CrashReport.AlertTitle + CrashReport.StartupTitle,
            ["crash file"] = CrashReport.Content(new InvalidOperationException("x"), new DateTime(2026, 12, 6)),
            ["crash message"] = CrashReport.AlertText("crash.txt", "logs"),
            ["start failure"] = CrashReport.StartupText("x", "logs"),
            ["ST export"] = StFile.Export("VAR END_VAR", "x := TRUE;", "scene"),
            ["GVL export"] = GvlExport.ToSt(IoList.Build(scene, catalog, SceneTags.Build(scene, catalog)), scene.Name),
            ["not a scene"] = Assert.ThrowsAny<Exception>(() => Scene.FromJson("{}")).Message,
            ["not a block"] = Assert.ThrowsAny<Exception>(() => SceneBlocks.FromJson("{}")).Message,
            ["not a catalogue"] = Assert.ThrowsAny<Exception>(() => AssetCatalog.FromJson("{}")).Message,
            ["not a program"] = Assert.ThrowsAny<Exception>(() => PlcProjectFile.FromJson("{}")).Message,
        };

        var old = texts.Where(text => NamesTheOldProduct(text.Value)).Select(text => $"{text.Key}: {text.Value}").ToList();

        Assert.Empty(old);
    }

    /// <summary><see cref="AppInfo.Name"/> is the one place the name is written in code.</summary>
    [Fact]
    public void No_string_in_the_source_spells_the_old_product_name()
    {
        var literal = new Regex("\"(?:[^\"\\\\]|\\\\.)*\"");
        var found = Directory.GetFiles(Path.Combine(RepoRoot, "src"), "*.cs", SearchOption.AllDirectories)
            .Where(path => !Regex.IsMatch(path, @"[\\/](bin|obj|\.godot)[\\/]"))
            .Where(path => Path.GetFileName(path) != "UserDataMigration.cs")     // names the old folder, on purpose
            .SelectMany(path => File.ReadAllLines(path).Select((line, index) => (path, line, number: index + 1)))
            .Where(use => !use.line.TrimStart().StartsWith("//", StringComparison.Ordinal))
            .Where(use => literal.Matches(use.line).Any(m => CodeNames.Replace(m.Value, string.Empty).Contains("FactorySim", StringComparison.Ordinal)))
            .Select(use => $"{Path.GetFileName(use.path)}:{use.number}: {use.line.Trim()}")
            .ToList();

        Assert.Empty(found);
    }

    [Fact]
    public void The_Windows_export_is_named_after_the_app()
    {
        string preset = File.ReadAllText(Path.Combine(RepoRoot, "src", "FactorySim.App", "export_presets.cfg"));

        Assert.Matches(new Regex($"^export_path=\"\\.\\./\\.\\./export/{AppInfo.Name}/{AppInfo.Name}\\.exe\"\\s*$", RegexOptions.Multiline), preset);
        Assert.Matches(new Regex($"^application/product_name=\"{AppInfo.Name}\"\\s*$", RegexOptions.Multiline), preset);
        Assert.Matches(new Regex($"^application/file_description=\"{AppInfo.Name}\"\\s*$", RegexOptions.Multiline), preset);
    }

    /// <summary>The export script takes the name from project.godot; what it writes into the zip carries no old name.</summary>
    [Theory]
    [InlineData("tools/export.sh")]
    [InlineData("tools/notices/build_notices.py")]
    [InlineData("THIRD-PARTY-NOTICES.txt")]
    public void What_goes_into_the_zip_does_not_name_the_old_product(string file)
    {
        var old = File.ReadAllLines(Path.Combine(RepoRoot, file))
            .Select((line, index) => $"{file}:{index + 1}: {line.Trim()}")
            .Where(NamesTheOldProduct)
            .ToList();

        Assert.Empty(old);
    }

    /// <summary>
    /// The public documentation calls the app by its name. The old one stays in names from the code, the file
    /// formats and the asset generator, and in the few sentences that are about the old name itself.
    /// </summary>
    [Theory]
    [InlineData("README.md")]
    [InlineData("HANDLEIDING.txt")]
    [InlineData("BETA-VOORWAARDEN.txt")]
    [InlineData("WIJZIGINGEN.txt", "heette eerder FactorySim")]
    [InlineData("docs/ARCHITECTURE.md", "intern nog `FactorySim`")]
    [InlineData("docs/ASSETS.md")]
    [InlineData("docs/LIBRARY.md")]
    [InlineData("docs/PLC.md")]
    [InlineData("docs/SCENES.md")]
    [InlineData("docs/SECURITY.md")]
    [InlineData("docs/TESTING.md")]
    [InlineData("docs/TROUBLESHOOTING.md", @"Godot\app_userdata\FactorySim")]
    [InlineData("codesys/acceptatie/IO.gvl.st")]
    [InlineData("codesys/acceptatie/PLC_PRG.st")]
    [InlineData("tools/api/run_test.py")]
    [InlineData("tools/fake_plc/fake_plc.py")]
    public void Public_files_call_the_app_by_its_name(string file, string? aboutTheOldName = null)
    {
        var kept = new Regex(
            @"FactorySim\.(App|Core)(\.\w+)*|FactorySim\.sln|X-FactorySim-Token|factorysim-(scene|level|block|catalog|plc|assignment)"
            + "|factorysim-regress|factorysim_assets|FactorySim_Assets|FACTORYSIM_SHEETS_VS_CATALOGUE");

        var old = File.ReadAllLines(Path.Combine(RepoRoot, file))
            .Select((line, index) => (line, number: index + 1))
            .Where(use => OldName.IsMatch(kept.Replace(
                aboutTheOldName is null ? use.line : use.line.Replace(aboutTheOldName, string.Empty), string.Empty)))
            .Select(use => $"{file}:{use.number}: {use.line.Trim()}")
            .ToList();

        Assert.Empty(old);
    }

    private static string FindRepoRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "FactorySim.sln")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("FactorySim.sln not found above the test directory.");
    }
}

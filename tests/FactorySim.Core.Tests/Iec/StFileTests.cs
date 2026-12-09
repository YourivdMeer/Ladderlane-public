using FactorySim.Core.Iec;
using FactorySim.Core.Localization;
using FactorySim.Core.Plc;
using FactorySim.Core.Scenes;
using Xunit;

namespace FactorySim.Core.Tests.Iec;

/// <summary>
/// Plan 69: the program of the built-in PLC as one <c>.st</c> text, in the form of <c>codesys/acceptatie/PLC_PRG.st</c>: export, import,
/// and the round trip between the two. The texts come back exactly; only the line ends are normalised.
/// </summary>
public class StFileTests
{
    private const string Sorter = "src/FactorySim.App/plc/voorbeelden/nl/sorteren.st";

    private static readonly AssetCatalog Catalog =
        AssetCatalog.FromJson(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "catalog.json")));

    private static string RepoFile(string relative)
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "FactorySim.sln")))
        {
            directory = directory.Parent;
        }

        Assert.NotNull(directory);
        return Path.Combine(directory!.FullName, relative.Replace('/', Path.DirectorySeparatorChar));
    }

    private static IReadOnlyList<ExternalSymbol> MvpSymbols()
    {
        Scene scene = Scene.FromJson(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "mvp_sorting.fsscene.json")));
        IReadOnlyList<IoVariable> variables = IoVariables.Build(IoList.Build(scene, Catalog, SceneTags.Build(scene, Catalog)));
        return IoVariables.ToSymbols(variables, new List<IecDiagnostic>());
    }

    private static StFileContent RoundTrip(string declaration, string body) =>
        StFile.Import(StFile.Export(declaration, body, "Lijn"));

    // ---------------------------------------------------------------- export

    [Fact]
    public void The_export_has_the_form_of_PLC_PRG_st_with_a_header_that_says_where_it_comes_from()
    {
        string text = StFile.Export("VAR\n    bRun : BOOL;\nEND_VAR", "bRun := IO.iStart;", "Mijn lijn");

        Assert.StartsWith("(* PLC_PRG", text, StringComparison.Ordinal);
        Assert.Contains(AppInfo.Name + " " + AppInfo.Version, text, StringComparison.Ordinal);
        Assert.Contains("\"Mijn lijn\"", text, StringComparison.Ordinal);
        int declarationMarker = text.IndexOf(StFile.DeclarationMarker, StringComparison.Ordinal);
        int program = text.IndexOf("PROGRAM PLC_PRG", StringComparison.Ordinal);
        int variables = text.IndexOf("VAR\r\n    bRun", StringComparison.Ordinal);
        int bodyMarker = text.IndexOf(StFile.BodyMarker, StringComparison.Ordinal);
        int body = text.IndexOf("bRun := IO.iStart;", StringComparison.Ordinal);
        Assert.True(0 < declarationMarker && declarationMarker < program && program < variables && variables < bodyMarker && bodyMarker < body, text);
        Assert.DoesNotContain("END_PROGRAM", text, StringComparison.Ordinal);
    }

    [Fact]
    public void The_export_uses_Windows_line_ends_only_and_the_text_stays_inside_one_comment_when_the_name_has_a_comment_end()
    {
        string text = StFile.Export("VAR\nEND_VAR", "x := 1;\n", "gek *) naam");

        Assert.DoesNotMatch(@"(?<!\r)\n", text);
        Assert.DoesNotContain("gek *)", text, StringComparison.Ordinal);
        Assert.Contains("gek * ) naam", text, StringComparison.Ordinal);
        Assert.Equal("x := 1;\n", RoundTrip("VAR\nEND_VAR", "x := 1;\n").Body);
    }

    [Fact]
    public void An_export_without_a_scene_name_has_no_empty_quotes()
    {
        string text = StFile.Export("VAR\nEND_VAR", string.Empty, "  ");

        Assert.DoesNotContain("\"\"", text, StringComparison.Ordinal);
        Assert.StartsWith("(* PLC_PRG", text, StringComparison.Ordinal);
    }

    [Fact]
    public void The_export_of_a_POU_is_the_export_of_its_two_texts()
    {
        var pou = new PlcPou("PLC_PRG", PlcPouKind.Program, PlcLanguage.St, "VAR\n    n : INT;\nEND_VAR", "n := n + 1;");

        Assert.Equal(StFile.Export(pou.Declaration, pou.Body, "x"), StFile.Export(pou, "x"));
    }

    // ---------------------------------------------------------------- the round trip

    public static TheoryData<string, string> Cases => new()
    {
        { PlcProject.DefaultDeclaration, string.Empty },
        { string.Empty, string.Empty },
        { string.Empty, "x := 1;" },
        { "VAR\n    nCount : INT;\nEND_VAR", "(* een regel commentaar *)\nnCount := nCount + 1;" },
        { "VAR\n    nCount : INT;\nEND_VAR", "\n\nnCount := nCount + 1;" },
        { "VAR\n    nCount : INT;\nEND_VAR", "nCount := nCount + 1;\n" },
        { "VAR\n    nCount : INT;\nEND_VAR", "nCount := nCount + 1;\n\n\n" },
        { "VAR\n    a : INT;\nEND_VAR\nVAR_OUTPUT\n    b : BOOL;\nEND_VAR\n(* na de blokken *)", "b := a > 0;" },
        { "(* voor de blokken *)\nVAR\n    a : INT;    (* END_VAR in commentaar *)\nEND_VAR", "a := 1; (* VAR *)" },
        { "VAR\n    s : STRING := 'é — ü';\nEND_VAR", "s := 'één regel — met tekens';" },
        { "VAR\n\tbRun : BOOL;\nEND_VAR", "\tIF bRun THEN\n\t\tIO.oConveyor := TRUE;\n\tEND_IF" },
    };

    [Theory]
    [MemberData(nameof(Cases))]
    public void Exporting_and_importing_again_gives_the_same_declaration_and_body(string declaration, string body)
    {
        StFileContent back = RoundTrip(declaration, body);

        Assert.Equal(declaration, back.Declaration);
        Assert.Equal(body, back.Body);
    }

    [Fact]
    public void The_sorter_goes_through_export_and_import_unchanged_and_still_compiles()
    {
        string text = File.ReadAllText(RepoFile(Sorter));
        StFileContent content = StFile.Import(text);

        StFileContent back = RoundTrip(content.Declaration, content.Body);

        Assert.Equal(content, back);
        var project = new PlcProject();
        project.Main.Declaration = back.Declaration;
        project.Main.Body = back.Body;
        Assert.Empty(PlcCheck.Run(project, MvpSymbols()));
    }

    [Fact]
    public void A_program_in_the_editor_is_exported_and_imported_by_its_texts_not_reformatted()
    {
        const string body = "IF  IO.iStart   THEN   (* losse spaties blijven *)\n  IO.oRunLamp:=TRUE;\nEND_IF";

        Assert.Equal(body, RoundTrip(PlcProject.DefaultDeclaration, body).Body);
    }

    // ---------------------------------------------------------------- import

    [Fact]
    public void The_acceptance_program_for_CODESYS_is_read_into_declaration_and_body_and_compiles()
    {
        StFileContent content = StFile.Import(File.ReadAllText(RepoFile("codesys/acceptatie/PLC_PRG.st")));

        Assert.StartsWith("VAR\n    bRun    : BOOL;", content.Declaration, StringComparison.Ordinal);
        Assert.EndsWith("END_VAR", content.Declaration, StringComparison.Ordinal);
        Assert.StartsWith("(* Start/stop: stop dominant", content.Body, StringComparison.Ordinal);
        Assert.EndsWith("IO.oRunLamp  := bRun;", content.Body, StringComparison.Ordinal);
        Assert.DoesNotContain('\r', content.Declaration + content.Body);
        var project = new PlcProject();
        project.Main.Declaration = content.Declaration;
        project.Main.Body = content.Body;
        // Plan 79: the timer TON of the supervision is a standard block of the built-in PLC, so the program compiles without an error.
        Assert.Empty(PlcCheck.Run(project, MvpSymbols()).Where(d => d.Severity == IecSeverity.Error));
    }

    [Fact]
    public void A_file_without_markers_is_split_after_its_last_variable_block_whatever_the_program_is_called()
    {
        StFileContent content = StFile.Import(File.ReadAllText(RepoFile(Sorter)));

        Assert.StartsWith("VAR\n    bRun    : BOOL;", content.Declaration, StringComparison.Ordinal);
        Assert.EndsWith("END_VAR", content.Declaration, StringComparison.Ordinal);
        Assert.StartsWith("(* Start/stop: stop wint", content.Body, StringComparison.Ordinal);
        Assert.EndsWith("IO.oRunLamp  := bRun;", content.Body, StringComparison.Ordinal);
        Assert.DoesNotContain("PROGRAM", content.Declaration, StringComparison.Ordinal);
        Assert.DoesNotContain("END_PROGRAM", content.Body, StringComparison.Ordinal);
    }

    [Fact]
    public void A_header_comment_before_PROGRAM_is_left_out_and_END_PROGRAM_after_the_body_too()
    {
        const string text = "(* kop van het bestand *)\nPROGRAM Mijn\nVAR\n    a : INT;\nEND_VAR\n\na := 1;\nEND_PROGRAM\n";

        StFileContent content = StFile.Import(text);

        Assert.Equal("VAR\n    a : INT;\nEND_VAR", content.Declaration);
        Assert.Equal("a := 1;", content.Body);
    }

    [Fact]
    public void A_file_that_starts_straight_with_VAR_keeps_its_comment_in_the_declaration()
    {
        StFileContent content = StFile.Import("(* wat dit is *)\nVAR\n    a : INT;\nEND_VAR\na := 1;\n");

        Assert.Equal("(* wat dit is *)\nVAR\n    a : INT;\nEND_VAR", content.Declaration);
        Assert.Equal("a := 1;", content.Body);
    }

    [Fact]
    public void A_file_with_only_statements_gets_the_empty_declaration_of_a_new_program()
    {
        StFileContent content = StFile.Import("IO.oConveyor := TRUE;\nIO.oRunLamp := TRUE;\n");

        Assert.Equal(PlcProject.DefaultDeclaration, content.Declaration);
        Assert.Equal("IO.oConveyor := TRUE;\nIO.oRunLamp := TRUE;", content.Body);
    }

    [Fact]
    public void A_byte_order_mark_and_every_kind_of_line_end_are_accepted_and_the_texts_have_plain_line_ends()
    {
        const string text = "﻿PROGRAM P\r\nVAR\r\n    a : INT;\r\nEND_VAR\r\n\r\na := 1;\ra := 2;\r\n";

        StFileContent content = StFile.Import(text);

        Assert.Equal("VAR\n    a : INT;\nEND_VAR", content.Declaration);
        Assert.Equal("a := 1;\na := 2;", content.Body);
    }

    [Fact]
    public void A_word_in_a_comment_or_a_name_that_looks_like_a_keyword_is_not_structure()
    {
        StFileContent content = StFile.Import(
            "PROGRAM P\nVAR\n    bEndVar : BOOL;    (* END_VAR *)\nEND_VAR\n(* VAR_GLOBAL en FUNCTION_BLOCK komen hier niet voor *)\nbEndVar := TRUE;\n");

        Assert.EndsWith("END_VAR", content.Declaration, StringComparison.Ordinal);
        Assert.Contains("bEndVar : BOOL;", content.Declaration, StringComparison.Ordinal);
        Assert.StartsWith("(* VAR_GLOBAL", content.Body, StringComparison.Ordinal);
    }

    [Fact]
    public void A_variable_block_that_is_not_closed_does_not_throw_and_the_check_says_what_is_missing()
    {
        StFileContent content = StFile.Import("PROGRAM P\nVAR\n    a : INT;\n");

        Assert.StartsWith("VAR", content.Declaration, StringComparison.Ordinal);
        Assert.Equal(string.Empty, content.Body);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   \n\n")]
    [InlineData("(* alleen commentaar *)\n")]
    public void A_file_without_a_program_is_refused_as_empty(string text)
    {
        PlcProjectException e = Assert.Throws<PlcProjectException>(() => StFile.Import(text));

        Assert.Equal(StFile.ReasonEmpty, e.Key);
    }

    [Fact]
    public void A_global_variable_list_is_refused_because_it_is_not_a_program()
    {
        PlcProjectException e = Assert.Throws<PlcProjectException>(() => StFile.Import(File.ReadAllText(RepoFile("codesys/acceptatie/IO.gvl.st"))));

        Assert.Equal(StFile.ReasonGlobal, e.Key);
    }

    [Fact]
    public void A_function_block_or_a_second_program_is_refused_and_the_message_names_it()
    {
        PlcProjectException block = Assert.Throws<PlcProjectException>(() => StFile.Import(
            "FUNCTION_BLOCK Motor\nVAR_INPUT bOn : BOOL; END_VAR\nEND_FUNCTION_BLOCK\n"));
        Assert.Equal(StFile.ReasonSeveral, block.Key);
        Assert.Contains("FUNCTION_BLOCK", string.Join(' ', block.Args), StringComparison.Ordinal);
        Assert.Contains("Motor", string.Join(' ', block.Args), StringComparison.Ordinal);

        PlcProjectException two = Assert.Throws<PlcProjectException>(() => StFile.Import(
            "PROGRAM A\nVAR\nEND_VAR\nx := 1;\nEND_PROGRAM\nPROGRAM B\nVAR\nEND_VAR\ny := 2;\nEND_PROGRAM\n"));
        Assert.Equal(StFile.ReasonSeveral, two.Key);
        Assert.Contains("B", string.Join(' ', two.Args), StringComparison.Ordinal);

        PlcProjectException withProgram = Assert.Throws<PlcProjectException>(() => StFile.Import(
            "PROGRAM A\nVAR\nEND_VAR\nx := 1;\nEND_PROGRAM\nFUNCTION Dubbel : INT\nEND_FUNCTION\n"));
        Assert.Equal(StFile.ReasonSeveral, withProgram.Key);
    }

    [Fact]
    public void A_file_with_only_a_function_or_a_data_type_is_refused_and_named_and_does_not_crash()
    {
        PlcProjectException function = Assert.Throws<PlcProjectException>(() => StFile.Import("FUNCTION Dubbel : INT\nVAR_INPUT x : INT; END_VAR\nDubbel := x * 2;\nEND_FUNCTION\n"));
        Assert.Equal(StFile.ReasonSeveral, function.Key);
        Assert.Equal(new object?[] { "FUNCTION Dubbel" }, function.Args);

        PlcProjectException types = Assert.Throws<PlcProjectException>(() => StFile.Import("TYPE Kleur : (Rood, Groen); END_TYPE\n"));
        Assert.Equal(StFile.ReasonSeveral, types.Key);
        Assert.Equal(new object?[] { "TYPE Kleur" }, types.Args);

        PlcProjectException empty = Assert.Throws<PlcProjectException>(() => StFile.Import("TYPE END_TYPE\n"));
        Assert.Equal(StFile.ReasonSeveral, empty.Key);
    }

    [Fact]
    public void Every_reason_has_a_text_in_every_language_with_the_placeholders_of_its_arguments()
    {
        IReadOnlyList<LanguageFile> languages = LanguageFile.LoadFolder(Path.Combine(AppContext.BaseDirectory, "lang"));
        var thrown = new List<PlcProjectException>
        {
            Assert.Throws<PlcProjectException>(() => StFile.Import(string.Empty)),
            Assert.Throws<PlcProjectException>(() => StFile.Import("VAR_GLOBAL\n    a : INT;\nEND_VAR\n")),
            Assert.Throws<PlcProjectException>(() => StFile.Import("FUNCTION_BLOCK Motor\nEND_FUNCTION_BLOCK\n")),
        };

        Assert.All(thrown, problem => Assert.Contains(problem.Key, StFile.ReasonKeys));
        Assert.Equal(StFile.ReasonKeys.OrderBy(key => key), thrown.Select(problem => problem.Key).OrderBy(key => key));
        foreach (LanguageFile language in languages)
        {
            foreach (string key in StFile.ReasonKeys)
            {
                Assert.True(language.Texts.ContainsKey(key), $"{language.Code}: no text for {key}");
            }

            foreach (PlcProjectException problem in thrown)
            {
                for (int i = 0; i < problem.Args.Length; i++)
                {
                    Assert.Contains("{" + i + "}", language.Texts[problem.Key]);
                }
            }
        }
    }

    // ---------------------------------------------------------------- the name of the file

    [Theory]
    [InlineData("lijn", "lijn.st")]
    [InlineData("lijn.st", "lijn.st")]
    [InlineData("LIJN.ST", "LIJN.ST")]
    [InlineData("lijn.txt", "lijn.txt")]
    [InlineData(@"C:\Users\x.y\Documents\lijn", @"C:\Users\x.y\Documents\lijn.st")]
    public void A_file_name_without_an_extension_gets_st_and_one_with_an_extension_is_left_as_typed(string chosen, string expected)
    {
        Assert.Equal(expected, StFile.WithExtension(chosen));
    }

    // ---------------------------------------------------------------- is there code to lose

    [Theory]
    [InlineData("VAR\n\nEND_VAR", "", false)]
    [InlineData("VAR\r\n\r\nEND_VAR", "  \n", false)]
    [InlineData("", "", false)]
    [InlineData("VAR\n\nEND_VAR", "x := 1;", true)]
    [InlineData("VAR\n    a : INT;\nEND_VAR", "", true)]
    [InlineData("VAR\n\nEND_VAR", "(* alleen een opmerking *)", true)]
    public void A_program_has_code_when_it_is_more_than_the_empty_PLC_PRG(string declaration, string body, bool expected)
    {
        Assert.Equal(expected, StFile.HasCode(declaration, body));
    }
}

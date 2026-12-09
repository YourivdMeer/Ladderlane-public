using FactorySim.Core.Assignments;
using FactorySim.Core.Iec;
using FactorySim.Core.Plc;
using FactorySim.Core.Scenes;
using FactorySim.Core.Tags;

namespace FactorySim.Core.Tests.Assignments;

/// <summary>Plan 84 (B1, steps 3 and 4): what is said about a program that does not fit the scene, does not compile or cannot be read.</summary>
public class SubmissionChecksTests
{
    private static readonly AssetCatalog Catalog = AssignmentFixtures.Catalog();

    private static IReadOnlyList<IoVariable> SceneIo()
    {
        Scene scene = AssignmentFixtures.Mvp();
        return IoVariables.Build(IoList.Build(scene, Catalog, SceneTags.Build(scene, Catalog)));
    }

    [Fact]
    public void A_program_made_for_this_scene_fits()
    {
        IReadOnlyList<IoVariable> io = SceneIo();

        Assert.Null(SubmissionChecks.FitProblem(io.ToList(), io));
    }

    [Fact]
    public void A_program_that_was_never_loaded_has_no_io_to_compare_so_the_check_of_the_program_decides()
    {
        Assert.Null(SubmissionChecks.FitProblem(null, SceneIo()));
    }

    [Fact]
    public void A_variable_the_program_knew_that_the_scene_no_longer_has_is_named()
    {
        IReadOnlyList<IoVariable> now = SceneIo();
        IoVariable extra = now[0] with { Name = "iExtra", Point = now[0].Point with { ItemId = "weg", Signal = "x" } };
        var loaded = now.Concat(new[] { extra }).ToList();

        string? problem = SubmissionChecks.FitProblem(loaded, now);

        Assert.NotNull(problem);
        Assert.Contains("ontbreekt in de scène: IO.iExtra", problem);
    }

    [Fact]
    public void A_variable_the_scene_has_and_the_program_did_not_know_is_named()
    {
        IReadOnlyList<IoVariable> now = SceneIo();
        var loaded = now.Skip(1).ToList();

        string? problem = SubmissionChecks.FitProblem(loaded, now);

        Assert.Contains("nieuw in de scène: " + now[0].FullName, problem);
    }

    [Fact]
    public void A_renamed_variable_and_a_variable_of_another_type_are_named_with_old_and_new()
    {
        IReadOnlyList<IoVariable> now = SceneIo();
        var loaded = now.ToList();
        IoVariable first = loaded[0];
        IoVariable second = loaded[1];
        loaded[0] = first with { Name = "iStartOud" };
        loaded[1] = second with { Type = "INT" };

        string? problem = SubmissionChecks.FitProblem(loaded, now);

        Assert.Contains($"andere naam: IO.iStartOud -> {first.FullName}", problem);
        Assert.Contains($"ander type: {second.FullName} (INT -> {second.Type})", problem);
    }

    [Fact]
    public void A_long_list_of_differences_is_cut_short_and_says_how_many_more()
    {
        IReadOnlyList<IoVariable> now = SceneIo();
        var loaded = new List<IoVariable>();

        string? problem = SubmissionChecks.FitProblem(loaded, now);

        Assert.Contains($"(+{now.Count - 4})", problem);
        Assert.True(problem!.Length < 400);
    }

    private static IecDiagnostic Error(string pou, int line, string name) =>
        new(IecCodes.UnknownNameNoSuggestion, IecSeverity.Error, new IecOrigin(pou, IecPart.Body, line, 1, 1), new object?[] { name });

    [Fact]
    public void A_program_that_does_not_compile_gets_the_first_error_with_its_place()
    {
        string text = SubmissionChecks.CompileProblem(new[] { Error("PLC_PRG", 3, "x") });

        Assert.Equal("PLC_PRG, regel 3: " + IecMessages.Text(Error("PLC_PRG", 3, "x")), text);
    }

    [Fact]
    public void More_errors_are_counted_and_warnings_are_not()
    {
        var warning = new IecDiagnostic(IecCodes.PragmaIgnored, IecSeverity.Warning, new IecOrigin("PLC_PRG", IecPart.Body, 1, 1, 1), new object?[] { "p" });

        string text = SubmissionChecks.CompileProblem(new[] { warning, Error("PLC_PRG", 3, "x"), Error("PLC_PRG", 5, "y"), Error("Blok", 2, "z") });

        Assert.StartsWith("PLC_PRG, regel 3: ", text);
        Assert.EndsWith("(en nog 2 andere)", text);
    }

    [Fact]
    public void An_error_without_a_place_is_given_without_one()
    {
        var io = new IecDiagnostic(IecCodes.IoVariableInvalid, IecSeverity.Error, IecOrigin.At(1, 1, 1), new object?[] { "IO.x y", "een spatie" });

        string text = SubmissionChecks.CompileProblem(new[] { io });

        Assert.Equal(IecMessages.Text(io), text);
    }

    [Fact]
    public void A_file_that_cannot_be_read_is_explained_in_the_words_of_the_reason()
    {
        PlcProjectException problem = Assert.Throws<PlcProjectException>(() => PlcProjectFile.FromJson("dit is geen json"));

        string text = SubmissionChecks.UnreadableProblem(problem);

        Assert.StartsWith("Het bestand is niet te lezen: ", text);
        Assert.True(text.Length > "Het bestand is niet te lezen: ".Length);
    }
}

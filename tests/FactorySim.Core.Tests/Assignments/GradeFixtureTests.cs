using FactorySim.Core.Assignments;
using FactorySim.Core.Iec;
using FactorySim.Core.Plc;
using FactorySim.Core.Scenes;

namespace FactorySim.Core.Tests.Assignments;

/// <summary>Plan 84 (B3): the files of <c>testdata/grade</c> are what the generator makes, fit or do not fit the MVP scene as their names say, and compile or not.</summary>
public class GradeFixtureTests
{
    private static string ProgramPath(string name) => Path.Combine(GradeFixtures.Folder(), "inleveren", name + PlcProjectFile.Extension);

    [Fact]
    public void The_files_of_the_programs_are_what_the_generator_writes()
    {
        bool write = Environment.GetEnvironmentVariable(GradeFixtures.WriteVariable) == "1";
        var stale = new List<string>();
        foreach ((string name, string st) in GradeFixtures.Programs)
        {
            string expected = GradeFixtures.FileText(name, st);
            if (write)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(ProgramPath(name))!);
                File.WriteAllText(ProgramPath(name), expected);
            }
            else if (!File.Exists(ProgramPath(name)) || GradeFixtures.Normalized(File.ReadAllText(ProgramPath(name))) != GradeFixtures.Normalized(expected))
            {
                stale.Add(name);
            }
        }

        Assert.True(stale.Count == 0, $"Not what the generator writes: {string.Join(", ", stale)}. Set {GradeFixtures.WriteVariable}=1 and run this test to write them again.");
    }

    [Fact]
    public void The_test_assignment_is_read_and_fits_the_mvp_scene()
    {
        string json = File.ReadAllText(Path.Combine(GradeFixtures.Folder(), "sorteren.fsassignment.json"));

        Assignment assignment = AssignmentFile.Load(json, AssignmentFixtures.Mvp(), GradeFixtures.Catalog());

        Assert.True(assignment.HasGrading);
        Assert.Contains(assignment.Goals, goal => goal.Kind == GoalKind.Never);
        Assert.All(assignment.ScenariosToGrade, scenario => Assert.InRange(scenario.Duration, 10.0, 60.0));
    }

    private static PlcCompileResult Compile(string name)
    {
        PlcProject project = PlcProjectFile.FromJson(File.ReadAllText(ProgramPath(name)));
        var messages = new List<IecDiagnostic>();
        IReadOnlyList<ExternalSymbol> symbols = IoVariables.ToSymbols(GradeFixtures.SceneIo(), messages);
        return PlcCheck.Compile(project, symbols);
    }

    [Theory]
    [InlineData("goed")]
    [InlineData("alles-duwen")]
    [InlineData("niets")]
    [InlineData("vergrendeling")]
    [InlineData("fout")]
    public void A_program_made_for_the_scene_fits_it(string name)
    {
        PlcProject project = PlcProjectFile.FromJson(File.ReadAllText(ProgramPath(name)));

        Assert.NotNull(project.LoadedIo);
        Assert.Null(SubmissionChecks.FitProblem(project.LoadedIo, GradeFixtures.SceneIo()));
    }

    [Fact]
    public void A_program_made_for_a_scene_with_another_name_for_the_start_variable_does_not_fit_and_says_which()
    {
        PlcProject project = PlcProjectFile.FromJson(File.ReadAllText(ProgramPath("past-niet")));

        string? problem = SubmissionChecks.FitProblem(project.LoadedIo, GradeFixtures.SceneIo());

        Assert.NotNull(problem);
        Assert.Contains("IO.iGo -> IO.iStart", problem);
    }

    [Theory]
    [InlineData("goed", true)]
    [InlineData("alles-duwen", true)]
    [InlineData("niets", true)]
    [InlineData("vergrendeling", true)]
    [InlineData("fout", false)]
    public void The_programs_compile_except_the_broken_one(string name, bool compiles)
    {
        PlcCompileResult result = Compile(name);

        Assert.Equal(compiles, result.Program is not null);
        Assert.Equal(!compiles, result.Diagnostics.Any(d => d.Severity == IecSeverity.Error));
        if (!compiles)
        {
            Assert.StartsWith("PLC_PRG, regel ", SubmissionChecks.CompileProblem(result.Diagnostics));
        }
    }
}

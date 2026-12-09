using FactorySim.Core.Assignments;

namespace FactorySim.Core.Tests.Assignments;

/// <summary>Plan 84 (B1, B2): the command line of a grading run, the assignment that belongs to a folder and the programs in it.</summary>
public sealed class GradeFilesTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "fs-gradefiles-" + Guid.NewGuid().ToString("N"));

    public GradeFilesTests() => Directory.CreateDirectory(_root);

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private string Touch(params string[] parts)
    {
        string path = Path.Combine(new[] { _root }.Concat(parts).ToArray());
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, "{}");
        return path;
    }

    // The command line

    [Fact]
    public void A_run_is_asked_for_by_grade_with_or_without_a_file()
    {
        Assert.True(GradeArguments.Requested(new[] { "--grade=a.fsassignment.json" }));
        Assert.True(GradeArguments.Requested(new[] { "--selftest-not", "--grade" }));
        Assert.False(GradeArguments.Requested(new[] { "--selftest=grade", "--submissions=x" }));
        Assert.False(GradeArguments.Requested(Array.Empty<string>()));
    }

    [Fact]
    public void The_arguments_name_the_assignment_the_folder_of_programs_and_the_report()
    {
        GradeArguments arguments = GradeArguments.Parse(new[]
        {
            "--grade=C:\\les\\opdracht.fsassignment.json", "--submissions=C:\\les\\inleveren", "--report=C:\\les\\rapport.csv",
        });

        Assert.Equal("C:\\les\\opdracht.fsassignment.json", arguments.Assignment);
        Assert.Equal("C:\\les\\inleveren", arguments.Submissions);
        Assert.Equal("C:\\les\\rapport.csv", arguments.Report);
        Assert.Equal(GradeArguments.DefaultSpeed, arguments.Speed);
    }

    [Theory]
    [InlineData("--grade")]
    [InlineData("--grade=")]
    [InlineData("--grade=auto")]
    public void Without_a_file_the_assignment_is_looked_for_next_to_the_programs(string grade)
    {
        GradeArguments arguments = GradeArguments.Parse(new[] { grade, "--submissions=x", "--report=r.csv" });

        Assert.Null(arguments.Assignment);
    }

    [Fact]
    public void The_speed_is_an_optional_number()
    {
        GradeArguments arguments = GradeArguments.Parse(new[] { "--grade", "--submissions=x", "--report=r.csv", "--grade-speed=16" });

        Assert.Equal(16.0, arguments.Speed);
    }

    [Fact]
    public void The_trace_is_off_unless_asked_for()
    {
        Assert.False(GradeArguments.Parse(new[] { "--grade", "--submissions=x", "--report=r.csv" }).Trace);
        Assert.True(GradeArguments.Parse(new[] { "--grade", "--submissions=x", "--report=r.csv", "--grade-trace" }).Trace);
    }

    [Theory]
    [InlineData("--submissions=x", "--report")]
    [InlineData("--report=r.csv", "--submissions")]
    [InlineData("--submissions=", "--submissions")]
    public void A_missing_folder_or_report_is_refused_with_the_name_of_what_is_missing(string only, string missing)
    {
        string[] args = { "--grade", only };

        GradeArgumentException problem = Assert.Throws<GradeArgumentException>(() => GradeArguments.Parse(args));

        Assert.Contains(missing, problem.Text);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-3")]
    [InlineData("snel")]
    [InlineData("500")]
    public void A_speed_that_is_not_a_sensible_number_is_refused(string speed)
    {
        Assert.Throws<GradeArgumentException>(() => GradeArguments.Parse(new[] { "--grade", "--submissions=x", "--report=r.csv", "--grade-speed=" + speed }));
    }

    // The assignment that belongs to a folder

    [Fact]
    public void The_assignment_is_the_only_one_in_the_folder_of_programs()
    {
        string assignment = Touch("les", "opdracht.fsassignment.json");
        Touch("les", "anna.fsplc.json");

        Assert.Equal(new[] { assignment }, AssignmentFinder.Find(Path.Combine(_root, "les")));
    }

    [Fact]
    public void Without_one_in_the_folder_it_is_the_one_a_level_above_and_then_two_levels_above()
    {
        string above = Touch("les", "opdracht.fsassignment.json");
        string twoAbove = Touch("jaar", "andere.fsassignment.json");
        Touch("les", "inleveren", "anna.fsplc.json");
        Touch("jaar", "les2", "inleveren", "bob.fsplc.json");

        Assert.Equal(new[] { above }, AssignmentFinder.Find(Path.Combine(_root, "les", "inleveren")));
        Assert.Equal(new[] { twoAbove }, AssignmentFinder.Find(Path.Combine(_root, "jaar", "les2", "inleveren")));
    }

    [Fact]
    public void The_nearest_folder_wins_even_when_one_further_up_has_another()
    {
        string near = Touch("les", "inleveren", "dichtbij.fsassignment.json");
        Touch("les", "ver.fsassignment.json");

        Assert.Equal(new[] { near }, AssignmentFinder.Find(Path.Combine(_root, "les", "inleveren")));
    }

    [Fact]
    public void Two_assignments_in_the_same_folder_are_both_returned_so_that_the_caller_can_ask()
    {
        string b = Touch("les", "b.fsassignment.json");
        string a = Touch("les", "a.fsassignment.json");

        Assert.Equal(new[] { a, b }, AssignmentFinder.Find(Path.Combine(_root, "les")));
    }

    [Fact]
    public void An_assignment_three_levels_up_is_not_found_and_nothing_found_is_an_empty_list()
    {
        Touch("a.fsassignment.json");
        Touch("a", "b", "c", "d", "anna.fsplc.json");

        Assert.Empty(AssignmentFinder.Find(Path.Combine(_root, "a", "b", "c", "d")));
        Assert.Empty(AssignmentFinder.Find(Path.Combine(_root, "bestaat-niet")));
    }

    [Fact]
    public void The_scene_of_an_assignment_is_the_file_with_its_name_next_to_it()
    {
        string folder = Path.Combine(_root, "les");
        string scene = Touch("les", "sorteren.fsscene.json");
        string legacy = Touch("oud", "lijn.fslevel.json");

        Assert.Equal(Path.Combine(folder, "sorteren.fsscene.json"), AssignmentFile.SceneFor(Path.Combine(folder, "sorteren.fsassignment.json")));
        Assert.Equal(scene, AssignmentFile.FindScene(Path.Combine(folder, "sorteren.fsassignment.json")));
        Assert.Equal(legacy, AssignmentFile.FindScene(Path.Combine(_root, "oud", "lijn.fsassignment.json")));
        Assert.Null(AssignmentFile.FindScene(Path.Combine(folder, "zonder.fsassignment.json")));
    }

    // The programs in the folder

    [Fact]
    public void The_programs_are_the_fsplc_files_in_the_folder_sorted_by_name_without_regard_to_case()
    {
        Touch("map", "chris.fsplc.json");
        Touch("map", "Anna.FSPLC.JSON");
        Touch("map", "bob.fsplc.json");
        Touch("map", "bob.fsplc.json.tmp");
        Touch("map", "notities.txt");
        Touch("map", "onder", "diep.fsplc.json");

        IReadOnlyList<GradeSubmission> programs = GradeFiles.Submissions(Path.Combine(_root, "map"), null);

        Assert.Equal(new[] { "Anna", "bob", "chris" }, programs.Select(p => p.Name));
        Assert.All(programs, program => Assert.True(File.Exists(program.Path)));
    }

    [Fact]
    public void The_program_next_to_the_scene_of_the_assignment_is_not_a_student()
    {
        string assignment = Touch("les", "sorteren.fsassignment.json");
        Touch("les", "sorteren.fsscene.json");
        Touch("les", "sorteren.fsplc.json");
        Touch("les", "anna.fsplc.json");

        IReadOnlyList<GradeSubmission> programs = GradeFiles.Submissions(Path.Combine(_root, "les"), assignment);

        Assert.Equal(new[] { "anna" }, programs.Select(p => p.Name));
    }
}

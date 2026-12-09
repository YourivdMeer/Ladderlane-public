using System.Text;
using FactorySim.Core.Assignments;

namespace FactorySim.Core.Tests.Assignments;

/// <summary>Plan 84 (B1): the report of a grading run, one row per student, in a CSV that a Dutch Excel opens.</summary>
public class GradeCsvTests
{
    private static readonly Assignment Assignment = AssignmentFixtures.FullAssignment();

    /// <summary>The outcome of a good run of the full test assignment: 15 low boxes at the end, nothing wrong, no falls, fast enough.</summary>
    private static RunOutcome Good(string? fault = null, int endHigh = 0) => new(
        new[] { new RemoverCounts("End remover", 15, endHigh, 0), new RemoverCounts("Lane remover", 0, 15, 0) },
        0, 120.0,
        new Dictionary<string, NeverObservation> { ["interlock"] = new("interlock", 14400, 0, null, Array.Empty<string>()) },
        fault);

    /// <summary>A student graded in both scenarios of the full assignment.</summary>
    private static SubmissionResult Graded(string name, RunOutcome first, RunOutcome? second = null) =>
        SubmissionResult.FromGrade(name, Grader.GradeAll(Assignment, new[] { first, second ?? Good() }));

    /// <summary>The cells of a report, read the way a spreadsheet does; a cell left open fails the test.</summary>
    private static List<List<string>> Parse(string csv)
    {
        Assert.Equal(0, csv.Count(c => c == '"') % 2);
        return GradeCsv.Read(csv);
    }

    // The layout: name, result, one cell per goal, the scenarios, the reason.
    private const int GoalColumn = 2;

    [Fact]
    public void The_header_has_the_student_the_result_every_goal_the_scenarios_and_the_reason()
    {
        List<List<string>> rows = Parse(GradeCsv.Write(Assignment, new[] { Graded("anna", Good()) }));

        Assert.Equal(new[] { "Leerling", "Uitslag", "low-at-end", "no-high-at-end", "no-falls", "speed", "interlock", "Nagekeken met", "Reden" }, rows[0]);
        Assert.Equal(2, rows.Count);
    }

    [Fact]
    public void A_student_who_passes_has_a_tick_for_every_goal_and_no_reason()
    {
        List<List<string>> rows = Parse(GradeCsv.Write(Assignment, new[] { Graded("anna", Good()) }));

        Assert.Equal("anna", rows[1][0]);
        Assert.Equal("Geslaagd", rows[1][1]);
        Assert.Equal(Enumerable.Repeat("✓", 5), rows[1].Skip(GoalColumn).Take(5));
        Assert.Equal(string.Empty, rows[1][^1]);
    }

    [Fact]
    public void A_student_who_fails_has_a_cross_for_the_goal_and_the_reason_of_the_grader_with_its_scenario()
    {
        // 3 high boxes at the end of the first scenario: "no-high-at-end" fails there, and the reason of the grader has a ';' in it.
        SubmissionResult student = Graded("bob", Good(endHigh: 3));
        List<List<string>> rows = Parse(GradeCsv.Write(Assignment, new[] { student }));

        Assert.Equal("Niet geslaagd", rows[1][1]);
        Assert.Equal(new[] { "✓", "✗", "✓", "✓", "✓" }, rows[1].Skip(GoalColumn).Take(5));
        string reason = rows[1][^1];
        Assert.StartsWith("no-high-at-end: ", reason);
        Assert.Contains("Scenario 1", reason);
        Assert.Contains("3 hoge dozen", reason);
        Assert.Contains(';', reason);
    }

    [Fact]
    public void A_cell_with_a_semicolon_a_quote_or_a_line_break_is_quoted_and_a_quote_is_doubled()
    {
        var student = new SubmissionResult("c;d \"x\"\ne", SubmissionStatus.DoesNotCompile, null, "regel 1; ‘x’");
        string csv = GradeCsv.Write(Assignment, new[] { student });

        Assert.Contains("\"c;d \"\"x\"\"\ne\"", csv);
        Assert.Equal("c;d \"x\"\ne", Parse(csv)[1][0]);
    }

    [Theory]
    [InlineData("=1+1")]
    [InlineData("+31")]
    [InlineData("-x")]
    [InlineData("@SUM(A1)")]
    public void A_name_that_a_spreadsheet_would_run_as_a_formula_is_written_as_text(string name)
    {
        string csv = GradeCsv.Write(Assignment, new[] { Graded(name, Good()) });

        Assert.Equal("'" + name, Parse(csv)[1][0]);
    }

    [Fact]
    public void A_student_whose_program_does_not_fit_does_not_compile_or_cannot_be_read_has_no_goals_and_says_why()
    {
        var results = new[]
        {
            new SubmissionResult("a", SubmissionStatus.DoesNotFit, null, "andere naam: IO.iStart -> IO.iGo"),
            new SubmissionResult("b", SubmissionStatus.DoesNotCompile, null, "PLC_PRG, regel 3: ‘x’ bestaat niet."),
            new SubmissionResult("c", SubmissionStatus.Unreadable, null, "Het bestand is geen JSON."),
        };

        List<List<string>> rows = Parse(GradeCsv.Write(Assignment, results));

        Assert.Equal(new[] { "Past niet", "Compileert niet", "Niet te lezen" }, rows.Skip(1).Select(row => row[1]));
        Assert.All(rows.Skip(1), row => Assert.Equal(Enumerable.Repeat(string.Empty, 5), row.Skip(GoalColumn).Take(5)));
        Assert.Equal("andere naam: IO.iStart -> IO.iGo", rows[1][^1]);
        Assert.Equal("PLC_PRG, regel 3: ‘x’ bestaat niet.", rows[2][^1]);
    }

    [Fact]
    public void The_scenarios_column_says_how_many_scenarios_or_that_the_practice_scenario_was_used()
    {
        List<List<string>> withGrading = Parse(GradeCsv.Write(Assignment, new[] { Graded("a", Good()) }));
        Assignment practiceOnly = Assignment with { Grading = null };
        var result = SubmissionResult.FromGrade("a", Grader.GradeAll(practiceOnly, new[] { Good() }));
        List<List<string>> withPractice = Parse(GradeCsv.Write(practiceOnly, new[] { result }));

        Assert.Equal("scenario’s: 2", withGrading[1][^2]);
        Assert.StartsWith("oefenscenario", withPractice[1][^2]);
    }

    [Fact]
    public void The_same_reason_for_several_goals_is_written_once_with_all_their_ids()
    {
        // A PLC in FOUT fails every goal for the same reason.
        List<List<string>> rows = Parse(GradeCsv.Write(Assignment, new[] { Graded("e", Good(fault: "R001")) }));

        string reason = rows[1][^1];
        Assert.Equal(1, reason.Split("FOUT").Length - 1);
        Assert.StartsWith("low-at-end, no-high-at-end, no-falls, speed, interlock: ", reason.Replace("Scenario 1: ", string.Empty));
    }

    [Fact]
    public void The_rows_are_sorted_by_name_without_regard_to_case_and_the_text_is_the_same_every_time()
    {
        SubmissionResult[] unsorted = { Graded("chris", Good()), Graded("Anna", Good()), Graded("bob", Good()), Graded("Anna2", Good()) };

        string first = GradeCsv.Write(Assignment, unsorted);
        string second = GradeCsv.Write(Assignment, unsorted.Reverse().ToArray());

        Assert.Equal(first, second);
        Assert.Equal(new[] { "Anna", "Anna2", "bob", "chris" }, Parse(first).Skip(1).Select(row => row[0]));
        Assert.DoesNotContain('\n', first.Replace("\r\n", string.Empty));
    }

    [Fact]
    public void Read_skips_a_byte_order_mark_and_accepts_a_last_row_without_a_line_end_and_empty_cells()
    {
        List<List<string>> rows = GradeCsv.Read("\uFEFFa;b;\r\n\"x;y\";;z");

        Assert.Equal(2, rows.Count);
        Assert.Equal(new[] { "a", "b", string.Empty }, rows[0]);
        Assert.Equal(new[] { "x;y", string.Empty, "z" }, rows[1]);
    }

    [Fact]
    public void Save_writes_utf8_with_a_byte_order_mark_so_that_excel_shows_the_ticks_and_the_quotes()
    {
        string folder = Path.Combine(Path.GetTempPath(), "fs-gradecsv-" + Guid.NewGuid().ToString("N"));
        string path = Path.Combine(folder, "map", "rapport.csv");
        try
        {
            string text = GradeCsv.Write(Assignment, new[] { Graded("anna", Good()) });

            GradeCsv.Save(path, text);

            byte[] bytes = File.ReadAllBytes(path);
            Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF }, bytes.Take(3));
            Assert.Equal(text, new UTF8Encoding(false).GetString(bytes, 3, bytes.Length - 3));
            Assert.Empty(Directory.GetFiles(Path.GetDirectoryName(path)!, "*.tmp"));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void Save_throws_when_the_report_is_open_in_another_program_and_leaves_no_loose_file_behind()
    {
        string folder = Path.Combine(Path.GetTempPath(), "fs-gradecsv-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        string path = Path.Combine(folder, "rapport.csv");
        File.WriteAllText(path, "oud");
        try
        {
            using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                Exception problem = Assert.ThrowsAny<Exception>(() => GradeCsv.Save(path, "nieuw"));
                Assert.True(problem is IOException or UnauthorizedAccessException, problem.GetType().Name);
            }

            Assert.Equal("oud", File.ReadAllText(path));
            Assert.Equal(new[] { path }, Directory.GetFiles(folder));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }
}

using System.Text;

namespace FactorySim.Core.Assignments;

/// <summary>
/// Plan 84: the report of a grading run, one row per student. The format is chosen for Excel on a Dutch Windows: cells are separated
/// by ';' (the list separator there, where ',' is the decimal sign), the file is UTF-8 with a byte order mark (without it Excel reads
/// it as ANSI and shows the ticks and the quotes wrong), lines end in CR LF, and a cell with a ';', a quote or a line break is quoted.
/// The text has nothing that differs from run to run (no date, no time, no path), and the rows are sorted, so the same
/// programs give the same bytes.
/// </summary>
/// <remarks>
/// Columns: the student, the result, one tick or cross per goal (empty when the program was not run), how it was graded, the reason.
/// A text that a spreadsheet would run as a formula (it starts with <c>=</c>, <c>+</c>, <c>-</c> or <c>@</c>) is written with a quote in
/// front, so a file name cannot make a program run in the teacher's Excel.
/// </remarks>
public static class GradeCsv
{
    public const char Separator = ';';
    public const string Tick = "✓";
    public const string Cross = "✗";
    private const string LineEnd = "\r\n";

    /// <summary>The report as text (without the byte order mark; <see cref="Save"/> adds it).</summary>
    public static string Write(Assignment assignment, IReadOnlyList<SubmissionResult> results)
    {
        var text = new StringBuilder();
        var header = new List<string> { Strings(AssignmentTexts.CsvStudent), Strings(AssignmentTexts.CsvResult) };
        header.AddRange(assignment.Goals.Select(goal => goal.Id));
        header.Add(Strings(AssignmentTexts.CsvScenarios));
        header.Add(Strings(AssignmentTexts.CsvReason));
        AppendRow(text, header);

        string how = assignment.HasGrading
            ? AssignmentTexts.Format(AssignmentTexts.CsvWithGrading, new object?[] { assignment.ScenariosToGrade.Count })
            : Strings(AssignmentTexts.CsvWithPractice);
        foreach (SubmissionResult result in results.OrderBy(r => r.Name, StringComparer.OrdinalIgnoreCase).ThenBy(r => r.Name, StringComparer.Ordinal))
        {
            var row = new List<string> { result.Name, StatusText(result) };
            if (result.Status == SubmissionStatus.Graded && result.Grade is { } grade)
            {
                IReadOnlyList<GoalSummary> goals = grade.PerGoal;
                row.AddRange(goals.Select(goal => goal.Passed ? Tick : Cross));
                row.Add(how);
                row.Add(FailureText(goals));
            }
            else
            {
                row.AddRange(assignment.Goals.Select(_ => string.Empty));
                row.Add(how);
                row.Add(result.Reason);
            }

            AppendRow(text, row);
        }

        return text.ToString();
    }

    /// <summary>The word for the result column: geslaagd, niet geslaagd, past niet, compileert niet or niet te lezen.</summary>
    public static string StatusText(SubmissionResult result) => Strings(result.Status switch
    {
        SubmissionStatus.DoesNotFit => AssignmentTexts.StatusDoesNotFit,
        SubmissionStatus.DoesNotCompile => AssignmentTexts.StatusDoesNotCompile,
        SubmissionStatus.Unreadable => AssignmentTexts.StatusUnreadable,
        _ => result.Passed ? AssignmentTexts.StatusPassed : AssignmentTexts.StatusFailed,
    });

    /// <summary>
    /// The goals that failed with their reasons; goals with the same reason (a PLC in FOUT fails all of them) are written together, with
    /// all their ids in front. Empty when every goal passed.
    /// </summary>
    private static string FailureText(IReadOnlyList<GoalSummary> goals)
    {
        var groups = new List<(string Reason, List<string> Ids)>();
        foreach (GoalSummary goal in goals.Where(goal => !goal.Passed))
        {
            (string Reason, List<string> Ids) group = groups.FirstOrDefault(g => g.Reason == goal.Reason);
            if (group.Ids is null)
            {
                group = (goal.Reason, new List<string>());
                groups.Add(group);
            }

            group.Ids.Add(goal.GoalId);
        }

        return string.Join(" | ", groups.Select(g =>
            AssignmentTexts.Format(AssignmentTexts.CsvGoalReason, new object?[] { string.Join(", ", g.Ids), g.Reason })));
    }

    /// <summary>
    /// Writes the report to a file: UTF-8 with a byte order mark, in a temporary file that then replaces the report, so a report that
    /// cannot be written (Excel has the old one open) is left as it was. Creates the folder. Throws an <see cref="IOException"/> or an
    /// <see cref="UnauthorizedAccessException"/> when it cannot be written.
    /// </summary>
    public static void Save(string path, string text)
    {
        string? folder = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!string.IsNullOrEmpty(folder))
        {
            Directory.CreateDirectory(folder);
        }

        string temporary = path + ".tmp";
        try
        {
            File.WriteAllText(temporary, text, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
            File.Move(temporary, path, overwrite: true);
        }
        catch
        {
            try
            {
                File.Delete(temporary);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // The report itself is the problem; a loose temporary file we cannot remove is not worth another message.
            }

            throw;
        }
    }

    /// <summary>
    /// Reads a report the way a spreadsheet does: cells between ';', a cell in quotes may hold ';', line breaks and doubled quotes, rows end
    /// in a line break. A byte order mark at the start is skipped. For the self-test and for whoever wants to process the report further.
    /// </summary>
    public static List<List<string>> Read(string csv)
    {
        var rows = new List<List<string>>();
        var row = new List<string>();
        var cell = new StringBuilder();
        bool quoted = false;
        int start = csv.Length > 0 && csv[0] == '\uFEFF' ? 1 : 0;
        for (int i = start; i < csv.Length; i++)
        {
            char c = csv[i];
            if (quoted)
            {
                if (c == '"' && i + 1 < csv.Length && csv[i + 1] == '"')
                {
                    cell.Append('"');
                    i++;
                }
                else if (c == '"')
                {
                    quoted = false;
                }
                else
                {
                    cell.Append(c);
                }
            }
            else if (c == '"')
            {
                quoted = true;
            }
            else if (c == Separator)
            {
                row.Add(cell.ToString());
                cell.Clear();
            }
            else if (c == '\r' || c == '\n')
            {
                if (c == '\r' && i + 1 < csv.Length && csv[i + 1] == '\n')
                {
                    i++;
                }

                row.Add(cell.ToString());
                cell.Clear();
                rows.Add(row);
                row = new List<string>();
            }
            else
            {
                cell.Append(c);
            }
        }

        if (cell.Length > 0 || row.Count > 0)
        {
            row.Add(cell.ToString());
            rows.Add(row);
        }

        return rows;
    }

    private static string Strings(string key) => AssignmentTexts.Format(key, Array.Empty<object?>());

    private static void AppendRow(StringBuilder text, IEnumerable<string> cells)
    {
        text.Append(string.Join(Separator, cells.Select(Cell)));
        text.Append(LineEnd);
    }

    private static string Cell(string value)
    {
        if (value.Length > 0 && value[0] is '=' or '+' or '-' or '@' or '\t' or '\r')
        {
            value = "'" + value;
        }

        return value.IndexOfAny(new[] { Separator, '"', '\r', '\n' }) < 0 ? value : "\"" + value.Replace("\"", "\"\"") + "\"";
    }
}

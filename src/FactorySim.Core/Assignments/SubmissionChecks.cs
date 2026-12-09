using FactorySim.Core.Iec;
using FactorySim.Core.Plc;
using FactorySim.Core.Scenes;

namespace FactorySim.Core.Assignments;

/// <summary>
/// Plan 84: the steps of a grading run before a program runs, as texts for the report: does its I/O fit the scene, does it
/// compile with the check of <em>Controleren</em>, can the file be read.
/// </summary>
public static class SubmissionChecks
{
    /// <summary>How many variables a line about differences names before it says how many more.</summary>
    private const int NamesShown = 4;

    /// <summary>
    /// Null when the program fits the scene, else what differs, with the names. A program that was never loaded in the app has no I/O
    /// (<paramref name="loaded"/> is null): then there is nothing to compare and the check of the program decides.
    /// </summary>
    public static string? FitProblem(IReadOnlyList<IoVariable>? loaded, IReadOnlyList<IoVariable> now)
    {
        if (loaded is null)
        {
            return null;
        }

        IoDiff diff = IoVariables.Diff(loaded, now);
        if (diff.IsEmpty)
        {
            return null;
        }

        var parts = new List<string>();
        Add(parts, AssignmentTexts.DoesNotFitGone, diff.Removed.Select(v => v.FullName));
        Add(parts, AssignmentTexts.DoesNotFitNew, diff.Added.Select(v => v.FullName));
        Add(parts, AssignmentTexts.DoesNotFitRenamed, diff.Renamed.Select(pair => $"{pair.Old.FullName} -> {pair.New.FullName}"));
        Add(parts, AssignmentTexts.DoesNotFitType, diff.TypeChanged.Select(pair => $"{pair.New.FullName} ({pair.Old.Type} -> {pair.New.Type})"));
        return AssignmentTexts.Format(AssignmentTexts.DoesNotFit, new object?[] { string.Join("; ", parts) });
    }

    /// <summary>The first error of the check with its place, and how many other errors there are.</summary>
    public static string CompileProblem(IReadOnlyList<IecDiagnostic> diagnostics)
    {
        List<IecDiagnostic> errors = diagnostics.Where(d => d.Severity == IecSeverity.Error).ToList();
        if (errors.Count == 0)
        {
            return AssignmentTexts.Format(AssignmentTexts.DoesNotCompile, new object?[] { string.Empty }).TrimEnd();
        }

        IecDiagnostic first = errors[0];
        string text = PlcCheck.HasPlace(first)
            ? AssignmentTexts.Format(AssignmentTexts.DoesNotCompilePlace, new object?[] { first.Origin.Pou, first.Origin.Line, IecMessages.Text(first) })
            : IecMessages.Text(first);
        return errors.Count == 1
            ? text
            : AssignmentTexts.Format(AssignmentTexts.DoesNotCompileMore, new object?[] { text, errors.Count - 1 });
    }

    /// <summary>Why a program file cannot be read, in the words of the reason of the file.</summary>
    public static string UnreadableProblem(PlcProjectException problem) =>
        AssignmentTexts.Format(AssignmentTexts.Unreadable, new object?[] { Localization.Strings.Or(problem.Key, problem.Message, problem.Args) });

    private static void Add(List<string> parts, string key, IEnumerable<string> names)
    {
        string[] all = names.ToArray();
        if (all.Length == 0)
        {
            return;
        }

        string shown = string.Join(", ", all.Take(NamesShown));
        if (all.Length > NamesShown)
        {
            shown = AssignmentTexts.Format(AssignmentTexts.DoesNotFitMore, new object?[] { shown, all.Length - NamesShown });
        }

        parts.Add(AssignmentTexts.Format(key, new object?[] { shown }));
    }
}

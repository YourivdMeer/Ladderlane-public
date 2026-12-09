namespace FactorySim.Core.Assignments;

/// <summary>
/// The result of one student in a grading run (plan 84): the name from the file name, how it came out and, for a program that ran, the grade.
/// </summary>
/// <param name="Name">The file name without <c>.fsplc.json</c>.</param>
/// <param name="Status">Graded, or why the program was not run.</param>
/// <param name="Grade">The grade of a program that ran; null for any other status.</param>
/// <param name="Reason">For a program that was not run: why, in the language of the app. Empty for a graded one (the grade has the reasons).</param>
public sealed record SubmissionResult(string Name, SubmissionStatus Status, AssignmentGrade? Grade, string Reason)
{
    /// <summary>True for a program that ran and met every goal in every scenario.</summary>
    public bool Passed => Status == SubmissionStatus.Graded && Grade is { Passed: true };

    /// <summary>The result of a program that ran.</summary>
    public static SubmissionResult FromGrade(string name, AssignmentGrade grade) =>
        new(name, SubmissionStatus.Graded, grade, string.Empty);

    public static SubmissionResult DoesNotFit(string name, string reason) => new(name, SubmissionStatus.DoesNotFit, null, reason);

    public static SubmissionResult DoesNotCompile(string name, string reason) => new(name, SubmissionStatus.DoesNotCompile, null, reason);

    public static SubmissionResult Unreadable(string name, string reason) => new(name, SubmissionStatus.Unreadable, null, reason);
}

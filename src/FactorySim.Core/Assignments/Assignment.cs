namespace FactorySim.Core.Assignments;

/// <summary>
/// An assignment (plan 83): a text, the goals, the scenario the student practices with and, optionally, the scenarios
/// that are graded with (other seeds, so a program that learned the practice sequence fails). Read and written by
/// <see cref="AssignmentFile"/>, graded by <see cref="Grader"/>.
/// </summary>
/// <param name="Title">The title the student sees.</param>
/// <param name="Text">The assignment text; may be empty.</param>
/// <param name="Goals">What the program has to do; at least one.</param>
/// <param name="Practice">The scenario of the practice run.</param>
/// <param name="Grading">The scenarios to grade with, or null for none (then <see cref="Practice"/> is graded).</param>
public sealed record Assignment(
    string Title,
    string Text,
    IReadOnlyList<AssignmentGoal> Goals,
    AssignmentScenario Practice,
    IReadOnlyList<AssignmentScenario>? Grading)
{
    /// <summary>True when the file has its own scenarios to grade with.</summary>
    public bool HasGrading => Grading is { Count: > 0 };

    /// <summary>
    /// What a grading run plays: the <see cref="Grading"/> scenarios, or only <see cref="Practice"/> without them
    /// (a report should say which, see <see cref="HasGrading"/>). The index in this list is the number of the scenario in a report.
    /// </summary>
    public IReadOnlyList<AssignmentScenario> ScenariosToGrade => HasGrading ? Grading! : new[] { Practice };
}

namespace FactorySim.Core.Assignments;

/// <summary>One thing wrong with an assignment: the key of the text that says it and the values for its placeholders.</summary>
/// <param name="Key">The key of the text, <c>assignment.reason.*</c> (see <see cref="AssignmentTexts"/>).</param>
/// <param name="Args">The values for the placeholders of that text.</param>
public sealed record AssignmentProblem(string Key, object?[] Args)
{
    /// <summary>The text in the language of the app.</summary>
    public string Text => AssignmentTexts.Format(Key, Args);
}

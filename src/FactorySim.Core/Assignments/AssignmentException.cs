namespace FactorySim.Core.Assignments;

/// <summary>
/// An assignment that cannot be read, or that does not fit its scene. <see cref="Text"/> says why in the language of the app;
/// <see cref="Message"/> has the key and the values, for the log. When a scene is checked, every problem is in <see cref="Problems"/>
/// and the first one is the key and text of the exception.
/// </summary>
public sealed class AssignmentException : Exception
{
    public AssignmentException(AssignmentProblem problem)
        : this(new[] { problem })
    {
    }

    public AssignmentException(IReadOnlyList<AssignmentProblem> problems)
        : base(Describe(problems))
    {
        Problems = problems;
    }

    public IReadOnlyList<AssignmentProblem> Problems { get; }

    /// <summary>The key of the first problem.</summary>
    public string Key => Problems[0].Key;

    /// <summary>The values for the placeholders of the first problem.</summary>
    public object?[] Args => Problems[0].Args;

    /// <summary>The first problem, in the language of the app.</summary>
    public string Text => Problems[0].Text;

    private static string Describe(IReadOnlyList<AssignmentProblem> problems) =>
        problems.Count == 0
            ? "The assignment has a problem."
            : string.Join("; ", problems.Select(p => p.Args.Length == 0 ? p.Key : $"{p.Key} ({string.Join(", ", p.Args)})"));
}

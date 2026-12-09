namespace FactorySim.Core.Assignments;

/// <summary>
/// The result for one goal in one run. The figures are there for a display ("12 van 20"); the reason is a key with its values, and
/// <see cref="Reason"/> is the text in the language of the app.
/// </summary>
/// <param name="GoalId">The id of the goal.</param>
/// <param name="Status">Passed, failed or (during a run) pending.</param>
/// <param name="Actual">What the run has now: items of the kinds, items fallen, items per minute, or ticks that broke a never goal.</param>
/// <param name="Limit">What the goal asks: the minimum of removed and throughput, the maximum of wrong and fallen, 0 for never.</param>
/// <param name="ReasonKey">The key of the text, <c>grade.*</c>.</param>
/// <param name="ReasonArgs">The values for its placeholders.</param>
public sealed record GoalResult(string GoalId, GoalStatus Status, double Actual, double Limit, string ReasonKey, object?[] ReasonArgs)
{
    public bool Passed => Status == GoalStatus.Passed;

    /// <summary>The reason in plain language, in the language of the app.</summary>
    public string Reason => AssignmentTexts.Format(ReasonKey, ReasonArgs);
}

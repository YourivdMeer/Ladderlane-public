namespace FactorySim.Core.Assignments;

/// <summary>One goal over all scenarios: it passed when it passed in every one (plan 83).</summary>
/// <param name="GoalId">The id of the goal.</param>
/// <param name="Passed">True when the goal passed in every scenario.</param>
/// <param name="Reason">When it failed: the reason in the first scenario it failed in, led by that scenario when there are several. When it passed: the reason itself (one scenario) or a sentence that it passed everywhere.</param>
/// <param name="ScenarioIndex">The first scenario the goal failed in, or null when it passed.</param>
public sealed record GoalSummary(string GoalId, bool Passed, string Reason, int? ScenarioIndex);

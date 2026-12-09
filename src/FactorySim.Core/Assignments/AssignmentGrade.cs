namespace FactorySim.Core.Assignments;

/// <summary>
/// The result of an assignment (plan 83): every scenario to grade with, graded. It passes when every goal passes in every scenario.
/// </summary>
/// <param name="Goals">The goals of the assignment, in order.</param>
/// <param name="Scenarios">One grade per scenario, in the order of <see cref="Assignment.ScenariosToGrade"/>.</param>
/// <param name="UsedPractice">True when the file has no scenarios of its own to grade with and the practice scenario was graded; a report should say so.</param>
public sealed record AssignmentGrade(IReadOnlyList<AssignmentGoal> Goals, IReadOnlyList<ScenarioGrade> Scenarios, bool UsedPractice)
{
    public bool Passed => Scenarios.All(scenario => scenario.Passed);

    /// <summary>One line per goal over all scenarios, in the order of the assignment.</summary>
    public IReadOnlyList<GoalSummary> PerGoal => Goals.Select((goal, index) => Summary(goal.Id, index)).ToArray();

    private GoalSummary Summary(string id, int goalIndex)
    {
        ScenarioGrade? failedIn = Scenarios.FirstOrDefault(scenario => !scenario.Goals[goalIndex].Passed);
        if (failedIn is not null)
        {
            string reason = failedIn.Goals[goalIndex].Reason;
            return new GoalSummary(id, false,
                Scenarios.Count > 1 ? AssignmentTexts.Format(AssignmentTexts.ScenarioPrefix, new object?[] { failedIn.Name, reason }) : reason,
                failedIn.Index);
        }

        return new GoalSummary(id, true,
            Scenarios.Count == 1
                ? Scenarios[0].Goals[goalIndex].Reason
                : AssignmentTexts.Format(AssignmentTexts.PassedEverywhere, new object?[] { Scenarios.Count }),
            null);
    }
}

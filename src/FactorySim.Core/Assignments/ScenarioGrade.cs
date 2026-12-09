namespace FactorySim.Core.Assignments;

/// <summary>The result of one scenario: a result for every goal.</summary>
/// <param name="Index">The place of the scenario in <see cref="Assignment.ScenariosToGrade"/>, from 0.</param>
/// <param name="Scenario">The scenario.</param>
/// <param name="Goals">One result per goal, in the order of the assignment.</param>
public sealed record ScenarioGrade(int Index, AssignmentScenario Scenario, IReadOnlyList<GoalResult> Goals)
{
    /// <summary>True when every goal passed.</summary>
    public bool Passed => Goals.All(goal => goal.Passed);

    /// <summary>The name in the file, or "Scenario 1", "Scenario 2", ... by position.</summary>
    public string Name => Scenario.Name ?? AssignmentTexts.Format(AssignmentTexts.ScenarioName, new object?[] { Index + 1 });
}

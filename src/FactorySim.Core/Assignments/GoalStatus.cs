namespace FactorySim.Core.Assignments;

/// <summary>How a goal stands (plan 83).</summary>
public enum GoalStatus
{
    /// <summary>The goal is met: for good, or at the end of a run.</summary>
    Passed,

    /// <summary>The goal is not met: for good, or at the end of a run.</summary>
    Failed,

    /// <summary>During a run: not decided yet. Never at the end of a run.</summary>
    Pending,
}

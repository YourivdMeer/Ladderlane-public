namespace FactorySim.Core.Assignments;

/// <summary>
/// What a <see cref="NeverWatch"/> saw of one never goal (plan 83): enough for the grader to say pass or fail and why.
/// </summary>
/// <param name="GoalId">The id of the goal.</param>
/// <param name="Ticks">Ticks that were looked at.</param>
/// <param name="ViolationTicks">Ticks in which more than one of the tags was on.</param>
/// <param name="FirstViolationTime">Simulation time of the first such tick, or null when there was none.</param>
/// <param name="TagsOnAtFirstViolation">The tags that were on in that first tick, in the order of the goal; empty without a violation.</param>
public sealed record NeverObservation(
    string GoalId,
    long Ticks,
    long ViolationTicks,
    double? FirstViolationTime,
    IReadOnlyList<string> TagsOnAtFirstViolation);

namespace FactorySim.Core.Assignments;

/// <summary>
/// One goal of an assignment (plan 83). The file has a field per type (<c>min</c> or <c>max</c>); here they are one
/// <see cref="Limit"/>, whose meaning follows <see cref="Kind"/>.
/// </summary>
/// <param name="Id">Short name of the goal, unique within the assignment; reports and the tab refer to it.</param>
/// <param name="Kind">What is asked.</param>
/// <param name="Text">What the student reads, one short sentence.</param>
/// <param name="Remover">Removed and wrong: the name of the remover in the scene.</param>
/// <param name="Kinds">Removed and wrong: which kinds of item count; empty means every kind (never empty for wrong).</param>
/// <param name="Limit">Removed: the minimum number of items. Wrong and fallen: the maximum. Throughput: the minimum per minute.</param>
/// <param name="Tags">Never: the tags of which at most one may be on at a time (two or more).</param>
public sealed record AssignmentGoal(
    string Id,
    GoalKind Kind,
    string Text,
    string? Remover = null,
    IReadOnlyList<ItemClass>? Kinds = null,
    double Limit = 0.0,
    IReadOnlyList<string>? Tags = null)
{
    /// <summary>The kinds that count; empty is every kind.</summary>
    public IReadOnlyList<ItemClass> Kinds { get; init; } = Kinds ?? Array.Empty<ItemClass>();

    /// <summary>The tags of a never goal; empty for the other types.</summary>
    public IReadOnlyList<string> Tags { get; init; } = Tags ?? Array.Empty<string>();
}

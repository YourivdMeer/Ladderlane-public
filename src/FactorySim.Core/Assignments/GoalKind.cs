namespace FactorySim.Core.Assignments;

/// <summary>The type of a goal of an assignment (plan 83).</summary>
public enum GoalKind
{
    /// <summary>A remover received at least <see cref="AssignmentGoal.Limit"/> items of the kinds.</summary>
    Removed,

    /// <summary>A remover received at most <see cref="AssignmentGoal.Limit"/> items of the kinds: the ones that should not be there.</summary>
    Wrong,

    /// <summary>At most <see cref="AssignmentGoal.Limit"/> items fell off the line.</summary>
    Fallen,

    /// <summary>The throughput of the whole run is at least <see cref="AssignmentGoal.Limit"/> items per minute.</summary>
    Throughput,

    /// <summary>At most one of the tags was on at the same time, in every tick.</summary>
    Never,
}

/// <summary>The names of the goal types in an assignment file.</summary>
public static class GoalKinds
{
    public static string Name(GoalKind kind) => kind switch
    {
        GoalKind.Removed => "removed",
        GoalKind.Wrong => "wrong",
        GoalKind.Fallen => "fallen",
        GoalKind.Throughput => "throughput",
        _ => "never",
    };

    /// <summary>Reads a name from <see cref="Name"/>, exactly as written (lowercase).</summary>
    public static bool TryParse(string? name, out GoalKind kind)
    {
        foreach (GoalKind candidate in Enum.GetValues<GoalKind>())
        {
            if (name == Name(candidate))
            {
                kind = candidate;
                return true;
            }
        }

        kind = default;
        return false;
    }
}

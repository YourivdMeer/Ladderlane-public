namespace FactorySim.Core.Scenes;

/// <summary>What changed between two lists of I/O variables, see <see cref="IoVariables.Diff"/>.</summary>
/// <param name="Added">Variables that are new.</param>
/// <param name="Removed">Variables that are gone.</param>
/// <param name="Renamed">The same signal of the same part under another name: old, then new.</param>
/// <param name="TypeChanged">The same variable with another type: old, then new.</param>
public sealed record IoDiff(
    IReadOnlyList<IoVariable> Added,
    IReadOnlyList<IoVariable> Removed,
    IReadOnlyList<(IoVariable Old, IoVariable New)> Renamed,
    IReadOnlyList<(IoVariable Old, IoVariable New)> TypeChanged)
{
    public bool IsEmpty => Added.Count + Removed.Count + Renamed.Count + TypeChanged.Count == 0;
}

using FactorySim.Core.Scenes;

namespace FactorySim.Core.Plc;

/// <summary>
/// Plan 65: what the scene changed since the I/O the program was last loaded against, as <see cref="IoChanges.Build"/> makes it: the
/// <see cref="IoDiff"/>, the marks per variable that exists now, and the variables that are gone with the lines where the program
/// uses them.
/// </summary>
public sealed class IoChangeSet
{
    private readonly Dictionary<IoVariable, IoMarks> _marks;
    private readonly Dictionary<IoVariable, IReadOnlyList<IoUse>> _renamedUses;

    internal IoChangeSet(
        IoDiff diff,
        IReadOnlyList<IoGone> gone,
        Dictionary<IoVariable, IoMarks> marks,
        Dictionary<IoVariable, IReadOnlyList<IoUse>> renamedUses)
    {
        Diff = diff;
        Gone = gone;
        _marks = marks;
        _renamedUses = renamedUses;
    }

    /// <summary>Nothing changed (or nothing was loaded yet).</summary>
    public static IoChangeSet Empty { get; } = new(
        new IoDiff(Array.Empty<IoVariable>(), Array.Empty<IoVariable>(), Array.Empty<(IoVariable, IoVariable)>(), Array.Empty<(IoVariable, IoVariable)>()),
        Array.Empty<IoGone>(),
        new Dictionary<IoVariable, IoMarks>(ReferenceEqualityComparer.Instance),
        new Dictionary<IoVariable, IReadOnlyList<IoUse>>(ReferenceEqualityComparer.Instance));

    public IoDiff Diff { get; }

    /// <summary>The variables that are gone, each with the places where the program uses it.</summary>
    public IReadOnlyList<IoGone> Gone { get; }

    public int NewCount => Diff.Added.Count;

    public int GoneCount => Gone.Count;

    public int RenamedCount => Diff.Renamed.Count;

    public int TypeChangedCount => Diff.TypeChanged.Count;

    public bool IsEmpty => Diff.IsEmpty;

    /// <summary>The marks of a variable that exists now (found by reference, as <see cref="IoVariables.Diff"/> returns them); none for another variable.</summary>
    public IoMarks MarksOf(IoVariable now) => _marks.GetValueOrDefault(now) ?? IoMarks.None;

    /// <summary>Where the program still uses the old name of a renamed variable (the one that exists now); empty for any other variable.</summary>
    public IReadOnlyList<IoUse> UsesOfRenamed(IoVariable now) => _renamedUses.GetValueOrDefault(now) ?? Array.Empty<IoUse>();
}

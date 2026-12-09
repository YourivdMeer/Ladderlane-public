namespace FactorySim.Core.Assignments;

/// <summary>
/// What a run came to, in the figures the <see cref="Grader"/> needs (plan 83). Plain data, so the grader takes made-up figures in a test,
/// the figures of a finished run (plan 84, without a window) and those of a run in progress (the tab of an assignment) alike.
/// </summary>
/// <param name="Removers">What each remover of the scene received.</param>
/// <param name="Fallen">Items that left the line.</param>
/// <param name="RunTime">Simulation seconds the run lasted so far.</param>
/// <param name="Never">What was seen of the never goals, by goal id (see <see cref="NeverWatch"/>).</param>
/// <param name="PlcFault">The code of the fault when the PLC went into FOUT (watchdog, division by zero), else null.</param>
public sealed record RunOutcome(
    IReadOnlyList<RemoverCounts> Removers,
    int Fallen,
    double RunTime,
    IReadOnlyDictionary<string, NeverObservation> Never,
    string? PlcFault = null)
{
    /// <summary>Items removed by all removers.</summary>
    public int Removed => Removers.Sum(remover => remover.Total);

    /// <summary>Removed items per minute over the whole run time; 0 for a run without time.</summary>
    public double PerMinute => RunTime > 0.0 ? Removed * 60.0 / RunTime : 0.0;

    /// <summary>What the named remover received; nothing for a name the run does not know.</summary>
    public RemoverCounts Remover(string? name) =>
        Removers.FirstOrDefault(remover => string.Equals(remover.Name, name, StringComparison.Ordinal)) ?? new RemoverCounts(name ?? string.Empty, 0, 0, 0);

    /// <summary>The outcome of a run from the production figures, the watch of its never goals and the fault of the PLC, if any.</summary>
    public static RunOutcome From(ProductionStats stats, NeverWatch? watch = null, string? plcFault = null) =>
        new(
            stats.Removers.Select(remover => new RemoverCounts(remover.Name, remover.Low, remover.High, remover.Other)).ToArray(),
            stats.FallenCount,
            stats.RunTime,
            watch?.Snapshot() ?? new Dictionary<string, NeverObservation>(),
            plcFault);
}

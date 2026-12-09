namespace FactorySim.Core.Assignments;

/// <summary>
/// One run of the scene (plan 83): the practice scenario of the student or one to grade with.
/// </summary>
/// <param name="Seed">The seed of the emitters, 1 to 999 like the <c>seed</c> setting of an emitter; with several emitters see the runner.</param>
/// <param name="Duration">Simulation seconds the run lasts.</param>
/// <param name="Start">True: press the Start button of the operator panel after 1 s (a scene with the fixed panel); nothing happens for a scene without.</param>
/// <param name="Name">A name for the report, or null for "scenario 1", "scenario 2", ...</param>
public sealed record AssignmentScenario(int Seed, double Duration, bool Start = true, string? Name = null)
{
    /// <summary>The lowest seed an emitter has in the editor.</summary>
    public const int MinSeed = 1;

    /// <summary>The highest seed an emitter has in the editor.</summary>
    public const int MaxSeed = 999;

    /// <summary>The longest run a file may ask for, in simulation seconds.</summary>
    public const double MaxDuration = 3600.0;

    /// <summary>When the Start button is pressed in a run with <see cref="Start"/>, in simulation seconds (plan 84 fixed the pulse of it).</summary>
    public const double StartAt = 1.0;

    /// <summary>How long the Start button stays pressed, in simulation seconds: long enough for a PLC that scans every tick, short enough to be a press.</summary>
    public const double StartPulse = 0.3;
}

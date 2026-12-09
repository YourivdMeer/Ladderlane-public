namespace FactorySim.Core.Iec;

/// <summary>
/// A function block after binding, once for the block and not once per instance (plan 76). <see cref="Slots"/> are the external symbols
/// (slots 0 to <see cref="ExternalCount"/> - 1, the same as in every program) followed by the variables of the block, with the variables of
/// the instances inside it laid out behind their place. An instance lays out a copy of those variables after its own place in the slots of the
/// program or block it is declared in; the body reaches them through a frame base (see <see cref="BoundBlockCall"/>).
/// </summary>
public sealed record BoundFunctionBlock(string Name, IecOrigin Origin, int ExternalCount, IReadOnlyList<VariableSlot> Slots, IReadOnlyList<BoundStatement> Body)
{
    /// <summary>The <c>VAR_TEMP</c> variables: they get their start value again at the start of every call.</summary>
    public IReadOnlyList<VariableSlot> Temps { get; init; } = Array.Empty<VariableSlot>();

    /// <summary>Plan 79: the standard block this layout stands for. Its behaviour is C# code (<see cref="StandardBlock"/>) and <see cref="Body"/> is empty; null for a block of the project.</summary>
    public StandardBlock? Native { get; init; }
}

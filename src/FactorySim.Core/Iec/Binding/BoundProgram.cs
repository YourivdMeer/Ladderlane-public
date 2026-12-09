namespace FactorySim.Core.Iec;

/// <summary>A program after binding: its slots (the external symbols first) and its statements.</summary>
public sealed record BoundProgram(string Name, IecOrigin Origin, int ExternalCount, IReadOnlyList<VariableSlot> Slots, IReadOnlyList<BoundStatement> Body)
{
    /// <summary>The <c>VAR_TEMP</c> variables: they get their start value again at the start of every scan.</summary>
    public IReadOnlyList<VariableSlot> Temps { get; init; } = Array.Empty<VariableSlot>();
}

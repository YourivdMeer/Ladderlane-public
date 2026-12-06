namespace FactorySim.Core.Iec;

/// <summary>A program after binding: its slots (the external symbols first) and its statements.</summary>
public sealed record BoundProgram(string Name, IecOrigin Origin, int ExternalCount, IReadOnlyList<VariableSlot> Slots, IReadOnlyList<BoundStatement> Body);

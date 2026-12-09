namespace FactorySim.Core.Iec;

/// <summary>Statements that stand for one: the assignment of a whole structure is the assignment of every field (plan 77).</summary>
public sealed record BoundSequence(IecOrigin Origin, IReadOnlyList<BoundStatement> Statements) : BoundStatement(Origin);

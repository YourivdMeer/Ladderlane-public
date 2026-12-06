namespace FactorySim.Core.Iec;

/// <summary>A <c>REPEAT ... UNTIL</c> loop.</summary>
public sealed record BoundRepeat(IecOrigin Origin, IReadOnlyList<BoundStatement> Body, BoundExpression Until) : BoundStatement(Origin);

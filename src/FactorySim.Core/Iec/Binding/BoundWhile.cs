namespace FactorySim.Core.Iec;

/// <summary>A <c>WHILE</c> loop.</summary>
public sealed record BoundWhile(IecOrigin Origin, BoundExpression Condition, IReadOnlyList<BoundStatement> Body) : BoundStatement(Origin);

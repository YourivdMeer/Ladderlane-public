namespace FactorySim.Core.Iec;

/// <summary>A <c>CASE</c> statement on a whole number.</summary>
public sealed record BoundCase(IecOrigin Origin, BoundExpression Selector, IReadOnlyList<BoundCaseBranch> Branches, IReadOnlyList<BoundStatement>? ElseBody) : BoundStatement(Origin);

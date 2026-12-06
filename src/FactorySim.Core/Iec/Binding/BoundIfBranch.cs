namespace FactorySim.Core.Iec;

/// <summary>The <c>IF</c> or an <c>ELSIF</c> after binding.</summary>
public sealed record BoundIfBranch(IecOrigin Origin, BoundExpression Condition, IReadOnlyList<BoundStatement> Body);

namespace FactorySim.Core.Iec;

/// <summary>A <c>FOR</c> loop; the bounds and the step are already in the type of the counter. <see cref="Step"/> is null without <c>BY</c> (the step is 1).</summary>
public sealed record BoundFor(IecOrigin Origin, VariableSlot Counter, BoundExpression From, BoundExpression To, BoundExpression? Step, IReadOnlyList<BoundStatement> Body) : BoundStatement(Origin);

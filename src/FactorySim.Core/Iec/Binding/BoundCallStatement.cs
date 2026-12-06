namespace FactorySim.Core.Iec;

/// <summary>A call used as a statement; its value is dropped.</summary>
public sealed record BoundCallStatement(IecOrigin Origin, BoundExpression Call) : BoundStatement(Origin);

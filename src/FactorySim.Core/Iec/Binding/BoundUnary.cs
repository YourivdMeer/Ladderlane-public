namespace FactorySim.Core.Iec;

/// <summary><c>-x</c>, <c>+x</c> or <c>NOT x</c>; <see cref="Operator"/> is <c>-</c>, <c>+</c> or <c>NOT</c>.</summary>
public sealed record BoundUnary(IecOrigin Origin, IecType Type, string Operator, BoundExpression Operand) : BoundExpression(Origin, Type);

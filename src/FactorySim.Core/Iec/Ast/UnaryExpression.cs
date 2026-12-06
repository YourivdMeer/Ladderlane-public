namespace FactorySim.Core.Iec;

/// <summary>A prefix operator: <c>-</c>, <c>+</c> or <c>NOT</c> (in capitals).</summary>
public sealed record UnaryExpression(IecOrigin Origin, string Operator, Expression Operand) : Expression(Origin);

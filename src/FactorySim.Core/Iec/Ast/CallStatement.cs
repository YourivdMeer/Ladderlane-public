namespace FactorySim.Core.Iec;

/// <summary>A call used as a statement, <c>tonPush(IN := b, PT := T#3s);</c>.</summary>
public sealed record CallStatement(IecOrigin Origin, CallExpression Call) : Statement(Origin);

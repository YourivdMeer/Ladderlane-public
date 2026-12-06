namespace FactorySim.Core.Iec;

/// <summary>A call of a standard function. A conversion function is a <see cref="BoundConversion"/> instead.</summary>
public sealed record BoundCall(IecOrigin Origin, IecType Type, StandardFunction Function, IReadOnlyList<BoundExpression> Arguments) : BoundExpression(Origin, Type);

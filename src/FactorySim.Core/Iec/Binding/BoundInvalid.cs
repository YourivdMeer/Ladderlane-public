namespace FactorySim.Core.Iec;

/// <summary>Where an expression could not be bound. A message says why; the type is <see cref="IecType.Unknown"/> so nothing else is reported about it.</summary>
public sealed record BoundInvalid(IecOrigin Origin) : BoundExpression(Origin, IecType.Unknown);

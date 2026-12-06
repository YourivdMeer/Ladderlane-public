namespace FactorySim.Core.Iec;

/// <summary>A fixed value. <see cref="Value"/> is a <see cref="bool"/>, a <see cref="long"/> (whole numbers, bit rows, TIME in milliseconds) or a <see cref="double"/>.</summary>
public sealed record BoundConstant(IecOrigin Origin, IecType Type, object Value) : BoundExpression(Origin, Type);

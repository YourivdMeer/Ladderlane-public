namespace FactorySim.Core.Iec;

/// <summary>A value brought into another type, written by the user (<c>DINT_TO_INT</c>) or added by the binder where a type widens or narrows.</summary>
public sealed record BoundConversion(IecOrigin Origin, IecType Type, BoundExpression Operand) : BoundExpression(Origin, Type);

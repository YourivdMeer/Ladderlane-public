namespace FactorySim.Core.Iec;

/// <summary>An infix operator on two operands that already have the same type (see <see cref="BoundConversion"/>); a comparison gives BOOL. For TIME calculations the operands may differ (<c>TIME * INT</c>).</summary>
public sealed record BoundBinary(IecOrigin Origin, IecType Type, string Operator, BoundExpression Left, BoundExpression Right) : BoundExpression(Origin, Type);

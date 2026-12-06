namespace FactorySim.Core.Iec;

/// <summary>A variable, by its slot.</summary>
public sealed record BoundVariable(IecOrigin Origin, IecType Type, VariableSlot Slot) : BoundExpression(Origin, Type);

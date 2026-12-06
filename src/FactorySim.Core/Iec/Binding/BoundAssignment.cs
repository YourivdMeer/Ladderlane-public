namespace FactorySim.Core.Iec;

/// <summary><c>target := value;</c> with the value already in the type of the target.</summary>
public sealed record BoundAssignment(IecOrigin Origin, VariableSlot Target, BoundExpression Value) : BoundStatement(Origin);

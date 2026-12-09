namespace FactorySim.Core.Iec;

/// <summary>
/// <c>a[i] := value;</c> or <c>w.3 := value;</c> (plan 78): an assignment to an element with an index worked out while the program runs, or to one bit of a variable. The
/// meaning of <see cref="Slot"/>, <see cref="Indices"/> and <see cref="Bit"/> is that of <see cref="BoundAccess"/>; <see cref="TargetType"/> is the type of the place
/// (<c>BOOL</c> for a bit), the type <see cref="Value"/> is in.
/// </summary>
public sealed record BoundAccessAssignment(IecOrigin Origin, IecType TargetType, VariableSlot Slot, IReadOnlyList<BoundIndex> Indices, int? Bit, BoundExpression Value) : BoundStatement(Origin);

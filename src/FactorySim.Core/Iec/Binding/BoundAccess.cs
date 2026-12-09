namespace FactorySim.Core.Iec;

/// <summary>
/// An element of an array with an index that is worked out while the program runs, and/or one bit of a whole number (plan 78). <see cref="Slot"/> is the place the
/// access starts from: the element that has every index at its lowest value (<c>a[1]</c> for <c>a[i]</c>), or the variable itself. <see cref="Bit"/> is the number of the
/// bit (<c>w.3</c>), or null; the type is then <c>BOOL</c>.
/// </summary>
public sealed record BoundAccess(IecOrigin Origin, IecType Type, VariableSlot Slot, IReadOnlyList<BoundIndex> Indices, int? Bit) : BoundExpression(Origin, Type);

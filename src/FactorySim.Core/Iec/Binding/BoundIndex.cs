namespace FactorySim.Core.Iec;

/// <summary>
/// One index of an array element that is worked out while the program runs (plan 78). The element is at the slot of the first element plus
/// <c>(value - Low) * Stride</c>; a value outside <c>Low..High</c> stops the PLC. <see cref="Stride"/> is counted in slots, so an element that is a structure (with its
/// fields behind it) is stepped over as a whole. <see cref="Display"/> is the array with all its bounds, <c>m[1..2, 5..6]</c>, for the message.
/// </summary>
public sealed record BoundIndex(IecOrigin Origin, BoundExpression Value, long Low, long High, int Stride, string Display);

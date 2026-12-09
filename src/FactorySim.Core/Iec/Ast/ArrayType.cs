namespace FactorySim.Core.Iec;

/// <summary>
/// <c>ARRAY [1..5, 0..2] OF INT</c> (plan 78): one to three dimensions with fixed bounds, and the type of an element. The bounds are expressions that must
/// be fixed whole numbers; the binder works them out.
/// </summary>
public sealed record ArrayType(IecOrigin Origin, IReadOnlyList<ArrayDimension> Dimensions, TypeNode Element) : TypeNode(Origin);

/// <summary>One dimension of an array: <c>1..5</c>.</summary>
public sealed record ArrayDimension(IecOrigin Origin, Expression Low, Expression High) : AstNode(Origin);

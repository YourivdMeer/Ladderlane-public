namespace FactorySim.Core.Iec;

/// <summary>
/// A name with an index or a bit (plan 78): <c>a[2]</c>, <c>m[i, 3].x</c>, <c>IO.nSpeed.3</c>. A name without either stays a <see cref="NameExpression"/>.
/// <see cref="Bit"/> is the number after a last point, or null.
/// </summary>
public sealed record AccessExpression(IecOrigin Origin, IReadOnlyList<NameSegment> Segments, int? Bit) : Expression(Origin);

/// <summary>One name of an <see cref="AccessExpression"/> with its index values (<c>[i, 3]</c>), or null without them.</summary>
public sealed record NameSegment(IecOrigin Origin, string Name, IReadOnlyList<Expression>? Indices) : AstNode(Origin);

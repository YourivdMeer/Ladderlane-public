namespace FactorySim.Core.Iec;

/// <summary>One value (<c>3</c>) or range (<c>1..5</c>) of a <c>CASE</c> branch; <see cref="To"/> is null for a single value.</summary>
public sealed record CaseLabel(IecOrigin Origin, Expression From, Expression? To) : AstNode(Origin);

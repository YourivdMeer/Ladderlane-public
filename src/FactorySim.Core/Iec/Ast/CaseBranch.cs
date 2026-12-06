namespace FactorySim.Core.Iec;

/// <summary>The labels of a <c>CASE</c> branch (<c>1, 3..5:</c>) and its statements.</summary>
public sealed record CaseBranch(IecOrigin Origin, IReadOnlyList<CaseLabel> Labels, IReadOnlyList<Statement> Body) : AstNode(Origin);

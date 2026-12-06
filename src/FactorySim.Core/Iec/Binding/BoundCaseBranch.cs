namespace FactorySim.Core.Iec;

/// <summary>One branch of a <c>CASE</c> with its fixed labels.</summary>
public sealed record BoundCaseBranch(IecOrigin Origin, IReadOnlyList<BoundCaseLabel> Labels, IReadOnlyList<BoundStatement> Body);

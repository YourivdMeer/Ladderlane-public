namespace FactorySim.Core.Iec;

/// <summary>An <c>IF</c> statement; <see cref="ElseBody"/> is null without <c>ELSE</c>.</summary>
public sealed record BoundIf(IecOrigin Origin, IReadOnlyList<BoundIfBranch> Branches, IReadOnlyList<BoundStatement>? ElseBody) : BoundStatement(Origin);

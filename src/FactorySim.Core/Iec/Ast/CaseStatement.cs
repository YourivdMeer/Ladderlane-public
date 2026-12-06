namespace FactorySim.Core.Iec;

/// <summary><c>CASE … OF … ELSE … END_CASE</c>; <see cref="ElseBody"/> is null without <c>ELSE</c>.</summary>
public sealed record CaseStatement(IecOrigin Origin, Expression Selector, IReadOnlyList<CaseBranch> Branches, IReadOnlyList<Statement>? ElseBody) : Statement(Origin);

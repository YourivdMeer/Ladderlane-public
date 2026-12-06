namespace FactorySim.Core.Iec;

/// <summary><c>IF … ELSIF … ELSE … END_IF</c>. The first branch is the <c>IF</c>; <see cref="ElseBody"/> is null without <c>ELSE</c>.</summary>
public sealed record IfStatement(IecOrigin Origin, IReadOnlyList<IfBranch> Branches, IReadOnlyList<Statement>? ElseBody) : Statement(Origin);

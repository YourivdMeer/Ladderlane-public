namespace FactorySim.Core.Iec;

/// <summary><c>FOR i := from TO to BY step DO … END_FOR</c>; <see cref="Step"/> is null without <c>BY</c>.</summary>
public sealed record ForStatement(IecOrigin Origin, NameExpression Counter, Expression From, Expression To, Expression? Step, IReadOnlyList<Statement> Body) : Statement(Origin);

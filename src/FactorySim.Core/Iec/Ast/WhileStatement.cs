namespace FactorySim.Core.Iec;

/// <summary><c>WHILE condition DO … END_WHILE</c>.</summary>
public sealed record WhileStatement(IecOrigin Origin, Expression Condition, IReadOnlyList<Statement> Body) : Statement(Origin);

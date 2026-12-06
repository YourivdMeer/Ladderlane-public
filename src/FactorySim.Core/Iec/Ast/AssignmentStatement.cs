namespace FactorySim.Core.Iec;

/// <summary><c>target := value;</c>. The target is a <see cref="NameExpression"/> or an <see cref="UnsupportedExpression"/>.</summary>
public sealed record AssignmentStatement(IecOrigin Origin, Expression Target, Expression Value) : Statement(Origin);

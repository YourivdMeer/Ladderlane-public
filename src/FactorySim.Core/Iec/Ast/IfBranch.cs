namespace FactorySim.Core.Iec;

/// <summary>The <c>IF</c> or an <c>ELSIF</c> with its condition and statements.</summary>
public sealed record IfBranch(IecOrigin Origin, Expression Condition, IReadOnlyList<Statement> Body) : AstNode(Origin);

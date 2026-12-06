namespace FactorySim.Core.Iec;

/// <summary><c>REPEAT … UNTIL condition END_REPEAT</c>.</summary>
public sealed record RepeatStatement(IecOrigin Origin, IReadOnlyList<Statement> Body, Expression Until) : Statement(Origin);

namespace FactorySim.Core.Iec;

/// <summary>A number, <c>TRUE</c>/<c>FALSE</c>, a time or a text, as the lexer read it.</summary>
public sealed record LiteralExpression(IecOrigin Origin, Token Token) : Expression(Origin);

namespace FactorySim.Core.Iec;

/// <summary>An infix operator, in capitals where it is a word: <c>+ - * / MOD ** = &lt;&gt; &lt; &gt; &lt;= &gt;= AND XOR OR</c>. <c>&amp;</c> is <c>AND</c>.</summary>
public sealed record BinaryExpression(IecOrigin Origin, string Operator, Expression Left, Expression Right) : Expression(Origin);

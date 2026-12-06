namespace FactorySim.Core.Iec;

/// <summary>A call, <c>f(a, b)</c> or <c>f(x := a, y =&gt; b)</c>. Which function or block it is, the binder decides.</summary>
public sealed record CallExpression(IecOrigin Origin, NameExpression Target, IReadOnlyList<CallArgument> Arguments) : Expression(Origin);

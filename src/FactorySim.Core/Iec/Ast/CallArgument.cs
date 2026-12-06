namespace FactorySim.Core.Iec;

/// <summary>One argument of a call. <see cref="Name"/> is set for <c>x := a</c> and <c>y =&gt; b</c>; <see cref="IsOutput"/> for the second.</summary>
public sealed record CallArgument(IecOrigin Origin, string? Name, bool IsOutput, Expression Value) : AstNode(Origin);

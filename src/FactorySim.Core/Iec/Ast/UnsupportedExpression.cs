namespace FactorySim.Core.Iec;

/// <summary>
/// A construct the built-in PLC does not support, seen in an expression or as the target of an assignment: <c>^</c>,
/// <c>[]</c> (an index), <c>bit access</c> or a <c>direct address</c>. The binder turns it into an <c>N</c> message.
/// </summary>
public sealed record UnsupportedExpression(IecOrigin Origin, string Construct) : Expression(Origin);

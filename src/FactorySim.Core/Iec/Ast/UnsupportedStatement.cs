namespace FactorySim.Core.Iec;

/// <summary>A statement the built-in PLC does not support, such as <c>CONTINUE</c>. The binder turns it into an <c>N</c> message.</summary>
public sealed record UnsupportedStatement(IecOrigin Origin, string Construct) : Statement(Origin);

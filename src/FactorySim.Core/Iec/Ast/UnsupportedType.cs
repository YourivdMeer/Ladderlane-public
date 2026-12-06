namespace FactorySim.Core.Iec;

/// <summary>
/// A type the built-in PLC does not support, skipped as a whole: <c>ARRAY</c>, <c>STRUCT</c>, <c>POINTER TO</c>,
/// <c>REFERENCE TO</c> or an enumeration in parentheses. The variable keeps its name.
/// </summary>
public sealed record UnsupportedType(IecOrigin Origin, string Construct) : TypeNode(Origin);

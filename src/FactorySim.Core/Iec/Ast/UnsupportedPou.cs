namespace FactorySim.Core.Iec;

/// <summary>
/// A unit the built-in PLC does not support, skipped up to its <c>END_…</c>: <c>FUNCTION</c>, <c>FUNCTION_BLOCK</c>,
/// <c>TYPE</c>, <c>METHOD</c>, <c>PROPERTY</c> or <c>INTERFACE</c>.
/// </summary>
public sealed record UnsupportedPou(IecOrigin Origin, string Name, string Construct) : PouNode(Origin, Name);

namespace FactorySim.Core.Iec;

/// <summary>
/// A unit the built-in PLC does not support, skipped up to its <c>END_…</c>: <c>METHOD</c>, <c>PROPERTY</c> or <c>INTERFACE</c>. (A <c>FUNCTION_BLOCK</c> is a
/// <see cref="FunctionBlockPou"/> since plan 76, a <c>FUNCTION</c> a <see cref="FunctionPou"/> and a <c>TYPE</c> a <see cref="TypePou"/> since plan 77.)
/// </summary>
public sealed record UnsupportedPou(IecOrigin Origin, string Name, string Construct) : PouNode(Origin, Name);

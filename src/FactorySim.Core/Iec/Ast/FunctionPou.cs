namespace FactorySim.Core.Iec;

/// <summary>
/// A <c>FUNCTION</c> (plan 77): <c>FUNCTION Max3 : INT</c>, its variable blocks (<c>VAR_INPUT</c>, <c>VAR</c>) and its statements. The value of a call is what
/// the body assigns to the name of the function. A function keeps nothing between calls.
/// </summary>
public sealed record FunctionPou(IecOrigin Origin, string Name, TypeNode ReturnType, IReadOnlyList<VariableBlock> Blocks, IReadOnlyList<Statement> Body) : PouNode(Origin, Name);

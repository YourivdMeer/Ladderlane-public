namespace FactorySim.Core.Iec;

/// <summary>
/// A <c>FUNCTION_BLOCK</c> (plan 76): its variable blocks (<c>VAR_INPUT</c>, <c>VAR_OUTPUT</c>, <c>VAR_IN_OUT</c>, <c>VAR</c>, <c>VAR_TEMP</c>)
/// and its statements. A program uses it through an instance, a variable whose type is the name of the block.
/// </summary>
public sealed record FunctionBlockPou(IecOrigin Origin, string Name, IReadOnlyList<VariableBlock> Blocks, IReadOnlyList<Statement> Body) : PouNode(Origin, Name);

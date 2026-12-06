namespace FactorySim.Core.Iec;

/// <summary>A text of ST: the programs and unsupported units in it, and the <c>VAR_GLOBAL</c> blocks that stand outside a program.</summary>
public sealed record StUnit(IecOrigin Origin, IReadOnlyList<PouNode> Pous, IReadOnlyList<VariableBlock> GlobalBlocks) : AstNode(Origin);

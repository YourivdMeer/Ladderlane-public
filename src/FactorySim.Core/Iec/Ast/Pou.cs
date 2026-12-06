namespace FactorySim.Core.Iec;

/// <summary>A <c>PROGRAM</c>: its variable blocks and its statements. The name is empty for a text without a <c>PROGRAM</c> line and without a given name.</summary>
public sealed record Pou(IecOrigin Origin, string Name, IReadOnlyList<VariableBlock> Blocks, IReadOnlyList<Statement> Body) : PouNode(Origin, Name);

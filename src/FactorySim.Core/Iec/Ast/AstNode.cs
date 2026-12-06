namespace FactorySim.Core.Iec;

/// <summary>
/// The base of every node of the syntax tree. <see cref="Origin"/> is where the node starts: its first token. The length
/// runs to the end of its last token when both are on one line, and is just the first token otherwise.
/// Comments and pragmas are not in the tree.
/// </summary>
public abstract record AstNode(IecOrigin Origin);

namespace FactorySim.Core.Iec;

/// <summary>A <c>VAR … END_VAR</c> block. <c>a, b : INT;</c> is two declarations.</summary>
public sealed record VariableBlock(
    IecOrigin Origin,
    VarKind Kind,
    bool IsConstant,
    bool IsRetain,
    bool IsPersistent,
    IReadOnlyList<VariableDeclaration> Variables) : AstNode(Origin);

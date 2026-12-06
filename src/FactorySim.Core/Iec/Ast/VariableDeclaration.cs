namespace FactorySim.Core.Iec;

/// <summary>One variable: <c>nStep : INT := 0;</c>. <see cref="Address"/> holds the text of <c>AT %IX0.0</c>, or null.</summary>
public sealed record VariableDeclaration(IecOrigin Origin, string Name, TypeNode Type, Expression? Initial, string? Address) : AstNode(Origin);

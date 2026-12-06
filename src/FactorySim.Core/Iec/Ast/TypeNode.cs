namespace FactorySim.Core.Iec;

/// <summary>The type of a variable.</summary>
public abstract record TypeNode(IecOrigin Origin) : AstNode(Origin);

namespace FactorySim.Core.Iec;

/// <summary>An expression.</summary>
public abstract record Expression(IecOrigin Origin) : AstNode(Origin);

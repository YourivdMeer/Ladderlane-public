namespace FactorySim.Core.Iec;

/// <summary>A statement.</summary>
public abstract record Statement(IecOrigin Origin) : AstNode(Origin);

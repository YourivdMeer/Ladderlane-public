namespace FactorySim.Core.Iec;

/// <summary>A program, or something the built-in PLC skips.</summary>
public abstract record PouNode(IecOrigin Origin, string Name) : AstNode(Origin);

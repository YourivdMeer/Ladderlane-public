namespace FactorySim.Core.Iec;

/// <summary><c>RETURN;</c>: ends the program for this scan.</summary>
public sealed record ReturnStatement(IecOrigin Origin) : Statement(Origin);

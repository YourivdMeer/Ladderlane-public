namespace FactorySim.Core.Iec;

/// <summary><c>EXIT;</c> inside a loop.</summary>
public sealed record BoundExit(IecOrigin Origin) : BoundStatement(Origin);

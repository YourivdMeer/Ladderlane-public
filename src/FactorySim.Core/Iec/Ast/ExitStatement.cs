namespace FactorySim.Core.Iec;

/// <summary><c>EXIT;</c>: leaves the innermost loop.</summary>
public sealed record ExitStatement(IecOrigin Origin) : Statement(Origin);

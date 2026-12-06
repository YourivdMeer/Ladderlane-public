namespace FactorySim.Core.Iec;

/// <summary>What one scan did: how many steps it took and, when it did not finish, the message that says why.</summary>
public sealed record ScanResult(bool Completed, long Steps, IecDiagnostic? Error);

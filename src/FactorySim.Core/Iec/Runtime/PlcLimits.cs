namespace FactorySim.Core.Iec;

/// <summary>What one scan may use before the watchdog stops the PLC.</summary>
public sealed record PlcLimits(long MaxSteps = 1_000_000, double MaxMilliseconds = 50)
{
    public static readonly PlcLimits Default = new();
}

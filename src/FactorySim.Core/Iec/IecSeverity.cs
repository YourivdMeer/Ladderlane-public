namespace FactorySim.Core.Iec;

/// <summary>How serious a message is: an error stops the program from running, a warning and an info do not.</summary>
public enum IecSeverity
{
    Error,
    Warning,
    Info,
}

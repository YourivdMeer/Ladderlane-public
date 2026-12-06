namespace FactorySim.Core.Iec;

/// <summary>Thrown inside the interpreter to leave a scan at once; the scan turns it into a message and the PLC stops.</summary>
internal sealed class PlcStop : Exception
{
    public PlcStop(IecDiagnostic diagnostic)
        : base(diagnostic.Code)
    {
        Diagnostic = diagnostic;
    }

    public IecDiagnostic Diagnostic { get; }
}

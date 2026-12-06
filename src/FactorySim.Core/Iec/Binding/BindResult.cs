namespace FactorySim.Core.Iec;

/// <summary>What the binder gives: the bound programs and every message. A program with an error in the messages must not be run.</summary>
public sealed record BindResult(IReadOnlyList<BoundProgram> Programs, IReadOnlyList<IecDiagnostic> Diagnostics)
{
    public bool HasErrors => Diagnostics.Any(d => d.Severity == IecSeverity.Error);
}

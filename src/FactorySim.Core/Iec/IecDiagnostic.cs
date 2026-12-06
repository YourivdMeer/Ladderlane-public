namespace FactorySim.Core.Iec;

/// <summary>
/// One message about a program: a fixed code (see <see cref="IecCodes"/>), how serious it is, where it is, and the
/// values that go into its text. Tests check codes and places; the text comes from <see cref="IecMessages"/>.
/// </summary>
public sealed record IecDiagnostic(string Code, IecSeverity Severity, IecOrigin Origin, IReadOnlyList<object?> Args)
{
    /// <summary>The text in the active language.</summary>
    public string Text => IecMessages.Text(this);
}

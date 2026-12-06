namespace FactorySim.Core.Iec;

/// <summary>The tokens of a piece of source (ending with an end-of-file token) and the messages found while reading it.</summary>
public sealed record LexResult(IReadOnlyList<Token> Tokens, IReadOnlyList<IecDiagnostic> Diagnostics)
{
    public bool HasErrors => Diagnostics.Any(d => d.Severity == IecSeverity.Error);
}

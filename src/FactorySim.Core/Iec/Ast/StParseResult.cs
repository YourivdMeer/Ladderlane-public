namespace FactorySim.Core.Iec;

/// <summary>What a parse gives: the tree, always, and the messages (also those of the lexer).</summary>
public sealed record StParseResult<T>(T Value, IReadOnlyList<IecDiagnostic> Diagnostics)
{
    public bool HasErrors => Diagnostics.Any(d => d.Severity == IecSeverity.Error);
}

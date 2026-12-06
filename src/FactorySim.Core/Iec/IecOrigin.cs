namespace FactorySim.Core.Iec;

/// <summary>
/// Where something is in the source. Line and column are 1-based; a tab counts as one column. The fields after
/// <see cref="Length"/> are for later sources (a ladder network and element, a <c>.exp</c> file and line) and are empty for ST.
/// </summary>
public sealed record IecOrigin(
    string? Pou,
    IecPart Part,
    int Line,
    int Column,
    int Length,
    string? Network = null,
    string? Element = null,
    string? File = null,
    int? FileLine = null)
{
    /// <summary>A place in a body with no POU name, for tests and tools.</summary>
    public static IecOrigin At(int line, int column, int length) => new(null, IecPart.Body, line, column, length);
}

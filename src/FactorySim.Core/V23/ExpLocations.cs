using FactorySim.Core.Iec;

namespace FactorySim.Core.V23;

/// <summary>
/// Gives the messages of the ST parser and binder their place in the <c>.exp</c> file. The parser counts lines from the start of the
/// text it was given (the declaration or the body of one object); the file line is that line plus where the text starts in the file.
/// </summary>
public static class ExpLocations
{
    /// <summary>The messages with <see cref="IecOrigin.Pou"/>, <see cref="IecOrigin.Part"/>, <see cref="IecOrigin.File"/> and <see cref="IecOrigin.FileLine"/> filled in.</summary>
    public static IReadOnlyList<IecDiagnostic> Locate(IEnumerable<IecDiagnostic> diagnostics, ExpObject source, IecPart part, string? file = null)
    {
        int start = part == IecPart.Declaration ? source.DeclarationFirstLine : source.BodyFirstLine;
        return diagnostics
            .Select(d => d with { Origin = d.Origin with { Pou = source.Name, Part = part, File = file, FileLine = start > 0 ? start + d.Origin.Line - 1 : null } })
            .ToList();
    }
}

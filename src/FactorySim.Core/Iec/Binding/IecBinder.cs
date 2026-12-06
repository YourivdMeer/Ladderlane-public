namespace FactorySim.Core.Iec;

/// <summary>
/// The binder: it turns the syntax tree of a program into a checked program. Every name is resolved (not case-sensitive),
/// every node gets a type, constants are worked out, and every variable gets a fixed slot. What is wrong or not supported
/// becomes a message with a place; the binder never throws on source it does not understand.
/// </summary>
public static class IecBinder
{
    /// <summary>Binds every program in a text. The <c>VAR_GLOBAL</c> blocks of the text join <paramref name="externals"/>.</summary>
    public static BindResult Bind(StUnit unit, IReadOnlyList<ExternalSymbol>? externals = null)
    {
        var diagnostics = new List<IecDiagnostic>();
        var symbols = new List<ExternalSymbol>(externals ?? Array.Empty<ExternalSymbol>());
        symbols.AddRange(ExternalSymbol.FromBlocks(string.Empty, unit.GlobalBlocks, diagnostics));
        var programs = new List<BoundProgram>();
        foreach (PouNode node in unit.Pous)
        {
            switch (node)
            {
                case Pou pou:
                    programs.Add(new PouBinder(pou.Name, pou.Origin, symbols, diagnostics).Bind(pou.Blocks, pou.Body));
                    break;
                case UnsupportedPou unsupported:
                    PouBinder.ReportConstruct(diagnostics, unsupported.Construct, unsupported.Origin);
                    break;
            }
        }

        return new BindResult(programs, diagnostics);
    }

    /// <summary>
    /// Binds one program from its declaration and its body, the way a <c>.exp</c> file keeps them apart. Pass the messages of the
    /// parser in <paramref name="earlier"/> to have them in the result too.
    /// </summary>
    public static BindResult BindPou(
        string name,
        IReadOnlyList<VariableBlock> declarations,
        IReadOnlyList<Statement> body,
        IReadOnlyList<ExternalSymbol>? externals = null,
        IEnumerable<IecDiagnostic>? earlier = null)
    {
        var diagnostics = new List<IecDiagnostic>(earlier ?? Array.Empty<IecDiagnostic>());
        var origin = IecOrigin.At(1, 1, 1) with { Pou = name };
        BoundProgram program = new PouBinder(name, origin, externals ?? Array.Empty<ExternalSymbol>(), diagnostics).Bind(declarations, body);
        return new BindResult(new[] { program }, diagnostics);
    }
}

using FactorySim.Core.Iec;

namespace FactorySim.Core.Plc;

/// <summary>
/// Plan 63: checks a whole project with the compiler of C1, the one way for <em>Controleren</em> (F7), the check while typing and
/// later <em>Laden en starten</em>. Declaration and body of a POU are two texts; for the compiler they are one POU. A message
/// knows from its <see cref="IecOrigin"/> which of the two it belongs to, and its line counts in that text.
/// </summary>
public static class PlcCheck
{
    /// <summary>
    /// The messages of every POU, in the order of the POUs, declaration before body. A POU with a syntax error is not bound: the binder
    /// would only add messages that follow from the broken tree.
    /// </summary>
    public static IReadOnlyList<IecDiagnostic> Run(PlcProject project, IReadOnlyList<ExternalSymbol> externals) =>
        Compile(project, externals).Diagnostics;

    /// <summary>
    /// The same check as <see cref="Run"/>, and the program of <c>PLC_PRG</c> when it has no errors (plan 64): <em>Laden</em> compiles the
    /// way <em>Controleren</em> does, so both give the same messages. The program is null when any POU has an error.
    /// </summary>
    public static PlcCompileResult Compile(PlcProject project, IReadOnlyList<ExternalSymbol> externals)
    {
        var result = new List<IecDiagnostic>();
        PlcProgram? program = null;
        foreach (PlcPou pou in project.Pous)
        {
            StParseResult<IReadOnlyList<VariableBlock>> declarations = StParser.ParseDeclarations(pou.Declaration, pou.Name);
            StParseResult<IReadOnlyList<Statement>> body = StParser.ParseBody(pou.Body, pou.Name);
            var syntax = new List<IecDiagnostic>(declarations.Diagnostics);
            syntax.AddRange(body.Diagnostics);
            if (syntax.Any(d => d.Severity == IecSeverity.Error))
            {
                result.AddRange(syntax);
                continue;
            }

            BindResult bound = IecBinder.BindPou(pou.Name, declarations.Value, body.Value, externals, syntax);
            result.AddRange(bound.Diagnostics);
            if (!bound.HasErrors && ReferenceEquals(pou, project.Main))
            {
                program = PlcProgram.From(bound);
            }
        }

        return new PlcCompileResult(result, result.Any(d => d.Severity == IecSeverity.Error) ? null : program);
    }

    /// <summary>
    /// True when a message points at a place in a POU. The messages about the I/O variables of the scene have none (their origin has no
    /// POU): they are shown, but a click cannot jump anywhere.
    /// </summary>
    public static bool HasPlace(IecDiagnostic diagnostic) => diagnostic.Origin.Pou is { Length: > 0 };
}

/// <summary>The messages of a check, and the program of <c>PLC_PRG</c> when there is no error.</summary>
public sealed record PlcCompileResult(IReadOnlyList<IecDiagnostic> Diagnostics, PlcProgram? Program);

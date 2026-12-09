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
        // Plan 76: all the POUs are bound together, so a program can use the function blocks of the project and the blocks each other.
        // Plan 77: the same for the functions and the data types. A POU with a syntax error is known by its name but not bound.
        var sources = new List<PouSource>();
        foreach (PlcPou pou in project.Pous)
        {
            IecOrigin origin = IecOrigin.At(1, 1, 1) with { Pou = pou.Name };
            if (pou.Kind == PlcPouKind.DataType)
            {
                // Plan 77: the text of a data type is one type without its name; it is named after the POU.
                StParseResult<TypeDeclaration> type = StParser.ParseTypeSpec(pou.Declaration, pou.Name);
                sources.Add(new PouSource(pou.Name, PouKind.DataType, origin, Array.Empty<VariableBlock>(), Array.Empty<Statement>(), type.Diagnostics) { Types = new[] { type.Value } });
                continue;
            }

            StParseResult<IReadOnlyList<VariableBlock>> declarations = StParser.ParseDeclarations(pou.Declaration, pou.Name);
            if (pou.Kind == PlcPouKind.GlobalList)
            {
                // Plan 78: the text of a list is its VAR_GLOBAL blocks; for the compiler it is a unit with a declaration and no statements.
                sources.Add(new PouSource(pou.Name, PouKind.GlobalList, origin with { Part = IecPart.Declaration }, declarations.Value, Array.Empty<Statement>(), declarations.Diagnostics));
                continue;
            }

            StParseResult<IReadOnlyList<Statement>> body = StParser.ParseBody(pou.Body, pou.Name);
            var syntax = new List<IecDiagnostic>(declarations.Diagnostics);
            syntax.AddRange(body.Diagnostics);
            if (pou.Kind == PlcPouKind.Function)
            {
                StParseResult<TypeNode> returnType = StParser.ParseTypeName(pou.ReturnType, pou.Name);
                syntax.InsertRange(0, returnType.Diagnostics);
                sources.Add(new PouSource(pou.Name, PouKind.Function, origin, declarations.Value, body.Value, syntax) { ReturnType = returnType.Value });
                continue;
            }

            PouKind kind = pou.Kind == PlcPouKind.FunctionBlock ? PouKind.FunctionBlock : PouKind.Program;
            sources.Add(new PouSource(pou.Name, kind, origin, declarations.Value, body.Value, syntax));
        }

        BindResult bound = IecBinder.BindProject(sources, externals);
        bool hasErrors = bound.Diagnostics.Any(d => d.Severity == IecSeverity.Error);
        PlcProgram? program = hasErrors || !bound.Programs.Any(p => p.Name == project.Main.Name) ? null : PlcProgram.From(bound, project.Main.Name);
        return new PlcCompileResult(bound.Diagnostics, program);
    }

    /// <summary>
    /// True when a message points at a place in a POU. The messages about the I/O variables of the scene have none (their origin has no
    /// POU): they are shown, but a click cannot jump anywhere.
    /// </summary>
    public static bool HasPlace(IecDiagnostic diagnostic) => diagnostic.Origin.Pou is { Length: > 0 };
}

/// <summary>The messages of a check, and the program of <c>PLC_PRG</c> when there is no error.</summary>
public sealed record PlcCompileResult(IReadOnlyList<IecDiagnostic> Diagnostics, PlcProgram? Program);

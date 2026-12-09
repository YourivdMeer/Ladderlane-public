namespace FactorySim.Core.Iec;

/// <summary>What the binder gives: the bound programs and every message. A program with an error in the messages must not be run.</summary>
public sealed record BindResult(
    IReadOnlyList<BoundProgram> Programs,
    IReadOnlyList<IecDiagnostic> Diagnostics,
    IReadOnlyList<BoundFunctionBlock>? Blocks = null,
    IReadOnlyList<BoundFunction>? Functions = null)
{
    /// <summary>The functions that were bound (plan 77), once each, in the order of the sources.</summary>
    public IReadOnlyList<BoundFunction> BoundFunctions => Functions ?? Array.Empty<BoundFunction>();

    /// <summary>The function blocks that were bound (plan 76), once each, in the order of the sources.</summary>
    public IReadOnlyList<BoundFunctionBlock> FunctionBlocks => Blocks ?? Array.Empty<BoundFunctionBlock>();

    public bool HasErrors => Diagnostics.Any(d => d.Severity == IecSeverity.Error);
}

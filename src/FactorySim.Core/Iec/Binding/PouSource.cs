namespace FactorySim.Core.Iec;

/// <summary>
/// One unit of a project as the binder takes it (plan 76): its name, its kind and the two parts the way the programming window keeps
/// them (the declaration, and the statements). <paramref name="Earlier"/> holds the messages of the parser; a source with an error among
/// them is not bound, but a block of that name is still known, so a program that uses it gets no messages that only follow from the broken one.
/// </summary>
public sealed record PouSource(
    string Name,
    PouKind Kind,
    IecOrigin Origin,
    IReadOnlyList<VariableBlock> Declarations,
    IReadOnlyList<Statement> Body,
    IReadOnlyList<IecDiagnostic>? Earlier = null)
{
    /// <summary>Plan 77: the type of the value of a function (<see cref="PouKind.Function"/>).</summary>
    public TypeNode? ReturnType { get; init; }

    /// <summary>Plan 77: the types a <see cref="PouKind.DataType"/> unit declares: one for a data type of a project, one or more for a <c>TYPE</c> block of a text.</summary>
    public IReadOnlyList<TypeDeclaration>? Types { get; init; }

    /// <summary>True when the parser reported an error in this unit.</summary>
    public bool HasErrors => Earlier is not null && Earlier.Any(d => d.Severity == IecSeverity.Error);
}

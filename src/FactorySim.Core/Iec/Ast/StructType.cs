namespace FactorySim.Core.Iec;

/// <summary><c>STRUCT … END_STRUCT</c> (plan 77): the fields, declared like variables (<c>x, y : INT := 3;</c>). A field can be a structure itself.</summary>
public sealed record StructType(IecOrigin Origin, IReadOnlyList<VariableDeclaration> Fields) : TypeNode(Origin);

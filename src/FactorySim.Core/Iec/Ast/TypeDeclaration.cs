namespace FactorySim.Core.Iec;

/// <summary>
/// One data type (plan 77): <c>Speed : INT := 100;</c> (an alias), <c>Color : (Red, Green := 5);</c> (an enumeration) or <c>Point : STRUCT … END_STRUCT</c>.
/// <see cref="Spec"/> is a <see cref="NamedType"/>, an <see cref="EnumType"/>, a <see cref="StructType"/> or an <see cref="UnsupportedType"/> (an array). The text of a data
/// type of a project has no header: it is this declaration without its name.
/// </summary>
public sealed record TypeDeclaration(IecOrigin Origin, string Name, TypeNode Spec, Expression? Initial) : AstNode(Origin);

namespace FactorySim.Core.Iec;

/// <summary>An enumeration, <c>(Red, Green := 5, Blue)</c> (plan 77). A member without a value is one more than the member before it, the first is 0.</summary>
public sealed record EnumType(IecOrigin Origin, IReadOnlyList<EnumMemberDeclaration> Members) : TypeNode(Origin);

/// <summary>One member of an enumeration with its value, or null when the value is not written.</summary>
public sealed record EnumMemberDeclaration(IecOrigin Origin, string Name, Expression? Value) : AstNode(Origin);

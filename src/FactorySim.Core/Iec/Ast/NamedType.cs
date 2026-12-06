namespace FactorySim.Core.Iec;

/// <summary>A type by name: <c>BOOL</c>, <c>UDINT</c>, <c>TON</c>. A length after <c>STRING</c> is not kept. Whether the name exists, the binder decides.</summary>
public sealed record NamedType(IecOrigin Origin, string Name) : TypeNode(Origin);

namespace FactorySim.Core.Iec;

/// <summary>
/// A <c>TYPE … END_TYPE</c> (plan 77) with the types it declares. <see cref="PouNode.Name"/> is the name of the first one (empty for an empty block).
/// </summary>
public sealed record TypePou(IecOrigin Origin, string Name, IReadOnlyList<TypeDeclaration> Declarations) : PouNode(Origin, Name);

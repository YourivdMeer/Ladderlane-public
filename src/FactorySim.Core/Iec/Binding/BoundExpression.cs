namespace FactorySim.Core.Iec;

/// <summary>An expression after binding: every node has a type, and a name has become a slot. The interpreter reads this tree.</summary>
public abstract record BoundExpression(IecOrigin Origin, IecType Type);

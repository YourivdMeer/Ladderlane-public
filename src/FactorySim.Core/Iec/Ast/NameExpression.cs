namespace FactorySim.Core.Iec;

/// <summary>A name, possibly dotted: <c>nCount</c>, <c>IO.iStart</c>, <c>tonPush.Q</c>. The parts keep their spelling.</summary>
public sealed record NameExpression(IecOrigin Origin, IReadOnlyList<string> Parts) : Expression(Origin)
{
    /// <summary>The parts joined by dots.</summary>
    public string FullName => string.Join('.', Parts);
}

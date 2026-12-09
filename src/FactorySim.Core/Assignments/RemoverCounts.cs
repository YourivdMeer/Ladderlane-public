namespace FactorySim.Core.Assignments;

/// <summary>What one remover received in a run, per kind of item (plan 83).</summary>
/// <param name="Name">The name of the remover in the scene.</param>
/// <param name="Low">Standard boxes of the low height.</param>
/// <param name="High">Standard boxes of the high height.</param>
/// <param name="Other">Any other item.</param>
public sealed record RemoverCounts(string Name, int Low, int High, int Other)
{
    /// <summary>All items together.</summary>
    public int Total => Low + High + Other;

    public int Of(ItemClass kind) => kind switch
    {
        ItemClass.Low => Low,
        ItemClass.High => High,
        _ => Other,
    };

    /// <summary>The items of these kinds; no kinds at all means every kind.</summary>
    public int Of(IReadOnlyList<ItemClass> kinds) =>
        kinds.Count == 0 ? Total : Enum.GetValues<ItemClass>().Where(kinds.Contains).Sum(Of);
}

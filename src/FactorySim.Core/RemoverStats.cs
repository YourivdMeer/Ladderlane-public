namespace FactorySim.Core;

/// <summary>Figures of one remover at one moment; see <see cref="ProductionStats"/>.</summary>
/// <param name="Name">Name of the remover in the scene.</param>
/// <param name="Count">Items it removed: <paramref name="Low"/> + <paramref name="High"/> + <paramref name="Other"/>.</param>
/// <param name="Low">Standard boxes of the low height it removed (plan 83).</param>
/// <param name="High">Standard boxes of the high height it removed.</param>
/// <param name="Other">Other items it removed, such as pallets.</param>
/// <param name="PerMinute">Items per minute over the whole run time.</param>
/// <param name="PerMinuteWindow">Items per minute over the last 60 s (over the run time while that is shorter).</param>
/// <param name="LeadTimeCount">Items with a known spawn time, the ones the lead times are about.</param>
/// <param name="LeadTimeAverage">Average seconds from spawn to removal; null without such items.</param>
/// <param name="LeadTimeMin">Shortest lead time in seconds, or null.</param>
/// <param name="LeadTimeMax">Longest lead time in seconds, or null.</param>
public sealed record RemoverStats(
    string Name,
    int Count,
    int Low,
    int High,
    int Other,
    double PerMinute,
    double PerMinuteWindow,
    int LeadTimeCount,
    double? LeadTimeAverage,
    double? LeadTimeMin,
    double? LeadTimeMax)
{
    /// <summary>The number of items of one class.</summary>
    public int Of(ItemClass kind) => kind switch
    {
        ItemClass.Low => Low,
        ItemClass.High => High,
        _ => Other,
    };
}

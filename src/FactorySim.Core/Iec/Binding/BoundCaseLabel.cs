namespace FactorySim.Core.Iec;

/// <summary>A fixed value or range of a <c>CASE</c> branch; <see cref="From"/> equals <see cref="To"/> for a single value.</summary>
public sealed record BoundCaseLabel(long From, long To);

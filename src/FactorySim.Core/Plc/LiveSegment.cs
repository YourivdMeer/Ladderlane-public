namespace FactorySim.Core.Plc;

/// <summary>A piece of a <see cref="LiveLabel"/> that has a colour of its own: <c>bRun = </c> in the neutral colour, then <c>TRUE</c> in green.</summary>
public sealed record LiveSegment(string Text, LiveTone Tone);

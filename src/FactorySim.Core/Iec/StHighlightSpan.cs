namespace FactorySim.Core.Iec;

/// <summary>A coloured piece of one line. Line and column are 1-based, as in <see cref="IecOrigin"/>; a piece never crosses a line end.</summary>
public readonly record struct StHighlightSpan(int Line, int Column, int Length, StHighlightKind Kind);

using FactorySim.Core.Scenes;

namespace FactorySim.Core.Plc;

/// <summary>Plan 65: a variable of the last <em>Laden</em> that the scene no longer has, and where the program still uses it.</summary>
public sealed record IoGone(IoVariable Variable, IReadOnlyList<IoUse> Uses);

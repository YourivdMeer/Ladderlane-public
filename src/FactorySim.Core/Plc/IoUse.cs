using FactorySim.Core.Iec;

namespace FactorySim.Core.Plc;

/// <summary>Plan 65: a place in the program where an I/O variable is used: the POU, which of its two texts, and the line (1-based) in that text.</summary>
public sealed record IoUse(string Pou, IecPart Part, int Line);

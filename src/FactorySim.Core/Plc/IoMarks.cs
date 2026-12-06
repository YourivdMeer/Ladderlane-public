using FactorySim.Core.Scenes;

namespace FactorySim.Core.Plc;

/// <summary>
/// Plan 65: what the scene changed for one variable that exists now. A variable can be new, or renamed (<see cref="RenamedFrom"/> is how
/// it was called at the last <em>Laden</em>), or have another type (<see cref="TypeFrom"/> is the old variable), or both of the last two.
/// </summary>
public sealed record IoMarks(bool IsNew, IoVariable? RenamedFrom, IoVariable? TypeFrom)
{
    public static readonly IoMarks None = new(false, null, null);

    public bool IsNone => !IsNew && RenamedFrom is null && TypeFrom is null;
}

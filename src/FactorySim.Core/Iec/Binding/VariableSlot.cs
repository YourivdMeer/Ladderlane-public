namespace FactorySim.Core.Iec;

/// <summary>
/// The fixed place of one variable in the running program. Slots 0 to <c>ExternalCount - 1</c> are the external symbols (the
/// I/O variables), the rest are the variables of the program. At scan time a variable is reached by its <see cref="Index"/>, never by name.
/// </summary>
/// <param name="Initial">The value at a cold start: a <see cref="bool"/>, a <see cref="long"/> (whole numbers, bit rows and TIME in milliseconds) or a <see cref="double"/>. Null for a variable of an unknown type.</param>
public sealed record VariableSlot(
    int Index,
    string Name,
    string Gvl,
    IecType Type,
    bool IsExternal,
    bool IsConstant,
    object? Initial,
    IecOrigin? Origin,
    bool IsInput = false)
{
    /// <summary><c>IO.iStart</c> for a variable in a global list, the name alone otherwise.</summary>
    public string FullName => Gvl.Length > 0 ? Gvl + "." + Name : Name;
}

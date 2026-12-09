namespace FactorySim.Core.Iec;

/// <summary>
/// One variable of a standard block (plan 79): an input or an output (the interface a program uses), or a <see cref="VarKind.Local"/> variable that only the
/// block uses (the state it keeps between scans: the last value of an input, the tick a timer started). Every member is a slot of every instance, like a
/// variable of an own function block (plan 76).
/// </summary>
/// <param name="Initial">The value at a cold start: a <see cref="bool"/> or a <see cref="long"/> (whole numbers and TIME in milliseconds).</param>
public sealed record StandardMember(string Name, IecType Type, VarKind Kind, object Initial)
{
    /// <summary>True for an input or an output: the part of the block that a program may use.</summary>
    public bool IsInterface => Kind is VarKind.Input or VarKind.Output;
}

namespace FactorySim.Core.Iec;

/// <summary>A value while the program runs: whole numbers, bit rows, TIME (in ms) and BOOL (0 or 1) in <see cref="I"/>, REAL and LREAL in <see cref="D"/>.</summary>
public readonly record struct PlcValue(long I, double D)
{
    public static PlcValue Of(long value) => new(value, 0);

    public static PlcValue Of(double value) => new(0, value);

    public static PlcValue Of(bool value) => new(value ? 1 : 0, 0);

    /// <summary>The value for the start value of a slot (<see cref="VariableSlot.Initial"/>): a bool, a long or a double; the empty value for null.</summary>
    public static PlcValue FromInitial(object? initial) => initial switch
    {
        bool b => Of(b),
        long l => Of(l),
        double d => Of(d),
        _ => default,
    };
}

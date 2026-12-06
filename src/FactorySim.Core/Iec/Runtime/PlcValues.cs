namespace FactorySim.Core.Iec;

/// <summary>The variables of a program as a process image sees them: by slot, with the type of the slot deciding how a value is read and written.</summary>
public sealed class PlcValues
{
    private readonly PlcValue[] _values;
    private readonly IReadOnlyList<VariableSlot> _slots;

    internal PlcValues(PlcValue[] values, IReadOnlyList<VariableSlot> slots)
    {
        _values = values;
        _slots = slots;
    }

    public int Count => _values.Length;

    public IecType TypeOf(int slot) => _slots[slot].Type;

    public bool GetBool(int slot) => _values[slot].I != 0;

    public long GetInteger(int slot) => _values[slot].I;

    public double GetReal(int slot) => _values[slot].D;

    public void SetBool(int slot, bool value) => _values[slot] = PlcValue.Of(value);

    /// <summary>Writes a whole number; it is brought into the range of the type of the slot the way a PLC does it.</summary>
    public void SetInteger(int slot, long value) => _values[slot] = PlcValue.Of(TypeRules.Wrap(_slots[slot].Type, value));

    public void SetReal(int slot, double value) => _values[slot] = PlcValue.Of(value);
}

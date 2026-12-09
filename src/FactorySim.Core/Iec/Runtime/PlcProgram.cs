namespace FactorySim.Core.Iec;

/// <summary>
/// A program that runs: the bound program, the values of its variables and its clock. One <see cref="Scan"/> copies the inputs in,
/// runs the statements once and copies the outputs out. The PLC stops on a division by zero or when the watchdog runs out
/// (see <see cref="PlcLimits"/>); it then stays stopped until a <see cref="ColdStart"/>.
/// </summary>
public sealed class PlcProgram
{
    private readonly BoundProgram _program;
    private readonly PlcValue[] _values;
    private readonly PlcInterpreter _interpreter;
    private readonly PlcValues _view;
    private readonly Dictionary<int, PlcValue> _pending = new();

    public PlcProgram(BoundProgram program, PlcLimits? limits = null)
    {
        _program = program;
        _values = new PlcValue[program.Slots.Count];
        _view = new PlcValues(_values, program.Slots);
        _interpreter = new PlcInterpreter(program, _values, limits ?? PlcLimits.Default, Clock);
        ColdStart();
    }

    /// <summary>The program that came out of the binder. Throws when the binder reported an error: such a program must not be run.</summary>
    public static PlcProgram From(BindResult result, PlcLimits? limits = null)
    {
        if (result.HasErrors)
        {
            throw new InvalidOperationException("The program has errors and cannot run.");
        }

        return new PlcProgram(result.Programs.First(), limits);
    }

    /// <summary>
    /// Plan 76: the program of this name out of a result that holds more units (a project binds its programs and function blocks together).
    /// Throws when the binder reported an error, or when no program has this name.
    /// </summary>
    public static PlcProgram From(BindResult result, string name, PlcLimits? limits = null)
    {
        if (result.HasErrors)
        {
            throw new InvalidOperationException("The program has errors and cannot run.");
        }

        BoundProgram program = result.Programs.FirstOrDefault(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidOperationException($"There is no program named {name}.");
        return new PlcProgram(program, limits);
    }

    public string Name => _program.Name;

    public IReadOnlyList<VariableSlot> Slots => _program.Slots;

    public PlcClock Clock { get; } = new();

    /// <summary>The number of scans since the last cold start.</summary>
    public long Scans { get; private set; }

    /// <summary>The message that stopped the PLC, or null while it runs.</summary>
    public IecDiagnostic? Fault { get; private set; }

    public bool IsFaulted => Fault is not null;

    /// <summary>The values of the variables by slot, for a process image and for the live values.</summary>
    public PlcValues Values => _view;

    /// <summary>The values written (<see cref="Write"/>) that wait for the start of the next scan, by slot.</summary>
    public IReadOnlyDictionary<int, PlcValue> Pending => _pending;

    /// <summary>The value of a variable by slot.</summary>
    public PlcValue ValueAt(int slot) => _values[slot];

    /// <summary>
    /// True for a variable that <see cref="Write"/> accepts: one of the program itself or of a list of global variables (plan 78), not a constant and not an I/O
    /// variable. An I/O variable is not written but forced through its tag: a scan copies the inputs over it and the program writes the outputs itself.
    /// </summary>
    public bool CanWrite(int slot) =>
        slot >= 0 && slot < _program.Slots.Count && _program.Slots[slot] is { IsConstant: false } variable && (!variable.IsExternal || variable.FromList)
        && !variable.Type.IsUnknown && !variable.Type.IsPlaceholder;

    /// <summary>
    /// Writes a value that applies at the start of the next scan, before the inputs are read; the last write to a variable before a scan wins.
    /// A bool goes into a BOOL, a whole number into a whole number, a bit row or a TIME (a whole number is brought into the range of its type
    /// the way a PLC does it), a real or a whole number into a real. False, and nothing written, when the variable cannot be written or the value is
    /// of another kind.
    /// </summary>
    public bool Write(int slot, object value)
    {
        if (!CanWrite(slot))
        {
            return false;
        }

        IecType type = _program.Slots[slot].Type;
        PlcValue? converted = type.Kind switch
        {
            IecTypeKind.Bool => value is bool b ? PlcValue.Of(b) : null,
            IecTypeKind.Int or IecTypeKind.Bits or IecTypeKind.Enum => value is int or long or short or byte or sbyte or ushort or uint
                ? PlcValue.Of(TypeRules.Wrap(type, System.Convert.ToInt64(value)))
                : null,
            IecTypeKind.Time => value is int or long ? PlcValue.Of(System.Convert.ToInt64(value)) : null,
            IecTypeKind.Real => value switch
            {
                double d => PlcValue.Of(type == IecType.Real ? (double)(float)d : d),
                int or long => PlcValue.Of(type == IecType.Real ? (double)(float)System.Convert.ToInt64(value) : System.Convert.ToDouble(value)),
                _ => null,
            },
            _ => null,
        };
        if (converted is not { } result)
        {
            return false;
        }

        _pending[slot] = result;
        return true;
    }

    /// <summary>Every variable back to its start value, the clock back to 0, and the PLC out of a fault.</summary>
    public void ColdStart()
    {
        for (int i = 0; i < _values.Length; i++)
        {
            _values[i] = PlcValue.FromInitial(_program.Slots[i].Initial);
        }

        Clock.Reset();
        Scans = 0;
        Fault = null;
        _pending.Clear();
    }

    /// <summary>One scan. The clock moves on by <paramref name="ticks"/> first; a stopped PLC does nothing.</summary>
    public ScanResult Scan(IPlcProcessImage? image = null, int ticks = 1)
    {
        if (Fault is not null)
        {
            return new ScanResult(false, 0, Fault);
        }

        Clock.Advance(ticks);
        Scans++;
        foreach ((int slot, PlcValue written) in _pending)
        {
            _values[slot] = written;
        }

        _pending.Clear();
        image?.ReadInputs(_view);
        try
        {
            _interpreter.Run();
        }
        catch (PlcStop stop)
        {
            Fault = stop.Diagnostic;
        }

        image?.WriteOutputs(_view);
        return new ScanResult(Fault is null, _interpreter.Steps, Fault);
    }

    /// <summary>The value of a variable by name (not case-sensitive): a bool, a long or a double. For tests and tools; a scan never looks anything up by name.</summary>
    public object? Get(string name)
    {
        VariableSlot slot = Find(name);
        PlcValue value = _values[slot.Index];
        return slot.Type.Kind switch
        {
            IecTypeKind.Bool => value.I != 0,
            IecTypeKind.Real => value.D,
            _ => value.I,
        };
    }

    /// <summary>Sets a variable by name, in the way <see cref="PlcValues"/> does it.</summary>
    public void Set(string name, object value)
    {
        VariableSlot slot = Find(name);
        switch (value)
        {
            case bool b:
                _view.SetBool(slot.Index, b);
                break;
            case double d:
                _view.SetReal(slot.Index, d);
                break;
            default:
                _view.SetInteger(slot.Index, System.Convert.ToInt64(value));
                break;
        }
    }

    private VariableSlot Find(string name) =>
        _program.Slots.FirstOrDefault(s => s.FullName.Equals(name, StringComparison.OrdinalIgnoreCase) || (!s.IsExternal && s.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
        ?? _program.Slots.First(s => s.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
}

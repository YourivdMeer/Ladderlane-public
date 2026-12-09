namespace FactorySim.Core.Iec;

/// <summary>
/// A standard function block of the built-in PLC (plan 79): the interface it shows a program, and the C# that runs when an instance is called. The behaviour is not
/// written in ST. A block is a <see cref="BoundFunctionBlock"/> like the own blocks of a project (<see cref="Layout"/>), with the code in <see cref="Run"/> in
/// place of a body, so an instance is a row of flat slots (<c>tonPush.IN</c>, <c>tonPush.ET</c>, and the state the block keeps) in the values of the unit that
/// declares it, and the live values, <c>Get</c> and a cold start work on it as they do on an own block.
/// <para>
/// A timer measures time in the ticks of the PLC clock (<see cref="PlcClock"/>), never with the clock of the pc: <c>T#3S</c> is over after exactly 360 ticks, at
/// every time scale, and a paused simulation runs no ticks. Edge detection looks at the value an input had in the previous scan; before the first scan that value is FALSE.
/// </para>
/// </summary>
public abstract class StandardBlock
{
    private readonly StandardMember[] _members;

    private protected StandardBlock(string name, params StandardMember[] members)
    {
        Name = name;
        _members = members;
        var slots = new List<VariableSlot>();
        for (int i = 0; i < members.Length; i++)
        {
            StandardMember member = members[i];
            slots.Add(new VariableSlot(i, member.Name, string.Empty, member.Type, false, false, member.Initial, null, false, member.Kind));
        }

        Layout = new BoundFunctionBlock(name, IecOrigin.At(1, 1, 1) with { Pou = name }, 0, slots, Array.Empty<BoundStatement>()) { Native = this };
    }

    /// <summary>The name of the block as it is written in a declaration (<c>TON</c>).</summary>
    public string Name { get; }

    /// <summary>Every variable of an instance, in the order of its slots: the inputs and outputs first, then the state.</summary>
    public IReadOnlyList<StandardMember> Members => _members;

    /// <summary>The inputs and the outputs, in the order they are written in the interface (the table of the blocks).</summary>
    public IEnumerable<StandardMember> Interface => _members.Where(m => m.IsInterface);

    /// <summary>The block as the binder lays out an instance of it.</summary>
    internal BoundFunctionBlock Layout { get; }

    /// <summary>
    /// Runs one call of an instance. <paramref name="cells"/> are the values of the unit the instance lives in, <paramref name="first"/> is the index of the first
    /// member (slot 0 of the block), and <paramref name="tick"/> is the number of ticks the PLC clock has counted, this scan included.
    /// </summary>
    internal abstract void Run(PlcValue[] cells, int first, long tick);

    // ---------------------------------------------------------------- members

    internal static StandardMember Input(string name, IecType type) => new(name, type, VarKind.Input, Start(type));

    internal static StandardMember Output(string name, IecType type) => new(name, type, VarKind.Output, Start(type));

    internal static StandardMember State(string name, IecType type) => new(name, type, VarKind.Local, Start(type));

    private static object Start(IecType type) => type.Kind == IecTypeKind.Bool ? false : 0L;

    // ---------------------------------------------------------------- cells

    internal static bool Bool(PlcValue[] cells, int at) => cells[at].I != 0;

    internal static void Set(PlcValue[] cells, int at, bool value) => cells[at] = PlcValue.Of(value);

    internal static void Set(PlcValue[] cells, int at, long value) => cells[at] = PlcValue.Of(value);

    // ---------------------------------------------------------------- time

    /// <summary>True when <paramref name="elapsedTicks"/> ticks make at least <paramref name="presetMs"/> milliseconds. Whole numbers only: no rounding decides it.</summary>
    internal static bool Reached(long elapsedTicks, long presetMs) =>
        elapsedTicks * 1000 >= Math.Max(0, presetMs) * PlcClock.TicksPerSecond;

    /// <summary>The whole milliseconds in <paramref name="elapsedTicks"/> ticks, never more than <paramref name="presetMs"/>.</summary>
    internal static long ElapsedMs(long elapsedTicks, long presetMs) =>
        Math.Min(Math.Max(0, presetMs), elapsedTicks * 1000 / PlcClock.TicksPerSecond);
}

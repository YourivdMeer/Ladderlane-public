using System.Diagnostics;

namespace FactorySim.Core.Iec;

/// <summary>
/// Runs the statements of a bound program on an array of values. It reaches every variable by its slot; nothing is looked up by
/// name. A scan may use a budget of steps and of time; when it is used up, or a division by zero happens, <see cref="PlcStop"/> leaves the scan.
/// </summary>
internal sealed partial class PlcInterpreter
{
    private enum Flow
    {
        Next,
        Exit,
        Return,
    }

    private readonly BoundProgram _program;
    private readonly PlcValue[] _values;
    private readonly PlcLimits _limits;
    private readonly PlcClock _clock;
    private readonly Stopwatch _watch = new();
    private readonly Stack<IecOrigin> _loops = new();
    private long _steps;

    // Plan 76: the frame. The body of a function block is bound once; an instance keeps its variables in a stretch of the values of the program, and the
    // body reaches them at their slot plus the base of that stretch. Variables from outside (the I/O variables) lie at the same place for every frame.
    private int _base;
    private string _pou;

    // Plan 77: the values the variables of the running unit are in. For a program and a function block these are the values of the program; a function has a set of its
    // own for the length of one call. The variables from outside (the I/O variables) are always in the values of the program.
    private PlcValue[] _frame;
    private readonly Dictionary<BoundFunction, PlcValue[]> _functionFrames = new(ReferenceEqualityComparer.Instance);

    public PlcInterpreter(BoundProgram program, PlcValue[] values, PlcLimits limits, PlcClock clock)
    {
        _program = program;
        _values = values;
        _limits = limits;
        _clock = clock;
        _pou = program.Name;
        _frame = values;
    }

    public long Steps => _steps;

    public void Run()
    {
        _steps = 0;
        _loops.Clear();
        _watch.Restart();
        _base = 0;
        _frame = _values;
        _pou = _program.Name;
        ResetTemps(_program.Temps);
        Execute(_program.Body);
    }

    /// <summary>The value of a variable: an external variable by its slot in the values of the program, any other by its slot plus the base of the frame, in the values of the running unit.</summary>
    private ref PlcValue Cell(VariableSlot slot) => ref (slot.IsExternal ? ref _values[slot.Index] : ref _frame[_base + slot.Index]);

    /// <summary>
    /// Plan 78: the value of an element with an index worked out now. The element is at the slot that has every index at its lowest value plus the sum of
    /// <c>(index - low) * stride</c>; an index outside its bounds stops the PLC with message R002 (and nothing next to the array is touched).
    /// </summary>
    private ref PlcValue AccessCell(VariableSlot slot, IReadOnlyList<BoundIndex> indices)
    {
        int offset = 0;
        for (int i = 0; i < indices.Count; i++)
        {
            BoundIndex index = indices[i];
            long value = Eval(index.Value).I;
            if (value < index.Low || value > index.High)
            {
                throw new PlcStop(new IecDiagnostic(
                    IecCodes.IndexOutOfRange,
                    IecCodes.DefaultSeverity(IecCodes.IndexOutOfRange),
                    index.Origin,
                    new object?[] { index.Display, value, _pou, index.Origin.Line }));
            }

            offset += (int)(value - index.Low) * index.Stride;
        }

        return ref (slot.IsExternal ? ref _values[slot.Index + offset] : ref _frame[_base + slot.Index + offset]);
    }

    /// <summary>Plan 78: <c>a[i] := v</c> and <c>w.3 := v</c>. A bit is set or cleared in the value of the variable; the other bits stay as they were.</summary>
    private void ExecuteAccessAssignment(BoundAccessAssignment statement)
    {
        PlcValue value = Eval(statement.Value);
        ref PlcValue cell = ref AccessCell(statement.Slot, statement.Indices);
        if (statement.Bit is not { } bit)
        {
            cell = value;
            return;
        }

        long mask = 1L << bit;
        long whole = value.I != 0 ? cell.I | mask : cell.I & ~mask;
        cell = PlcValue.Of(TypeRules.Wrap(statement.Slot.Type, whole));
    }

    /// <summary>The <c>VAR_TEMP</c> variables go back to their start value: at the start of a scan for the program, at the start of every call for a function block.</summary>
    private void ResetTemps(IReadOnlyList<VariableSlot> temps)
    {
        for (int i = 0; i < temps.Count; i++)
        {
            Cell(temps[i]) = PlcValue.FromInitial(temps[i].Initial);
        }
    }

    // ---------------------------------------------------------------- budget and errors

    private void Step(IecOrigin origin)
    {
        _steps++;
        if (_steps > _limits.MaxSteps)
        {
            throw Stop(IecCodes.StepBudgetExceeded, Where(origin), _limits.MaxSteps);
        }

        if ((_steps & 255) == 0 && _watch.Elapsed.TotalMilliseconds > _limits.MaxMilliseconds)
        {
            throw Stop(IecCodes.TimeBudgetExceeded, Where(origin), _limits.MaxMilliseconds);
        }
    }

    /// <summary>The place to name when the budget runs out: the innermost loop that is running, otherwise the statement.</summary>
    private IecOrigin Where(IecOrigin origin) => _loops.Count > 0 ? _loops.Peek() : origin;

    private PlcStop Stop(string code, IecOrigin origin, object? first = null)
    {
        object?[] args = first is null
            ? new object?[] { _pou, origin.Line }
            : new object?[] { first, _pou, origin.Line };
        return new PlcStop(new IecDiagnostic(code, IecCodes.DefaultSeverity(code), origin, args));
    }

    // ---------------------------------------------------------------- statements

    private Flow Execute(IReadOnlyList<BoundStatement> statements)
    {
        for (int i = 0; i < statements.Count; i++)
        {
            Flow flow = Execute(statements[i]);
            if (flow != Flow.Next)
            {
                return flow;
            }
        }

        return Flow.Next;
    }

    private Flow Execute(BoundStatement statement)
    {
        Step(statement.Origin);
        switch (statement)
        {
            case BoundAssignment assignment:
                Cell(assignment.Target) = Eval(assignment.Value);
                return Flow.Next;
            case BoundAccessAssignment access:
                ExecuteAccessAssignment(access);
                return Flow.Next;
            case BoundSequence sequence:
                return Execute(sequence.Statements);
            case BoundBlockCall blockCall:
                return ExecuteBlockCall(blockCall);
            case BoundIf ifStatement:
                foreach (BoundIfBranch branch in ifStatement.Branches)
                {
                    if (Eval(branch.Condition).I != 0)
                    {
                        return Execute(branch.Body);
                    }
                }

                return ifStatement.ElseBody is null ? Flow.Next : Execute(ifStatement.ElseBody);
            case BoundCase caseStatement:
                return ExecuteCase(caseStatement);
            case BoundFor forStatement:
                return ExecuteFor(forStatement);
            case BoundWhile whileStatement:
                return ExecuteWhile(whileStatement);
            case BoundRepeat repeat:
                return ExecuteRepeat(repeat);
            case BoundCallStatement call:
                Eval(call.Call);
                return Flow.Next;
            case BoundExit:
                return Flow.Exit;
            case BoundReturn:
                return Flow.Return;
            default:
                throw new InvalidOperationException("unknown statement " + statement.GetType().Name);
        }
    }

    /// <summary>
    /// The call of an instance: the values into the instance, the body of the block on the variables of the instance, the values out. A
    /// <c>RETURN</c> in the body ends the block only. The messages of a fault inside the block name the block.
    /// </summary>
    private Flow ExecuteBlockCall(BoundBlockCall call)
    {
        Execute(call.Before);
        if (call.Block.Native is { } standard)
        {
            // Plan 79: a standard block is C#, not statements. It works on the values of its instance, laid out behind the place of the instance, and on the ticks the
            // PLC clock has counted: the clock of the pc is never looked at, so the time of a timer is the time of the simulation, at every time scale and not in pause.
            standard.Run(_frame, _base + call.FirstSlot, _clock.Ticks);
            Execute(call.After);
            return Flow.Next;
        }

        int outerBase = _base;
        string outerPou = _pou;
        _base = outerBase + call.FirstSlot - call.Block.ExternalCount;
        _pou = call.Block.Name;
        try
        {
            ResetTemps(call.Block.Temps);
            Execute(call.Block.Body);
        }
        finally
        {
            _base = outerBase;
            _pou = outerPou;
        }

        Execute(call.After);
        return Flow.Next;
    }

    private Flow ExecuteCase(BoundCase statement)
    {
        long value = Eval(statement.Selector).I;
        foreach (BoundCaseBranch branch in statement.Branches)
        {
            foreach (BoundCaseLabel label in branch.Labels)
            {
                if (value >= label.From && value <= label.To)
                {
                    return Execute(branch.Body);
                }
            }
        }

        return statement.ElseBody is null ? Flow.Next : Execute(statement.ElseBody);
    }

    private Flow ExecuteFor(BoundFor statement)
    {
        long counter = Eval(statement.From).I;
        long to = Eval(statement.To).I;
        long by = statement.Step is null ? 1 : Eval(statement.Step).I;
        _loops.Push(statement.Origin);
        try
        {
            // the counter runs on as a plain number, so a loop up to the largest value of its type still ends
            while (by >= 0 ? counter <= to : counter >= to)
            {
                Step(statement.Origin);
                Cell(statement.Counter) = PlcValue.Of(TypeRules.Wrap(statement.Counter.Type, counter));
                Flow flow = Execute(statement.Body);
                if (flow == Flow.Exit)
                {
                    return Flow.Next;
                }

                if (flow == Flow.Return)
                {
                    return Flow.Return;
                }

                counter += by;
            }

            Cell(statement.Counter) = PlcValue.Of(TypeRules.Wrap(statement.Counter.Type, counter));
            return Flow.Next;
        }
        finally
        {
            _loops.Pop();
        }
    }

    private Flow ExecuteWhile(BoundWhile statement)
    {
        _loops.Push(statement.Origin);
        try
        {
            while (Eval(statement.Condition).I != 0)
            {
                Step(statement.Origin);
                Flow flow = Execute(statement.Body);
                if (flow == Flow.Exit)
                {
                    return Flow.Next;
                }

                if (flow == Flow.Return)
                {
                    return Flow.Return;
                }
            }

            return Flow.Next;
        }
        finally
        {
            _loops.Pop();
        }
    }

    private Flow ExecuteRepeat(BoundRepeat statement)
    {
        _loops.Push(statement.Origin);
        try
        {
            do
            {
                Step(statement.Origin);
                Flow flow = Execute(statement.Body);
                if (flow == Flow.Exit)
                {
                    return Flow.Next;
                }

                if (flow == Flow.Return)
                {
                    return Flow.Return;
                }
            }
            while (Eval(statement.Until).I == 0);
            return Flow.Next;
        }
        finally
        {
            _loops.Pop();
        }
    }
}

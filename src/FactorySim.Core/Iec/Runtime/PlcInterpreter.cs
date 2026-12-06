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
    private readonly Stopwatch _watch = new();
    private readonly Stack<IecOrigin> _loops = new();
    private long _steps;

    public PlcInterpreter(BoundProgram program, PlcValue[] values, PlcLimits limits)
    {
        _program = program;
        _values = values;
        _limits = limits;
    }

    public long Steps => _steps;

    public void Run()
    {
        _steps = 0;
        _loops.Clear();
        _watch.Restart();
        Execute(_program.Body);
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
            ? new object?[] { _program.Name, origin.Line }
            : new object?[] { first, _program.Name, origin.Line };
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
                _values[assignment.Target.Index] = Eval(assignment.Value);
                return Flow.Next;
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
                _values[statement.Counter.Index] = PlcValue.Of(TypeRules.Wrap(statement.Counter.Type, counter));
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

            _values[statement.Counter.Index] = PlcValue.Of(TypeRules.Wrap(statement.Counter.Type, counter));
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

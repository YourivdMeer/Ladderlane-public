namespace FactorySim.Core.Iec;

internal sealed partial class PlcInterpreter
{
    private PlcValue Eval(BoundExpression expression)
    {
        switch (expression)
        {
            case BoundConstant constant:
                return constant.Value switch
                {
                    bool b => PlcValue.Of(b),
                    long l => PlcValue.Of(l),
                    double d => PlcValue.Of(d),
                    _ => throw new InvalidOperationException("constant of type " + constant.Value.GetType().Name),
                };
            case BoundVariable variable:
                return Cell(variable.Slot);
            case BoundAccess access:
                return EvalAccess(access);
            case BoundConversion conversion:
                return Convert(Eval(conversion.Operand), conversion.Operand.Type, conversion.Type);
            case BoundUnary unary:
                return EvalUnary(unary);
            case BoundBinary binary:
                return EvalBinary(binary);
            case BoundCall call:
                return EvalCall(call);
            case BoundFunctionCall functionCall:
                return EvalFunctionCall(functionCall);
            default:
                throw new InvalidOperationException("the program has an invalid expression (" + expression.GetType().Name + ")");
        }
    }

    /// <summary>Plan 78: an element with a variable index, and/or a bit of a whole number.</summary>
    private PlcValue EvalAccess(BoundAccess access)
    {
        PlcValue value = access.Indices.Count == 0 ? Cell(access.Slot) : AccessCell(access.Slot, access.Indices);
        return access.Bit is { } bit ? PlcValue.Of(((value.I >> bit) & 1) != 0) : value;
    }

    private static PlcValue Round(IecType type, double value) => PlcValue.Of(type == IecType.Real ? (double)(float)value : value);

    private static long Truncate(double value) =>
        double.IsNaN(value) ? 0 : value >= 9.2e18 ? long.MaxValue : value <= -9.2e18 ? long.MinValue : (long)Math.Truncate(value);

    /// <summary>A value brought into another type the way a PLC does it: a real is cut off, a whole number wraps around.</summary>
    private static PlcValue Convert(PlcValue value, IecType from, IecType to)
    {
        switch (to.Kind)
        {
            case IecTypeKind.Bool:
                return PlcValue.Of(from.IsReal ? value.D != 0 : value.I != 0);
            case IecTypeKind.Real:
                return Round(to, from.IsReal ? value.D : value.I);
            case IecTypeKind.Time:
                return PlcValue.Of(from.IsReal ? Truncate(value.D) : value.I);
            default:
                return PlcValue.Of(TypeRules.Wrap(to, from.IsReal ? Truncate(value.D) : value.I));
        }
    }

    private PlcValue EvalUnary(BoundUnary unary)
    {
        PlcValue value = Eval(unary.Operand);
        switch (unary.Operator)
        {
            case "NOT":
                return unary.Type.Kind == IecTypeKind.Bool ? PlcValue.Of(value.I == 0) : PlcValue.Of(TypeRules.Wrap(unary.Type, ~value.I));
            case "-":
                return unary.Type.IsReal ? Round(unary.Type, -value.D) : PlcValue.Of(TypeRules.Wrap(unary.Type, unchecked(-value.I)));
            default:
                return value;
        }
    }

    private PlcValue EvalBinary(BoundBinary binary)
    {
        PlcValue a = Eval(binary.Left);
        PlcValue b = Eval(binary.Right);
        string op = binary.Operator;
        IecType operands = binary.Left.Type;
        IecType result = binary.Type;
        if (operands.IsReal)
        {
            double x = a.D;
            double y = b.D;
            switch (op)
            {
                case "+": return Round(result, x + y);
                case "-": return Round(result, x - y);
                case "*": return Round(result, x * y);
                case "/":
                    if (y == 0)
                    {
                        throw Stop(IecCodes.DivisionByZero, binary.Origin);
                    }

                    return Round(result, x / y);
                case "**": return Round(result, Math.Pow(x, y));
                case "=": return PlcValue.Of(x == y);
                case "<>": return PlcValue.Of(x != y);
                case "<": return PlcValue.Of(x < y);
                case ">": return PlcValue.Of(x > y);
                case "<=": return PlcValue.Of(x <= y);
                case ">=": return PlcValue.Of(x >= y);
            }
        }
        else
        {
            long x = a.I;
            long y = b.I;
            switch (op)
            {
                case "+": return PlcValue.Of(TypeRules.Wrap(result, unchecked(x + y)));
                case "-": return PlcValue.Of(TypeRules.Wrap(result, unchecked(x - y)));
                case "*": return PlcValue.Of(TypeRules.Wrap(result, unchecked(x * y)));
                case "/":
                    if (y == 0)
                    {
                        throw Stop(IecCodes.DivisionByZero, binary.Origin);
                    }

                    return PlcValue.Of(TypeRules.Wrap(result, x / y));
                case "MOD":
                    if (y == 0)
                    {
                        throw Stop(IecCodes.DivisionByZero, binary.Origin);
                    }

                    return PlcValue.Of(TypeRules.Wrap(result, x % y));
                case "AND": return PlcValue.Of(TypeRules.Wrap(result, x & y));
                case "OR": return PlcValue.Of(TypeRules.Wrap(result, x | y));
                case "XOR": return PlcValue.Of(TypeRules.Wrap(result, x ^ y));
                case "=": return PlcValue.Of(x == y);
                case "<>": return PlcValue.Of(x != y);
                case "<": return PlcValue.Of(x < y);
                case ">": return PlcValue.Of(x > y);
                case "<=": return PlcValue.Of(x <= y);
                case ">=": return PlcValue.Of(x >= y);
            }
        }

        throw new InvalidOperationException("operator " + op + " on " + operands.Name);
    }

    // ---------------------------------------------------------------- functions of the project (plan 77)

    /// <summary>
    /// The call of a function. The arguments are worked out first, in the frame of the caller (so <c>f(f(1))</c> and a call inside an argument are no problem);
    /// then the function gets its own set of values, filled with its start values (it keeps nothing between calls), the arguments go into its parameters, and
    /// its body runs on that set. The value is what the body left in the variable with the name of the function. A function never runs inside itself (a
    /// recursion is an error of the binder), so one set of values per function is enough.
    /// </summary>
    private PlcValue EvalFunctionCall(BoundFunctionCall call)
    {
        BoundFunction function = call.Function;
        var arguments = new PlcValue[call.Arguments.Count];
        for (int i = 0; i < arguments.Length; i++)
        {
            if (call.Arguments[i] is { } argument)
            {
                arguments[i] = Eval(argument);
            }
        }

        if (!_functionFrames.TryGetValue(function, out PlcValue[]? frame))
        {
            _functionFrames[function] = frame = new PlcValue[function.Slots.Count];
        }

        for (int i = function.ExternalCount; i < function.Slots.Count; i++)
        {
            frame[i] = PlcValue.FromInitial(function.Slots[i].Initial);
        }

        for (int i = 0; i < arguments.Length; i++)
        {
            if (call.Arguments[i] is not null)
            {
                frame[function.Parameters[i].Index] = arguments[i];
            }
        }

        PlcValue[] outerFrame = _frame;
        int outerBase = _base;
        string outerPou = _pou;
        _frame = frame;
        _base = 0;
        _pou = function.Name;
        try
        {
            Execute(function.Body);
        }
        finally
        {
            _frame = outerFrame;
            _base = outerBase;
            _pou = outerPou;
        }

        return frame[function.Result.Index];
    }

    // ---------------------------------------------------------------- standard functions

    private PlcValue EvalCall(BoundCall call)
    {
        var args = new PlcValue[call.Arguments.Count];
        for (int i = 0; i < args.Length; i++)
        {
            args[i] = Eval(call.Arguments[i]);
        }

        IecType type = call.Type;
        switch (call.Function.Kind)
        {
            case StandardFunctionKind.Abs:
                return type.IsReal ? PlcValue.Of(Math.Abs(args[0].D)) : PlcValue.Of(TypeRules.Wrap(type, Math.Abs(args[0].I)));
            case StandardFunctionKind.Sqrt:
                return Round(type, Math.Sqrt(args[0].D));
            case StandardFunctionKind.Min:
                return Pick(call, args, (x, y) => Less(type, y, x));
            case StandardFunctionKind.Max:
                return Pick(call, args, (x, y) => Less(type, x, y));
            case StandardFunctionKind.Limit:
            {
                PlcValue low = args[0];
                PlcValue value = args[1];
                PlcValue high = args[2];
                PlcValue floor = Less(type, value, low) ? low : value;
                return Less(type, high, floor) ? high : floor;
            }

            case StandardFunctionKind.Sel:
                return args[0].I != 0 ? args[2] : args[1];
            case StandardFunctionKind.Mux:
            {
                long index = Math.Clamp(args[0].I, 0, args.Length - 2);
                return args[1 + index];
            }

            case StandardFunctionKind.Shl or StandardFunctionKind.Shr or StandardFunctionKind.Rol or StandardFunctionKind.Ror:
                return PlcValue.Of(Shift(call.Function.Kind, type, args[0].I, args[1].I));
            case StandardFunctionKind.Trunc:
                return PlcValue.Of(TypeRules.Wrap(type, Truncate(args[0].D)));
            default:
                throw new InvalidOperationException("standard function " + call.Function.Name);
        }
    }

    private static bool Less(IecType type, PlcValue x, PlcValue y) => type.IsReal ? x.D < y.D : x.I < y.I;

    /// <summary>The argument that wins all comparisons <paramref name="replace"/> asks for, going from the first to the last.</summary>
    private static PlcValue Pick(BoundCall call, PlcValue[] args, Func<PlcValue, PlcValue, bool> replace)
    {
        PlcValue best = args[0];
        for (int i = 1; i < args.Length; i++)
        {
            if (replace(best, args[i]))
            {
                best = args[i];
            }
        }

        return best;
    }

    /// <summary>Shifts and rotates work on the bits of the type (8, 16 or 32), whatever its sign.</summary>
    private static long Shift(StandardFunctionKind kind, IecType type, long value, long count)
    {
        int bits = type.Bits;
        ulong mask = (1UL << bits) - 1;
        ulong pattern = (ulong)value & mask;
        int n = (int)Math.Clamp(count, 0, 1024);
        ulong result;
        switch (kind)
        {
            case StandardFunctionKind.Shl:
                result = n >= bits ? 0 : (pattern << n) & mask;
                break;
            case StandardFunctionKind.Shr:
                result = n >= bits ? 0 : pattern >> n;
                break;
            case StandardFunctionKind.Rol:
                n %= bits;
                result = n == 0 ? pattern : ((pattern << n) | (pattern >> (bits - n))) & mask;
                break;
            default:
                n %= bits;
                result = n == 0 ? pattern : ((pattern >> n) | (pattern << (bits - n))) & mask;
                break;
        }

        return TypeRules.Wrap(type, (long)result);
    }
}

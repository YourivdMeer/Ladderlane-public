namespace FactorySim.Core.Iec;

internal sealed partial class PouBinder
{
    private BoundExpression BindCall(CallExpression call)
    {
        string name = call.Target.FullName;
        IecOrigin origin = call.Origin;
        if (call.Target.Parts.Count == 1)
        {
            if (UnsupportedConstructs.StandardBlocks.Contains(name))
            {
                BindArgumentsOnly(call);
                Report(IecCodes.StandardBlockLater, origin, name.ToUpperInvariant());
                return new BoundInvalid(origin);
            }

            if (name.Equals("ADR", StringComparison.OrdinalIgnoreCase) || name.Equals("SIZEOF", StringComparison.OrdinalIgnoreCase))
            {
                ReportConstruct(name.ToUpperInvariant(), origin);
                return new BoundInvalid(origin);
            }

            if (StandardFunctions.Lookup(name) is { } function)
            {
                return BindStandard(call, function);
            }
        }

        // A variable of a type that is not supported (an instance of a function block): its type was reported where it was declared.
        VariableSlot? slot = FindSlot(call.Target);
        BindArgumentsOnly(call);
        if (slot is not null)
        {
            _used.Add(slot.Index);
            if (slot.Type.IsUnknown)
            {
                return new BoundInvalid(origin);
            }
        }

        Report(IecCodes.UnknownFunction, origin, name);
        return new BoundInvalid(origin);
    }

    /// <summary>Binds the values of the arguments only to report what is wrong in them and to mark the variables as used.</summary>
    private void BindArgumentsOnly(CallExpression call)
    {
        foreach (CallArgument argument in call.Arguments)
        {
            BindExpression(argument.Value);
        }
    }

    private BoundExpression BindStandard(CallExpression call, StandardFunction function)
    {
        IecOrigin origin = call.Origin;
        bool named = call.Arguments.Any(a => a.Name is not null || a.IsOutput);
        var args = call.Arguments.Select(a => BindExpression(a.Value)).ToList();
        if (named)
        {
            Report(IecCodes.NamedArguments, origin, function.Name);
            return new BoundInvalid(origin);
        }

        if (args.Count < function.MinArguments || args.Count > function.MaxArguments)
        {
            Report(IecCodes.WrongArgumentCount, origin, function.Name, function.ArgumentText, args.Count);
            return new BoundInvalid(origin);
        }

        if (args.Any(a => a.Type.IsUnknown))
        {
            return new BoundInvalid(origin);
        }

        switch (function.Kind)
        {
            case StandardFunctionKind.Conversion:
            {
                BoundExpression value = Coerce(args[0], function.From!);
                return value is BoundInvalid ? value : MakeConversion(value, function.To!);
            }

            case StandardFunctionKind.Abs:
            {
                IecType type = ConcreteType(args[0].Type);
                return type.IsNumeric ? Call(origin, function, type, Coerce(args[0], type)) : NotApplicable(origin, function.Name, type);
            }

            case StandardFunctionKind.Sqrt:
            {
                IecType type = args[0].Type;
                if (!type.IsNumeric)
                {
                    return NotApplicable(origin, function.Name, type);
                }

                IecType result = type == IecType.Lreal ? IecType.Lreal : IecType.Real;
                return Call(origin, function, result, Coerce(args[0], result));
            }

            case StandardFunctionKind.Min or StandardFunctionKind.Max or StandardFunctionKind.Limit:
            {
                IecType? type = CommonOf(args, 0, origin);
                return type is null ? new BoundInvalid(origin) : CallCommon(origin, function, type, args, 0);
            }

            case StandardFunctionKind.Sel:
            {
                if (args[0].Type.Kind != IecTypeKind.Bool)
                {
                    Report(IecCodes.ConditionNotBool, args[0].Origin, args[0].Type.Name);
                    return new BoundInvalid(origin);
                }

                IecType? type = CommonOf(args, 1, origin);
                return type is null ? new BoundInvalid(origin) : CallCommon(origin, function, type, args, 1);
            }

            case StandardFunctionKind.Mux:
            {
                if (!args[0].Type.IsInteger)
                {
                    return NotApplicable(origin, function.Name, args[0].Type);
                }

                IecType? type = CommonOf(args, 1, origin);
                return type is null ? new BoundInvalid(origin) : CallCommon(origin, function, type, args, 1);
            }

            case StandardFunctionKind.Shl or StandardFunctionKind.Shr or StandardFunctionKind.Rol or StandardFunctionKind.Ror:
            {
                IecType type = ConcreteType(args[0].Type);
                if (type.Kind is not (IecTypeKind.Int or IecTypeKind.Bits))
                {
                    return NotApplicable(origin, function.Name, type);
                }

                if (!args[1].Type.IsInteger)
                {
                    return NotApplicable(origin, function.Name, args[1].Type);
                }

                BoundExpression value = Coerce(args[0], type);
                BoundExpression count = Coerce(args[1], IecType.Dint);
                return value is BoundInvalid || count is BoundInvalid ? new BoundInvalid(origin) : Call(origin, function, type, value, count);
            }

            default:
            {
                // TRUNC
                IecType type = ConcreteType(args[0].Type);
                return type.IsNumeric ? Call(origin, function, IecType.Dint, Coerce(args[0], type)) : NotApplicable(origin, function.Name, type);
            }
        }
    }

    private BoundExpression NotApplicable(IecOrigin origin, string name, IecType type)
    {
        Report(IecCodes.OperatorNotApplicable, origin, name, type.Name);
        return new BoundInvalid(origin);
    }

    private static BoundExpression Call(IecOrigin origin, StandardFunction function, IecType type, params BoundExpression[] args) =>
        args.Any(a => a is BoundInvalid) ? new BoundInvalid(origin) : new BoundCall(origin, type, function, args);

    /// <summary>The type the arguments from <paramref name="first"/> on have in common; null (after a message) when they do not fit together.</summary>
    private IecType? CommonOf(IReadOnlyList<BoundExpression> args, int first, IecOrigin origin)
    {
        IecType type = args[first].Type;
        for (int i = first + 1; i < args.Count; i++)
        {
            IecType next = args[i].Type;
            if (type.IsNumeric && next.IsNumeric)
            {
                type = TypeRules.CommonNumeric(type, next)!;
            }
            else if (type != next)
            {
                Report(IecCodes.OperandMismatch, args[i].Origin, type.Name, next.Name);
                return null;
            }
        }

        return ConcreteType(type);
    }

    private BoundExpression CallCommon(IecOrigin origin, StandardFunction function, IecType type, IReadOnlyList<BoundExpression> args, int first)
    {
        var converted = new List<BoundExpression>();
        for (int i = 0; i < args.Count; i++)
        {
            converted.Add(i < first ? args[i] : Coerce(args[i], type));
        }

        return Call(origin, function, type, converted.ToArray());
    }
}

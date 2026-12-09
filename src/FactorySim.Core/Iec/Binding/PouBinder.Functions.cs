namespace FactorySim.Core.Iec;

/// <summary>Plan 77: the call of a function of the project.</summary>
internal sealed partial class PouBinder
{
    /// <summary>
    /// <c>Max3(a, b, c)</c> or <c>Max3(x := a, z := c)</c>: the values go in the order of the parameters, or each has the name of its parameter in front of it, not
    /// both. A parameter that is left out of a call with names keeps its start value; a call in order needs all of them. A function inside the same function is a
    /// recursion, which is reported with its chain. The result is a value with the type of the function.
    /// </summary>
    private BoundExpression BindFunctionCall(CallExpression call, FunctionEntry entry)
    {
        IecOrigin origin = call.Origin;
        BoundFunction? function = _blocks!.Resolve(entry, origin, _diagnostics);
        if (function is null)
        {
            BindArgumentsOnly(call);
            return new BoundInvalid(origin);
        }

        IReadOnlyList<VariableSlot> parameters = function.Parameters;
        bool named = call.Arguments.Any(a => a.Name is not null);
        bool ok = true;
        if (named && call.Arguments.Any(a => a.Name is null))
        {
            Report(IecCodes.FunctionArgumentsMixed, origin, function.Name);
            BindArgumentsOnly(call);
            return new BoundInvalid(origin);
        }

        var values = new BoundExpression?[parameters.Count];
        if (named)
        {
            var given = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (CallArgument argument in call.Arguments)
            {
                int index = -1;
                for (int i = 0; i < parameters.Count; i++)
                {
                    if (parameters[i].Name.Equals(argument.Name, StringComparison.OrdinalIgnoreCase))
                    {
                        index = i;
                        break;
                    }
                }

                if (index < 0)
                {
                    string list = parameters.Count == 0 ? "-" : string.Join(", ", parameters.Select(p => p.Name));
                    Report(IecCodes.FunctionNoSuchParameter, argument.Origin, function.Name, argument.Name, list);
                    BindExpression(argument.Value);
                    ok = false;
                    continue;
                }

                if (argument.IsOutput)
                {
                    ReportConstruct("output argument of a function", argument.Origin);
                    BindExpression(argument.Value);
                    ok = false;
                    continue;
                }

                if (!given.Add(parameters[index].Name))
                {
                    Report(IecCodes.BlockArgumentTwice, argument.Origin, parameters[index].Name);
                    BindExpression(argument.Value);
                    ok = false;
                    continue;
                }

                ok &= BindFunctionArgument(argument, parameters[index], values, index);
            }
        }
        else
        {
            if (call.Arguments.Count != parameters.Count)
            {
                Report(IecCodes.WrongArgumentCount, origin, function.Name, parameters.Count.ToString(System.Globalization.CultureInfo.InvariantCulture), call.Arguments.Count);
                BindArgumentsOnly(call);
                return new BoundInvalid(origin);
            }

            for (int i = 0; i < parameters.Count; i++)
            {
                CallArgument argument = call.Arguments[i];
                if (argument.IsOutput)
                {
                    ReportConstruct("output argument of a function", argument.Origin);
                    BindExpression(argument.Value);
                    ok = false;
                    continue;
                }

                ok &= BindFunctionArgument(argument, parameters[i], values, i);
            }
        }

        if (!ok || function.ReturnType.IsUnknown)
        {
            return new BoundInvalid(origin);
        }

        return new BoundFunctionCall(origin, function.ReturnType, function, values);
    }

    /// <summary>The value of one argument, in the type of its parameter; false after a message (or when the parameter has an unknown type, which was reported where it is declared).</summary>
    private bool BindFunctionArgument(CallArgument argument, VariableSlot parameter, BoundExpression?[] values, int index)
    {
        BoundExpression value = BindExpression(argument.Value);
        if (parameter.Type.IsUnknown || value is BoundInvalid || value.Type.IsUnknown)
        {
            return false;
        }

        value = ConvertForAssignment(value, parameter.Type);
        if (value is BoundInvalid)
        {
            return false;
        }

        values[index] = value;
        return true;
    }
}

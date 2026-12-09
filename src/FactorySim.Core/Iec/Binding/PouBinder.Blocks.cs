namespace FactorySim.Core.Iec;

/// <summary>Plan 76: the call of an instance of a function block.</summary>
internal sealed partial class PouBinder
{
    /// <summary>
    /// <c>inst(IN := x, PT := T#1s, Q =&gt; y, io := v);</c>. Every value has the name of its parameter in front of it. The call becomes: assignments into the
    /// variables of the instance (inputs, and the <c>VAR_IN_OUT</c> variables), the body of the block, and assignments out of it (the outputs
    /// given with <c>=&gt;</c>, and the <c>VAR_IN_OUT</c> variables back to the caller). A <c>VAR_IN_OUT</c> is copied in and out rather than shared, which is the
    /// same as long as nothing else changes that variable during the call. An input that is left out keeps the value it had.
    /// </summary>
    private BoundStatement? BindBlockCall(CallStatement statement, VariableSlot instance)
    {
        CallExpression call = statement.Call;
        _used.Add(instance.Index);
        BoundFunctionBlock? layout = _blocks?.Find(instance.Type.Name)?.Bound;
        if (layout is null)
        {
            BindArgumentsOnly(call);
            return null;
        }

        if (IsPrivateMember(instance))
        {
            ReportPrivate(instance, call.Target.FullName, call.Target.Origin);
            BindArgumentsOnly(call);
            return null;
        }

        List<VariableSlot> parameters = layout.Slots.Skip(layout.ExternalCount)
            .Where(s => s.Instance is null && s.StructName is null && s.Kind is VarKind.Input or VarKind.Output or VarKind.InOut)
            .ToList();
        var before = new List<BoundStatement>();
        var after = new List<BoundStatement>();
        var given = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        bool ok = true;
        foreach (CallArgument argument in call.Arguments)
        {
            if (argument.Name is null)
            {
                Report(IecCodes.BlockArgumentUnnamed, argument.Origin, instance.FullName);
                BindExpression(argument.Value);
                ok = false;
                continue;
            }

            VariableSlot? parameter = parameters.FirstOrDefault(p => p.Name.Equals(argument.Name, StringComparison.OrdinalIgnoreCase));
            if (parameter is null)
            {
                string list = parameters.Count == 0 ? "-" : string.Join(", ", parameters.Select(p => p.Name));
                Report(IecCodes.BlockNoSuchParameter, argument.Origin, layout.Name, argument.Name, list);
                BindExpression(argument.Value);
                ok = false;
                continue;
            }

            if (!given.Add(parameter.Name))
            {
                Report(IecCodes.BlockArgumentTwice, argument.Origin, parameter.Name);
                BindExpression(argument.Value);
                ok = false;
                continue;
            }

            if (parameter.Type.IsStruct || parameter.Type.IsArray)
            {
                // A whole structure or array as the value of a parameter is not supported yet; its fields and elements are parameters of their own (inst.p.x, inst.a[1]).
                ReportConstruct(parameter.Type.IsArray ? "array as argument" : "structure as argument", argument.Origin);
                MarkUsed(argument.Value);
                ok = false;
                continue;
            }

            bool wantsOutput = parameter.Kind == VarKind.Output;
            if (argument.IsOutput != wantsOutput)
            {
                Report(IecCodes.BlockArgumentOperator, argument.Origin, parameter.Name, wantsOutput ? "=>" : ":=");
                BindExpression(argument.Value);
                ok = false;
                continue;
            }

            VariableSlot member = _locals[instance.Name + "." + parameter.Name];
            ok &= parameter.Kind switch
            {
                VarKind.Input => BindInput(argument, member, before),
                VarKind.Output => BindOutput(argument, parameter, member, after),
                _ => BindInOut(argument, parameter, member, before, after),
            };
        }

        foreach (VariableSlot parameter in parameters.Where(p => p.Kind == VarKind.InOut && !given.Contains(p.Name) && !p.Type.IsUnknown))
        {
            Report(IecCodes.InOutMissing, call.Origin, parameter.Name, layout.Name);
            ok = false;
        }

        return ok ? new BoundBlockCall(statement.Origin, layout, instance.Index + 1, before, after) : null;
    }

    /// <summary>Marks the variable behind a name as used, without a message, so that an argument that is not bound does not cause a warning that it is never used.</summary>
    private void MarkUsed(Expression expression)
    {
        if (expression is NameExpression name && FindSlot(name) is { } slot)
        {
            Use(slot);
        }
    }

    /// <summary><c>IN := value</c>: the value goes into the input of the instance, as into any variable.</summary>
    private bool BindInput(CallArgument argument, VariableSlot member, List<BoundStatement> before)
    {
        BoundExpression value = BindExpression(argument.Value);
        if (member.Type.IsUnknown || value is BoundInvalid)
        {
            return false;
        }

        value = ConvertForAssignment(value, member.Type);
        if (value is BoundInvalid)
        {
            return false;
        }

        before.Add(new BoundAssignment(argument.Origin, member, value));
        return true;
    }

    /// <summary><c>Q =&gt; variable</c>: after the call the output goes into the variable (or the element of an array), as into any variable.</summary>
    private bool BindOutput(CallArgument argument, VariableSlot parameter, VariableSlot member, List<BoundStatement> after)
    {
        AccessPath? target = TargetOf(argument, parameter);
        if (target is null || target.Type.IsUnknown || member.Type.IsUnknown)
        {
            return false;
        }

        BoundExpression value = ConvertForAssignment(new BoundVariable(argument.Origin, member.Type, member), target.Type);
        if (value is BoundInvalid)
        {
            return false;
        }

        after.Add(WriteOf(argument.Origin, target, value));
        return true;
    }

    /// <summary><c>io := variable</c>: the variable must be of the same type; it goes in before the call and comes back after it.</summary>
    private bool BindInOut(CallArgument argument, VariableSlot parameter, VariableSlot member, List<BoundStatement> before, List<BoundStatement> after)
    {
        AccessPath? target = TargetOf(argument, parameter);
        if (target is null || target.Type.IsUnknown || member.Type.IsUnknown)
        {
            return false;
        }

        if (target.Type != member.Type)
        {
            Report(IecCodes.InOutTypeMismatch, argument.Origin, parameter.Name, member.Type.Name, target.Slot.FullName, target.Type.Name);
            return false;
        }

        before.Add(new BoundAssignment(argument.Origin, member, ReadOf(argument.Origin, target)));
        after.Add(WriteOf(argument.Origin, target, new BoundVariable(argument.Origin, member.Type, member)));
        return true;
    }

    /// <summary>The place behind the value of a <c>=&gt;</c> or a <c>VAR_IN_OUT</c>: a variable, or an element of an array or a bit. Null after a message: a value is no variable.</summary>
    private AccessPath? TargetOf(CallArgument argument, VariableSlot parameter)
    {
        if (argument.Value is NameExpression name)
        {
            return ResolveTarget(name) is { } slot ? AccessPath.Of(slot) : null;
        }

        if (argument.Value is AccessExpression access)
        {
            return ResolveAccessTarget(access);
        }

        BindExpression(argument.Value);
        if (argument.Value is not UnsupportedExpression)
        {
            Report(IecCodes.BlockArgumentNotVariable, argument.Origin, parameter.Name);
        }

        return null;
    }
}

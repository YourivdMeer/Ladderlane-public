namespace FactorySim.Core.Iec;

internal sealed partial class PouBinder
{
    private IReadOnlyList<BoundStatement> BindStatements(IEnumerable<Statement> statements)
    {
        var bound = new List<BoundStatement>();
        foreach (Statement statement in statements)
        {
            if (BindStatement(statement) is { } result)
            {
                bound.Add(result);
            }
        }

        return bound;
    }

    private BoundStatement? BindStatement(Statement statement) => statement switch
    {
        AssignmentStatement assignment => BindAssignment(assignment),
        CallStatement call => BindCallStatement(call),
        IfStatement ifStatement => BindIf(ifStatement),
        CaseStatement caseStatement => BindCase(caseStatement),
        ForStatement forStatement => BindFor(forStatement),
        WhileStatement whileStatement => BindWhile(whileStatement),
        RepeatStatement repeat => BindRepeat(repeat),
        ExitStatement exit => BindExit(exit),
        ReturnStatement returnStatement => new BoundReturn(returnStatement.Origin),
        UnsupportedStatement unsupported => UnsupportedStatementResult(unsupported),
        _ => null,
    };

    private BoundStatement? UnsupportedStatementResult(UnsupportedStatement statement)
    {
        ReportConstruct(statement.Construct, statement.Origin);
        return null;
    }

    private BoundStatement? BindAssignment(AssignmentStatement assignment)
    {
        AccessPath? path = null;
        if (assignment.Target is NameExpression name)
        {
            VariableSlot? slot = ResolveTarget(name);
            path = slot is null ? null : AccessPath.Of(slot);
        }
        else if (assignment.Target is AccessExpression access)
        {
            path = ResolveAccessTarget(access);
        }
        else if (assignment.Target is UnsupportedExpression unsupported)
        {
            ReportConstruct(unsupported.Construct, unsupported.Origin);
        }

        if (path is { Slot.Type.IsPlaceholder: true } && path.Bit is null)
        {
            if (!path.IsPlain)
            {
                // a structure or an array element whose place is worked out while the program runs: its fields are not copied one by one
                ReportConstruct("structure with a variable index", assignment.Target.Origin);
                BindExpression(assignment.Value);
                return null;
            }

            if (path.Slot.Type.IsStruct || path.Slot.Type.IsArray)
            {
                return BindAggregateAssignment(assignment, path.Slot);
            }
        }

        BoundExpression value = BindExpression(assignment.Value);
        if (path is null || path.Type.IsUnknown)
        {
            return null;
        }

        value = ConvertForAssignment(value, path.Type);
        return value is BoundInvalid ? null : WriteOf(assignment.Origin, path, value);
    }

    private BoundStatement? BindCallStatement(CallStatement statement)
    {
        // The call of an instance of a function block (plan 76): a name that is declared as an instance wins over a function of that name.
        if (FindSlot(statement.Call.Target) is { Type.IsBlock: true } instance)
        {
            return BindBlockCall(statement, instance);
        }

        BoundExpression call = BindCall(statement.Call);
        return call is BoundInvalid ? null : new BoundCallStatement(statement.Origin, call);
    }

    private BoundExpression BindCondition(Expression expression)
    {
        BoundExpression condition = BindExpression(expression);
        if (condition.Type.IsUnknown || condition.Type.Kind == IecTypeKind.Bool)
        {
            return condition;
        }

        Report(IecCodes.ConditionNotBool, condition.Origin, condition.Type.Name);
        return new BoundInvalid(condition.Origin);
    }

    private BoundStatement? BindIf(IfStatement statement)
    {
        var branches = new List<BoundIfBranch>();
        foreach (IfBranch branch in statement.Branches)
        {
            BoundExpression condition = BindCondition(branch.Condition);
            branches.Add(new BoundIfBranch(branch.Origin, condition, BindStatements(branch.Body)));
        }

        return new BoundIf(statement.Origin, branches, statement.ElseBody is null ? null : BindStatements(statement.ElseBody));
    }

    private BoundStatement? BindCase(CaseStatement statement)
    {
        BoundExpression selector = BindExpression(statement.Selector);
        IecType type = ConcreteType(selector.Type);
        bool usable = type.IsInteger || type.IsEnum;
        if (!usable && !type.IsUnknown)
        {
            Report(IecCodes.CaseNotInteger, selector.Origin);
        }

        if (usable)
        {
            selector = Coerce(selector, type);
        }

        var branches = new List<BoundCaseBranch>();
        foreach (CaseBranch branch in statement.Branches)
        {
            var labels = new List<BoundCaseLabel>();
            foreach (CaseLabel label in branch.Labels)
            {
                long? from = LabelValue(label.From, type, usable);
                long? to = label.To is null ? from : LabelValue(label.To, type, usable);
                if (from is not null && to is not null)
                {
                    labels.Add(new BoundCaseLabel(from.Value, to.Value));
                }
            }

            branches.Add(new BoundCaseBranch(branch.Origin, labels, BindStatements(branch.Body)));
        }

        IReadOnlyList<BoundStatement>? elseBody = statement.ElseBody is null ? null : BindStatements(statement.ElseBody);
        return usable ? new BoundCase(statement.Origin, selector, branches, elseBody) : null;
    }

    /// <summary>The fixed value of a CASE label; null (with a message when it is not just a consequence of an earlier one) when it is not a fixed whole number.</summary>
    private long? LabelValue(Expression expression, IecType selectorType, bool usable)
    {
        BoundExpression value = BindExpression(expression);
        if (!usable || value.Type.IsUnknown)
        {
            return null;
        }

        value = Coerce(value, selectorType);
        if (value is BoundInvalid)
        {
            return null;
        }

        if (value is BoundConstant { Value: long number })
        {
            return number;
        }

        Report(IecCodes.CaseNotInteger, expression.Origin);
        return null;
    }

    private BoundStatement? BindFor(ForStatement statement)
    {
        VariableSlot? counter = ResolveSlot(statement.Counter);
        if (counter is not null)
        {
            Use(counter);
            if (counter.IsExternal || counter.IsConstant || (counter.Type.Kind != IecTypeKind.Int && !counter.Type.IsUnknown))
            {
                Report(IecCodes.ForCounterInvalid, statement.Counter.Origin);
                counter = null;
            }
            else if (counter.Type.IsUnknown)
            {
                counter = null;
            }
        }

        BoundExpression from = BindExpression(statement.From);
        BoundExpression to = BindExpression(statement.To);
        BoundExpression? step = statement.Step is null ? null : BindExpression(statement.Step);
        _loopDepth++;
        IReadOnlyList<BoundStatement> body = BindStatements(statement.Body);
        _loopDepth--;
        if (counter is null)
        {
            return null;
        }

        from = ConvertForAssignment(from, counter.Type);
        to = ConvertForAssignment(to, counter.Type);
        step = step is null ? null : ConvertForAssignment(step, counter.Type);
        if (from is BoundInvalid || to is BoundInvalid || step is BoundInvalid)
        {
            return null;
        }

        return new BoundFor(statement.Origin, counter, from, to, step, body);
    }

    private BoundStatement? BindWhile(WhileStatement statement)
    {
        BoundExpression condition = BindCondition(statement.Condition);
        _loopDepth++;
        IReadOnlyList<BoundStatement> body = BindStatements(statement.Body);
        _loopDepth--;
        return new BoundWhile(statement.Origin, condition, body);
    }

    private BoundStatement? BindRepeat(RepeatStatement statement)
    {
        _loopDepth++;
        IReadOnlyList<BoundStatement> body = BindStatements(statement.Body);
        _loopDepth--;
        return new BoundRepeat(statement.Origin, body, BindCondition(statement.Until));
    }

    private BoundStatement? BindExit(ExitStatement statement)
    {
        if (_loopDepth == 0)
        {
            Report(IecCodes.ExitOutsideLoop, statement.Origin);
            return null;
        }

        return new BoundExit(statement.Origin);
    }
}

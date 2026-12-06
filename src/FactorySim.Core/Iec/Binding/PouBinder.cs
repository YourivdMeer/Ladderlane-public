namespace FactorySim.Core.Iec;

/// <summary>Binds one program. The work is spread over the files <c>PouBinder.*.cs</c>.</summary>
internal sealed partial class PouBinder
{
    private readonly string _name;
    private readonly IecOrigin _origin;
    private readonly IReadOnlyList<ExternalSymbol> _externals;
    private readonly List<IecDiagnostic> _diagnostics;
    private readonly List<VariableSlot> _slots = new();
    private readonly Dictionary<string, VariableSlot> _locals = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, VariableSlot> _externalsByFull = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, List<VariableSlot>> _externalsByBare = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<int> _used = new();
    private int _externalCount;
    private int _loopDepth;

    public PouBinder(string name, IecOrigin origin, IReadOnlyList<ExternalSymbol> externals, List<IecDiagnostic> diagnostics)
    {
        _name = name;
        _origin = origin;
        _externals = externals;
        _diagnostics = diagnostics;
    }

    public BoundProgram Bind(IReadOnlyList<VariableBlock> declarations, IReadOnlyList<Statement> body)
    {
        foreach (ExternalSymbol symbol in _externals)
        {
            if (_externalsByFull.ContainsKey(symbol.FullName))
            {
                continue;
            }

            var slot = new VariableSlot(_slots.Count, symbol.Name, symbol.Gvl, symbol.Type, true, symbol.IsConstant, symbol.Initial ?? DefaultValue(symbol.Type), null, symbol.IsInput);
            _slots.Add(slot);
            _externalsByFull[symbol.FullName] = slot;
            if (!_externalsByBare.TryGetValue(symbol.Name, out List<VariableSlot>? same))
            {
                _externalsByBare[symbol.Name] = same = new List<VariableSlot>();
            }

            same.Add(slot);
        }

        _externalCount = _slots.Count;
        foreach (VariableBlock block in declarations)
        {
            DeclareBlock(block);
        }

        IReadOnlyList<BoundStatement> statements = BindStatements(body);
        foreach (VariableSlot slot in _slots.Skip(_externalCount).Where(s => !_used.Contains(s.Index)))
        {
            Report(IecCodes.UnusedVariable, slot.Origin ?? _origin, slot.Name);
        }

        return new BoundProgram(_name, _origin, _externalCount, _slots, statements);
    }

    /// <summary>Adds a message of a construct that is not supported, to a list; see <see cref="UnsupportedConstructs"/>.</summary>
    public static void ReportConstruct(List<IecDiagnostic> diagnostics, string construct, IecOrigin origin)
    {
        string code = UnsupportedConstructs.IsPlannedLater(construct) ? IecCodes.NotYetSupported : IecCodes.NotPlanned;
        diagnostics.Add(new IecDiagnostic(code, IecCodes.DefaultSeverity(code), origin, new object?[] { construct }));
    }

    private void ReportConstruct(string construct, IecOrigin origin) => ReportConstruct(_diagnostics, construct, origin);

    private void Report(string code, IecOrigin origin, params object?[] args) =>
        _diagnostics.Add(new IecDiagnostic(code, IecCodes.DefaultSeverity(code), origin, args));

    private static object? DefaultValue(IecType type) => type.Kind switch
    {
        IecTypeKind.Bool => false,
        IecTypeKind.Int or IecTypeKind.Bits or IecTypeKind.Time => 0L,
        IecTypeKind.Real => 0.0,
        _ => null,
    };

    // ---------------------------------------------------------------- declarations

    private void DeclareBlock(VariableBlock block)
    {
        string? unsupportedKeyword = block.Kind switch
        {
            VarKind.InOut => "VAR_IN_OUT",
            VarKind.External => "VAR_EXTERNAL",
            VarKind.Temp => "VAR_TEMP",
            _ => null,
        };
        if (unsupportedKeyword is not null)
        {
            ReportConstruct(unsupportedKeyword, block.Origin);
        }

        if (block.IsRetain || block.IsPersistent)
        {
            Report(
                IecCodes.RetainIgnored,
                block.Origin,
                block.IsPersistent ? "PERSISTENT" : "RETAIN",
                string.Join(", ", block.Variables.Select(v => v.Name)));
        }

        foreach (VariableDeclaration variable in block.Variables)
        {
            if (block.Kind is VarKind.Input or VarKind.Output)
            {
                Report(IecCodes.InputOutputInProgram, variable.Origin, block.Kind == VarKind.Input ? "VAR_INPUT" : "VAR_OUTPUT", variable.Name);
            }

            DeclareVariable(block, variable);
        }
    }

    private void DeclareVariable(VariableBlock block, VariableDeclaration variable)
    {
        IecType type = ResolveType(variable.Type);
        if (variable.Address is not null)
        {
            Report(IecCodes.AddressNotUsed, variable.Origin, variable.Address);
        }

        if (_locals.ContainsKey(variable.Name))
        {
            Report(IecCodes.DuplicateName, variable.Origin, variable.Name);
            return;
        }

        if (_externalsByBare.ContainsKey(variable.Name) || _externalsByFull.ContainsKey(variable.Name))
        {
            Report(IecCodes.ShadowsGlobal, variable.Origin, variable.Name);
        }

        object? initial = InitialValue(variable, type, block.IsConstant);
        var slot = new VariableSlot(_slots.Count, variable.Name, string.Empty, type, false, block.IsConstant, initial, variable.Origin);
        _slots.Add(slot);
        _locals[variable.Name] = slot;
    }

    private IecType ResolveType(TypeNode node) => ResolveType(node, _diagnostics);

    /// <summary>The type of a declaration; a type that does not exist or is not supported is reported and becomes <see cref="IecType.Unknown"/>.</summary>
    internal static IecType ResolveType(TypeNode node, List<IecDiagnostic> diagnostics)
    {
        void Add(string code, IecOrigin origin, object? arg) =>
            diagnostics.Add(new IecDiagnostic(code, IecCodes.DefaultSeverity(code), origin, new[] { arg }));

        switch (node)
        {
            case NamedType named:
                if (IecType.FromName(named.Name) is { } type)
                {
                    return type;
                }

                if (UnsupportedConstructs.StandardBlocks.Contains(named.Name))
                {
                    Add(IecCodes.StandardBlockLater, named.Origin, named.Name.ToUpperInvariant());
                }
                else if (UnsupportedConstructs.TypesNotPlanned.Contains(named.Name))
                {
                    ReportConstruct(diagnostics, named.Name.ToUpperInvariant(), named.Origin);
                }
                else
                {
                    Add(IecCodes.UnknownType, named.Origin, named.Name);
                }

                return IecType.Unknown;
            case UnsupportedType unsupported:
                ReportConstruct(diagnostics, unsupported.Construct, unsupported.Origin);
                return IecType.Unknown;
            default:
                return IecType.Unknown;
        }
    }

    /// <summary>The value a variable has at a cold start: its checked start value, or the default of its type.</summary>
    internal object? InitialValue(VariableDeclaration variable, IecType type, bool isConstant)
    {
        object? initial = DefaultValue(type);
        if (variable.Initial is not null)
        {
            BoundExpression value = ConvertForAssignment(BindExpression(variable.Initial), type);
            if (value is BoundConstant constant && !type.IsUnknown)
            {
                initial = constant.Value;
            }
            else if (value is not BoundInvalid && !type.IsUnknown)
            {
                Report(IecCodes.NotConstant, variable.Initial.Origin, variable.Name);
            }
        }
        else if (isConstant && !type.IsUnknown)
        {
            Report(IecCodes.NotConstant, variable.Origin, variable.Name);
        }

        return initial;
    }

    // ---------------------------------------------------------------- names

    /// <summary>The variable behind a name, without a message when there is none.</summary>
    private VariableSlot? FindSlot(NameExpression name)
    {
        string full = name.FullName;
        if (_locals.TryGetValue(full, out VariableSlot? local))
        {
            return local;
        }

        if (name.Parts.Count == 1 && _externalsByBare.TryGetValue(full, out List<VariableSlot>? same) && same.Count == 1)
        {
            return same[0];
        }

        return _externalsByFull.GetValueOrDefault(full);
    }

    /// <summary>The variable behind a name; when there is none, a message and null (nothing more for a member of a variable of an unknown type).</summary>
    private VariableSlot? ResolveSlot(NameExpression name)
    {
        VariableSlot? slot = FindSlot(name);
        if (slot is not null)
        {
            return slot;
        }

        if (name.Parts.Count > 1 && _locals.TryGetValue(name.Parts[0], out VariableSlot? owner) && owner.Type.IsUnknown)
        {
            _used.Add(owner.Index);
            return null;
        }

        string full = name.FullName;
        IEnumerable<string> known = _locals.Keys
            .Concat(_externalsByFull.Keys)
            .Concat(_externalsByBare.Where(p => p.Value.Count == 1).Select(p => p.Key));
        string? suggestion = NameSuggestions.Closest(full, known);
        if (suggestion is null)
        {
            Report(IecCodes.UnknownNameNoSuggestion, name.Origin, full);
        }
        else
        {
            Report(IecCodes.UnknownName, name.Origin, full, suggestion);
        }

        return null;
    }
}

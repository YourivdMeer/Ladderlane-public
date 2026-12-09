namespace FactorySim.Core.Iec;

/// <summary>Binds one program or one function block. The work is spread over the files <c>PouBinder.*.cs</c>.</summary>
internal sealed partial class PouBinder
{
    private readonly string _name;
    private readonly IecOrigin _origin;
    private readonly IReadOnlyList<ExternalSymbol> _externals;
    private readonly List<IecDiagnostic> _diagnostics;
    private readonly BlockRegistry? _blocks;
    private readonly PouKind _kind;
    private readonly List<VariableSlot> _slots = new();
    private readonly List<VariableSlot> _temps = new();
    private readonly Dictionary<string, VariableSlot> _locals = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, VariableSlot> _externalsByFull = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, List<VariableSlot>> _externalsByBare = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<int> _used = new();
    private int _externalCount;
    private int _loopDepth;

    // Plan 77: a function has a variable with its own name for the value it gives; the type of a function is declared before its variables.
    private TypeNode? _returnTypeNode;
    private VariableSlot? _result;

    // Plan 77: the enumeration whose start value is being worked out (its members are known, but the type is not yet in the registry).
    private IecType? _ownEnum;

    public PouBinder(
        string name,
        IecOrigin origin,
        IReadOnlyList<ExternalSymbol> externals,
        List<IecDiagnostic> diagnostics,
        BlockRegistry? blocks = null,
        PouKind kind = PouKind.Program)
    {
        _name = name;
        _origin = origin;
        _externals = externals;
        _diagnostics = diagnostics;
        _blocks = blocks;
        _kind = kind;
    }

    public BoundProgram Bind(IReadOnlyList<VariableBlock> declarations, IReadOnlyList<Statement> body)
    {
        IReadOnlyList<BoundStatement> statements = BindUnit(declarations, body);
        return new BoundProgram(_name, _origin, _externalCount, _slots, statements) { Temps = _temps };
    }

    /// <summary>Plan 76: binds a function block. The block is bound once; an instance lays out a copy of its variables (see <see cref="DeclareInstance"/>).</summary>
    public BoundFunctionBlock BindBlock(IReadOnlyList<VariableBlock> declarations, IReadOnlyList<Statement> body)
    {
        IReadOnlyList<BoundStatement> statements = BindUnit(declarations, body);
        return new BoundFunctionBlock(_name, _origin, _externalCount, _slots, statements) { Temps = _temps };
    }

    /// <summary>
    /// Plan 77: binds a function. It gets, behind the external symbols, a variable with its own name that holds the value it gives, and then its declared variables. Only
    /// <c>VAR_INPUT</c>, <c>VAR</c> and <c>VAR_TEMP</c> are used; a function keeps nothing, so every call starts from the start values.
    /// </summary>
    public BoundFunction BindFunction(TypeNode? returnType, IReadOnlyList<VariableBlock> declarations, IReadOnlyList<Statement> body)
    {
        _returnTypeNode = returnType;
        IReadOnlyList<BoundStatement> statements = BindUnit(declarations, body);
        VariableSlot result = _result ?? new VariableSlot(_slots.Count, _name, string.Empty, IecType.Unknown, false, false, null, _origin);
        List<VariableSlot> parameters = _slots.Skip(_externalCount).Where(s => s.Kind == VarKind.Input && s.StructName is null && s != result).ToList();
        return new BoundFunction(_name, _origin, result.Type, _externalCount, _slots, result, parameters, statements);
    }

    /// <summary>
    /// Plan 77: works out one data type of a <c>TYPE</c> block: an alias of another type, an enumeration, or a structure. What is wrong is reported on the list of the
    /// block it stands in; the type is then unknown, or has unknown members.
    /// </summary>
    public TypeInfo BindTypeDeclaration(TypeDeclaration declaration)
    {
        switch (declaration.Spec)
        {
            case EnumType enumeration:
                return BindEnum(declaration, enumeration);
            case StructType structure:
                return BindStruct(declaration, structure);
            default:
                return BindAlias(declaration);
        }
    }

    private IReadOnlyList<BoundStatement> BindUnit(IReadOnlyList<VariableBlock> declarations, IReadOnlyList<Statement> body)
    {
        foreach (ExternalSymbol symbol in _externals)
        {
            RegisterExternal(symbol);
        }

        _externalCount = _slots.Count;
        if (_kind == PouKind.Function)
        {
            DeclareResult();
        }

        foreach (VariableBlock block in declarations)
        {
            DeclareBlock(block);
        }

        IReadOnlyList<BoundStatement> statements = BindStatements(body);

        // What a block takes in and gives out is its interface, not something that is left over; the variables an instance lays out are not declared here.
        foreach (VariableSlot slot in _slots.Skip(_externalCount).Where(s => s.Instance is null && s.StructName is null && !_used.Contains(s.Index) && !IsInterface(s)))
        {
            Report(IecCodes.UnusedVariable, slot.Origin ?? _origin, slot.Name);
        }

        return statements;
    }

    /// <summary>Gives an external symbol its slot and makes it known by its full name (<c>IO.iStart</c>) and by the name alone. A full name that is known already is left alone.</summary>
    private void RegisterExternal(ExternalSymbol symbol)
    {
        if (_externalsByFull.ContainsKey(symbol.FullName))
        {
            return;
        }

        var slot = new VariableSlot(
            _slots.Count, symbol.Name, symbol.Gvl, symbol.Type, true, symbol.IsConstant, symbol.Initial ?? DefaultValue(symbol.Type), null, symbol.IsInput, VarKind.Global, null, symbol.StructName, symbol.FromList);
        _slots.Add(slot);
        _externalsByFull[symbol.FullName] = slot;
        if (!_externalsByBare.TryGetValue(symbol.Name, out List<VariableSlot>? same))
        {
            _externalsByBare[symbol.Name] = same = new List<VariableSlot>();
        }

        same.Add(slot);
    }

    private bool IsInterface(VariableSlot slot) =>
        (_kind == PouKind.FunctionBlock && slot.Kind is VarKind.Input or VarKind.Output or VarKind.InOut) || (_kind == PouKind.Function && slot.Kind == VarKind.Input);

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
        IecTypeKind.Enum => type.Members.Count > 0 ? type.Members[0].Value : 0L,
        _ => null,
    };

    // ---------------------------------------------------------------- declarations

    private void DeclareBlock(VariableBlock block)
    {
        if (block.Kind == VarKind.External)
        {
            DeclareExternalBlock(block);
            return;
        }

        if (block.IsRetain || block.IsPersistent)
        {
            Report(
                IecCodes.RetainIgnored,
                block.Origin,
                block.IsPersistent ? "PERSISTENT" : "RETAIN",
                string.Join(", ", block.Variables.Select(v => v.Name)));
        }

        if (_kind == PouKind.Function && block.Kind is VarKind.Output or VarKind.InOut)
        {
            ReportConstruct(block.Kind == VarKind.Output ? "VAR_OUTPUT in a function" : "VAR_IN_OUT in a function", block.Origin);
        }

        foreach (VariableDeclaration variable in block.Variables)
        {
            if (_kind == PouKind.Program && block.Kind is VarKind.Input or VarKind.Output or VarKind.InOut)
            {
                string keyword = block.Kind switch { VarKind.Input => "VAR_INPUT", VarKind.Output => "VAR_OUTPUT", _ => "VAR_IN_OUT" };
                Report(IecCodes.InputOutputInProgram, variable.Origin, keyword, variable.Name);
            }

            DeclareVariable(block, variable);
        }
    }

    private void DeclareVariable(VariableBlock block, VariableDeclaration variable)
    {
        TypeInfo info = ResolveTypeInfo(variable.Type, variable.Name);
        IecType type = info.Type;
        if (type.IsBlock)
        {
            string? misplaced = _kind == PouKind.Function
                ? "function block in a function"
                : block.Kind switch
                {
                    VarKind.Input or VarKind.Output or VarKind.InOut => "function block as parameter",
                    VarKind.Temp => "function block in VAR_TEMP",
                    _ => null,
                };
            if (misplaced is not null)
            {
                ReportConstruct(misplaced, variable.Type.Origin);
                type = IecType.Unknown;
            }
        }
        else if (type.IsStruct && _kind == PouKind.Function && block.Kind == VarKind.Input)
        {
            ReportConstruct("structure as parameter of a function", variable.Type.Origin);
            type = IecType.Unknown;
        }
        else if (type.IsArray && _kind == PouKind.Function && block.Kind == VarKind.Input)
        {
            ReportConstruct("array as parameter of a function", variable.Type.Origin);
            type = IecType.Unknown;
        }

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

        if (type.IsBlock)
        {
            if (variable.Initial is not null)
            {
                ReportConstruct("function block start value", variable.Initial.Origin);
            }

            DeclareInstance(block, variable, type);
            return;
        }

        if (type.IsStruct)
        {
            DeclareStruct(block, variable, type);
            return;
        }

        if (type.IsArray)
        {
            DeclareArray(block, variable, type, info.Start);
            return;
        }

        object? initial = InitialValue(variable, type, block.IsConstant, info.Start);
        var slot = new VariableSlot(_slots.Count, variable.Name, string.Empty, type, false, block.IsConstant, initial, variable.Origin, false, block.Kind);
        _slots.Add(slot);
        _locals[variable.Name] = slot;
        if (block.Kind == VarKind.Temp)
        {
            _temps.Add(slot);
        }
    }

    /// <summary>
    /// Plan 76: an instance. It gets a place of its own in the slots, with the type of the block and no value, and behind it a copy of every
    /// variable of the block (also of the instances in the block, named <c>inst.inner.x</c>), with the start values of the block. That is the whole memory of the
    /// instance: it keeps its values between scans because they are slots of the program, and a second instance has its own copy. A call of the instance
    /// runs the body of the block on this copy (see <see cref="BoundBlockCall"/>).
    /// </summary>
    private void DeclareInstance(VariableBlock block, VariableDeclaration variable, IecType type)
    {
        BoundFunctionBlock layout = _blocks!.Find(type.Name)!.Bound!;
        var place = new VariableSlot(_slots.Count, variable.Name, string.Empty, type, false, false, null, variable.Origin, false, block.Kind);
        _slots.Add(place);
        _locals[variable.Name] = place;
        foreach (VariableSlot inner in layout.Slots.Skip(layout.ExternalCount))
        {
            string name = variable.Name + "." + inner.Name;
            string instance = inner.Instance is null ? variable.Name : variable.Name + "." + inner.Instance;
            string? structName = inner.StructName is null ? null : variable.Name + "." + inner.StructName;
            var member = new VariableSlot(_slots.Count, name, string.Empty, inner.Type, false, inner.IsConstant, inner.Initial, null, false, inner.Kind, instance, structName);
            _slots.Add(member);
            _locals[name] = member;
        }
    }

    /// <summary>
    /// Plan 77: a structure variable. Like an instance it gets a place of its own, with the type of the structure and no value, and behind it a slot for every
    /// field (<c>p.x</c>, and for a structure inside it <c>p.a</c> and <c>p.a.x</c>), with the start values of the type. The slots keep their values between
    /// scans, a second variable has its own, and the process image and the live values read them like any other variable.
    /// </summary>
    private void DeclareStruct(VariableBlock block, VariableDeclaration variable, IecType type)
    {
        if (variable.Initial is not null)
        {
            BindExpression(variable.Initial);
        }

        var place = new VariableSlot(_slots.Count, variable.Name, string.Empty, type, false, false, null, variable.Origin, false, block.Kind);
        _slots.Add(place);
        _locals[variable.Name] = place;
        foreach ((string suffix, IecType fieldType, object? initial) in Flatten(type))
        {
            string name = variable.Name + suffix;
            var field = new VariableSlot(_slots.Count, name, string.Empty, fieldType, false, block.IsConstant, initial, null, false, block.Kind, null, variable.Name);
            _slots.Add(field);
            _locals[name] = field;
            if (block.Kind == VarKind.Temp)
            {
                _temps.Add(field);
            }
        }
    }

    /// <summary>
    /// The slots a structure or an array lays out behind its place, in order, each with the text that goes after the name of the variable to make its name (<c>.x</c>,
    /// <c>[2]</c>, <c>[1,3].x</c>) and its start value: a structure gives every field (one that is a structure or an array itself with a place of its own, followed by
    /// its own slots), an array every element, row by row (the first dimension runs slowest; an element that is a structure has a place of its own, followed by its
    /// fields). <paramref name="start"/> is the row of start values of an array (plan 78), null for the start values of the type.
    /// </summary>
    internal static IEnumerable<(string Suffix, IecType Type, object? Initial)> Flatten(IecType type, string prefix = "", object? start = null)
    {
        if (type.IsStruct)
        {
            foreach (IecStructField field in type.Fields)
            {
                string name = prefix + "." + field.Name;
                yield return (name, field.Type, field.Type.IsPlaceholder ? null : field.Initial);
                if (field.Type.IsStruct || field.Type.IsArray)
                {
                    foreach ((string Suffix, IecType Type, object? Initial) inner in Flatten(field.Type, name, field.Initial))
                    {
                        yield return inner;
                    }
                }
            }
        }
        else if (type.IsArray)
        {
            IecType element = type.Element!;
            var values = start as object?[];
            long position = 0;
            foreach (string index in Indices(type.Dimensions))
            {
                string name = prefix + "[" + index + "]";
                object? initial = null;
                if (!element.IsPlaceholder)
                {
                    initial = values is not null && position < values.Length && values[position] is { } given ? given : type.ElementStart ?? DefaultValue(element);
                }

                yield return (name, element, initial);
                if (element.IsStruct)
                {
                    foreach ((string Suffix, IecType Type, object? Initial) inner in Flatten(element, name))
                    {
                        yield return inner;
                    }
                }

                position++;
            }
        }
    }

    /// <summary>The indices of all the elements of an array with these bounds as they are written in a name (<c>2,1</c>), row by row: the last dimension runs fastest.</summary>
    private static IEnumerable<string> Indices(IReadOnlyList<IecArrayDimension> dimensions)
    {
        var current = dimensions.Select(d => d.Low).ToArray();
        while (true)
        {
            yield return string.Join(',', current.Select(i => i.ToString(System.Globalization.CultureInfo.InvariantCulture)));
            int d = current.Length - 1;
            while (d >= 0)
            {
                if (current[d] < dimensions[d].High)
                {
                    current[d]++;
                    break;
                }

                current[d] = dimensions[d].Low;
                d--;
            }

            if (d < 0)
            {
                yield break;
            }
        }
    }

    /// <summary>The first slot behind a structure or an array that holds a value, written the way it is used (<c>p.a.x</c>, <c>a[1]</c>), for a message.</summary>
    private static string ExampleField(VariableSlot place)
    {
        foreach ((string suffix, IecType type, object? _) in Flatten(place.Type))
        {
            if (!type.IsPlaceholder)
            {
                return place.FullName + suffix;
            }
        }

        return place.FullName;
    }

    /// <summary>Plan 77: the variable a function gives its value in, with the name of the function and the type of the value.</summary>
    private void DeclareResult()
    {
        IecType type = IecType.Unknown;
        object? start = null;
        if (_returnTypeNode is not null)
        {
            TypeInfo info = ResolveTypeInfo(_returnTypeNode);
            type = info.Type;
            start = info.Start;
            if (type.IsStruct || type.IsBlock || type.IsArray)
            {
                ReportConstruct(type.IsStruct ? "structure as value of a function" : type.IsArray ? "array as value of a function" : "function block as value of a function", _returnTypeNode.Origin);
                type = IecType.Unknown;
                start = null;
            }
        }

        var result = new VariableSlot(_slots.Count, _name, string.Empty, type, false, false, start ?? DefaultValue(type), _origin, false, VarKind.Local);
        _slots.Add(result);
        _locals[_name] = result;
        _result = result;
        _used.Add(result.Index);
    }

    /// <summary>
    /// The type of a declaration, with the start value that the type or an alias of it gives. The name of a data type of the project is its type; the name of a
    /// function block of the project is the type of its instances (a block that has an error in its text, or that contains itself, gives an unknown type without a
    /// message of its own here); otherwise see the static <c>ResolveType</c>.
    /// </summary>
    private TypeInfo ResolveTypeInfo(TypeNode node, string? owner = null)
    {
        if (node is ArrayType array)
        {
            return ResolveArrayType(array, owner);
        }

        if (node is NamedType named && _blocks is not null && IecType.FromName(named.Name) is null)
        {
            if (_blocks.FindType(named.Name) is { } typeEntry)
            {
                return _blocks.Resolve(typeEntry, named.Origin, _diagnostics) ?? new TypeInfo(IecType.Unknown, null);
            }

            if (_blocks.Find(named.Name) is { } entry)
            {
                if (entry.Broken)
                {
                    return new TypeInfo(IecType.Unknown, null);
                }

                return new TypeInfo(_blocks.Resolve(entry, named.Origin, _diagnostics) is null ? IecType.Unknown : IecType.Block(entry.Name), null);
            }
        }

        return new TypeInfo(ResolveType(node, _diagnostics), null);
    }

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

                if (StandardBlocks.NotAvailable.Contains(named.Name))
                {
                    Add(IecCodes.StandardBlockLater, named.Origin, named.Name.ToUpperInvariant());
                }
                else if (StandardBlocks.Contains(named.Name))
                {
                    // Only a binder without a registry gets here (the variables of a global list in a text file): the blocks are known to a registry, and an instance in a global list is not supported.
                    ReportConstruct(diagnostics, "function block in a global list", named.Origin);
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
            case UnsupportedType { Construct: "STRUCT" or "enumeration" } inline:
                // Plan 77: a structure or an enumeration is a data type of its own (TYPE … END_TYPE), not something that is written inside a VAR block.
                Add(IecCodes.InlineTypeDeclaration, inline.Origin, inline.Construct);
                return IecType.Unknown;
            case UnsupportedType unsupported:
                ReportConstruct(diagnostics, unsupported.Construct, unsupported.Origin);
                return IecType.Unknown;
            default:
                return IecType.Unknown;
        }
    }

    /// <summary>The value a variable has at a cold start: its checked start value, or the default of its type.</summary>
    internal object? InitialValue(VariableDeclaration variable, IecType type, bool isConstant, object? typeStart = null)
    {
        object? initial = typeStart ?? DefaultValue(type);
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

    // ---------------------------------------------------------------- data types (plan 77)

    /// <summary>
    /// An enumeration. A member without a value is one more than the member before it, the first is 0; the values are those of an <c>INT</c>. The start value of the type
    /// is the member it is given, and without one the first member (see <see cref="DefaultValue"/>).
    /// </summary>
    private TypeInfo BindEnum(TypeDeclaration declaration, EnumType enumeration)
    {
        var members = new List<IecEnumMember>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        long next = 0;
        foreach (EnumMemberDeclaration member in enumeration.Members)
        {
            long value = next;
            if (member.Value is not null)
            {
                BoundExpression bound = ConvertForAssignment(BindExpression(member.Value), IecType.Int);
                if (bound is BoundConstant { Value: long number })
                {
                    value = number;
                }
                else if (bound is not BoundInvalid)
                {
                    Report(IecCodes.NotConstant, member.Value.Origin, member.Name);
                }
            }

            next = value + 1;
            if (!IecType.Int.Fits(value))
            {
                Report(IecCodes.LiteralOutOfRange, member.Origin, value.ToString(System.Globalization.CultureInfo.InvariantCulture), IecType.Int.Name);
                continue;
            }

            if (!seen.Add(member.Name))
            {
                Report(IecCodes.DuplicateName, member.Origin, member.Name);
                continue;
            }

            members.Add(new IecEnumMember(member.Name, value));
        }

        IecType type = IecType.Enum(declaration.Name, members);
        object? start = null;
        if (declaration.Initial is not null)
        {
            _ownEnum = type;
            BoundExpression bound = ConvertForAssignment(BindExpression(declaration.Initial), type);
            _ownEnum = null;
            if (bound is BoundConstant constant)
            {
                start = constant.Value;
            }
            else if (bound is not BoundInvalid)
            {
                Report(IecCodes.NotConstant, declaration.Initial.Origin, declaration.Name);
            }
        }

        return new TypeInfo(type, start);
    }

    /// <summary>A structure: its fields with their types and start values. A function block and a string are no field; a structure and an array are (they are laid out inside).</summary>
    private TypeInfo BindStruct(TypeDeclaration declaration, StructType structure)
    {
        var fields = new List<IecStructField>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (VariableDeclaration field in structure.Fields)
        {
            if (!seen.Add(field.Name))
            {
                Report(IecCodes.DuplicateName, field.Origin, field.Name);
                continue;
            }

            if (field.Address is not null)
            {
                Report(IecCodes.AddressNotUsed, field.Origin, field.Address);
            }

            TypeInfo info;
            if (field.Type is NamedType named && IecType.FromName(named.Name) is null && _blocks?.FindType(named.Name) is null && _blocks?.Find(named.Name) is not null)
            {
                ReportConstruct("function block in a structure", field.Type.Origin);
                info = new TypeInfo(IecType.Unknown, null);
            }
            else
            {
                info = ResolveTypeInfo(field.Type, field.Name);
            }

            IecType type = info.Type;
            object? initial = null;
            if (type.IsStruct)
            {
                if (field.Initial is not null)
                {
                    BindExpression(field.Initial);
                }
            }
            else if (type.IsArray)
            {
                initial = field.Initial is not null ? BindArrayStart(field.Initial, type, field.Name) : info.Start;
            }
            else
            {
                initial = InitialValue(field, type, false, info.Start);
            }

            fields.Add(new IecStructField(field.Name, type, initial));
        }

        return new TypeInfo(IecType.Struct(declaration.Name, fields), null);
    }

    /// <summary>An alias: the type it stands for, with its own start value or the one of the type behind it.</summary>
    private TypeInfo BindAlias(TypeDeclaration declaration)
    {
        TypeInfo target = ResolveTypeInfo(declaration.Spec, declaration.Name);
        IecType type = target.Type;
        if (type.IsBlock)
        {
            ReportConstruct("function block as data type", declaration.Spec.Origin);
            type = IecType.Unknown;
        }

        object? start = target.Start;
        if (type.IsArray && declaration.Initial is not null)
        {
            return new TypeInfo(type, BindArrayStart(declaration.Initial, type, declaration.Name) ?? start);
        }

        if (declaration.Initial is not null)
        {
            BoundExpression value = BindExpression(declaration.Initial);
            if (!type.IsStruct)
            {
                value = ConvertForAssignment(value, type);
                if (value is BoundConstant constant && !type.IsUnknown)
                {
                    start = constant.Value;
                }
                else if (value is not BoundInvalid && !type.IsUnknown)
                {
                    Report(IecCodes.NotConstant, declaration.Initial.Origin, declaration.Name);
                }
            }
        }

        return new TypeInfo(type, start);
    }

    /// <summary>Marks a variable as used; a field of a structure also marks the structure (that is what is reported when none of it is used).</summary>
    private void Use(VariableSlot slot)
    {
        _used.Add(slot.Index);
        if (slot.StructName is not null && _locals.TryGetValue(slot.StructName, out VariableSlot? root))
        {
            _used.Add(root.Index);
        }
    }

    // ---------------------------------------------------------------- names

    /// <summary>The variable behind a name, without a message when there is none.</summary>
    private VariableSlot? FindSlot(NameExpression name) => FindSlotText(name.FullName);

    /// <summary>The variable with this name as it is written (<c>a[2]</c>, <c>IO.iStart</c>, <c>inst.x</c>), without a message when there is none.</summary>
    private VariableSlot? FindSlotText(string full)
    {
        if (_locals.TryGetValue(full, out VariableSlot? local))
        {
            return local;
        }

        if (_externalsByBare.TryGetValue(full, out List<VariableSlot>? same) && same.Count == 1)
        {
            return same[0];
        }

        return _externalsByFull.GetValueOrDefault(full);
    }

    /// <summary>True for a variable that an instance of a function block lays out and that cannot be used from outside the block: everything but its inputs and outputs.</summary>
    private static bool IsPrivateMember(VariableSlot slot) => slot.Instance is not null && !slot.IsPublicMember;

    /// <summary>A message for the use of <see cref="IsPrivateMember"/> variable <paramref name="slot"/>, written <paramref name="written"/> in the code.</summary>
    private void ReportPrivate(VariableSlot slot, string written, IecOrigin origin)
    {
        int dot = slot.Instance!.IndexOf('.', StringComparison.Ordinal);
        string instance = dot >= 0 ? slot.Instance[..dot] : slot.Instance;
        string block = _locals.TryGetValue(instance, out VariableSlot? owner) ? owner.Type.Name : instance;
        Report(IecCodes.BlockMemberPrivate, origin, written, block);
    }

    /// <summary>
    /// The variable that a statement writes to by its name (an assignment, a <c>FOR</c> counter aside, or the target of <c>=&gt;</c>), or null after a message:
    /// the name does not exist, is private to a block, is an instance, a constant, an input of the scene, or an output of an instance.
    /// </summary>
    private VariableSlot? ResolveTarget(NameExpression name)
    {
        if (FindSlot(name) is null && EnumConstant(name) is not null)
        {
            Report(IecCodes.ConstantWritten, name.Origin, name.FullName);
            return null;
        }

        VariableSlot? target = ResolveSlot(name);
        if (target is null)
        {
            return null;
        }

        Use(target);
        return CheckWritable(target, name.Origin) ? target : null;
    }

    /// <summary>True when a statement may write to this variable; otherwise a message at <paramref name="origin"/>: an instance, a constant, an input of the scene, or an output of an instance.</summary>
    private bool CheckWritable(VariableSlot target, IecOrigin origin)
    {
        if (target.Type.IsBlock)
        {
            Report(IecCodes.BlockIsNoValue, origin, target.FullName);
            return false;
        }

        if (target.IsConstant)
        {
            Report(IecCodes.ConstantWritten, origin, target.FullName);
            return false;
        }

        if (target.IsInput)
        {
            Report(IecCodes.InputWritten, origin, target.FullName);
            return false;
        }

        if (target.Instance is not null && target.Kind == VarKind.Output)
        {
            Report(IecCodes.BlockOutputWritten, origin, target.FullName);
            return false;
        }

        return true;
    }

    /// <summary>The variable behind a name; when there is none, a message and null (nothing more for a member of a variable of an unknown type).</summary>
    private VariableSlot? ResolveSlot(NameExpression name)
    {
        VariableSlot? slot = FindSlot(name);
        if (slot is not null)
        {
            if (IsPrivateMember(slot))
            {
                Use(slot);
                ReportPrivate(slot, name.FullName, name.Origin);
                return null;
            }

            return slot;
        }

        if (name.Parts.Count > 1 && _locals.TryGetValue(name.Parts[0], out VariableSlot? owner) && owner.Type.IsUnknown)
        {
            _used.Add(owner.Index);
            return null;
        }

        string full = name.FullName;
        if (_externalsByBare.TryGetValue(full, out List<VariableSlot>? several) && several.Count > 1)
        {
            // Plan 78: the same name in more than one list; the name of the list in front says which one is meant.
            Report(IecCodes.GlobalAmbiguous, name.Origin, full, string.Join(", ", several.Select(s => s.Gvl)), several[0].FullName);
            return null;
        }

        IEnumerable<string> known = _locals.Where(pair => !IsPrivateMember(pair.Value)).Select(pair => pair.Key)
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

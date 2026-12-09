namespace FactorySim.Core.Iec;

/// <summary>A function block of the project while it is bound (plan 76).</summary>
internal sealed class BlockEntry
{
    public BlockEntry(PouSource source, List<IecDiagnostic> diagnostics)
    {
        Source = source;
        Diagnostics = diagnostics;
    }

    public PouSource Source { get; }

    public string Name => Source.Name;

    /// <summary>The messages of this block, one list for the whole project run: the block is bound once, however many instances use it.</summary>
    public List<IecDiagnostic> Diagnostics { get; }

    /// <summary>The block has an error in its text and is not bound. A program that uses it says nothing more about it.</summary>
    public bool Broken { get; init; }

    public bool Resolving { get; set; }

    public BoundFunctionBlock? Bound { get; set; }
}

/// <summary>A function of the project while it is bound (plan 77).</summary>
internal sealed class FunctionEntry
{
    public FunctionEntry(PouSource source, List<IecDiagnostic> diagnostics)
    {
        Source = source;
        Diagnostics = diagnostics;
    }

    public PouSource Source { get; }

    public string Name => Source.Name;

    /// <summary>The messages of this function: it is bound once, however often it is called.</summary>
    public List<IecDiagnostic> Diagnostics { get; }

    /// <summary>The function has an error in its text and is not bound. A call of it gets no messages that only follow from the broken one.</summary>
    public bool Broken { get; init; }

    public bool Resolving { get; set; }

    public BoundFunction? Bound { get; set; }
}

/// <summary>What a data type is once it is worked out (plan 77): the type, and the value a variable of it starts with when the type or an alias of it gives one (null: the default of the type).</summary>
internal sealed record TypeInfo(IecType Type, object? Start);

/// <summary>A data type of the project while it is worked out (plan 77): one declaration of a <c>TYPE</c> block.</summary>
internal sealed class TypeEntry
{
    public TypeEntry(PouSource source, TypeDeclaration declaration, List<IecDiagnostic> diagnostics)
    {
        Source = source;
        Declaration = declaration;
        Diagnostics = diagnostics;
    }

    public PouSource Source { get; }

    public TypeDeclaration Declaration { get; }

    public string Name => Declaration.Name;

    /// <summary>The messages of the unit this type is declared in. The type is worked out once, however often it is used.</summary>
    public List<IecDiagnostic> Diagnostics { get; }

    /// <summary>The unit has an error in its text: the type is known by its name but is no type. A user of it gets no messages that only follow from the broken one.</summary>
    public bool Broken { get; init; }

    public bool Resolving { get; set; }

    public TypeInfo? Resolved { get; set; }
}

/// <summary>
/// The function blocks, functions and data types of one project run, by name (not case-sensitive); the three share one set of names. A block is bound the
/// first time something needs it, because the instance of a block lays out the variables of that block; the next time it is the same result. The same goes for a
/// function and a data type. A unit that is needed while it is being bound contains itself (directly or through others), and the chain is the recursion that is reported.
/// </summary>
internal sealed class BlockRegistry
{
    private readonly Dictionary<string, BlockEntry> _entries = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, FunctionEntry> _functions = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, TypeEntry> _types = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, List<TypeEntry>> _enumMembers = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<BlockEntry> _stack = new();
    private readonly List<FunctionEntry> _functionStack = new();
    private readonly List<TypeEntry> _typeStack = new();
    private IReadOnlyList<ExternalSymbol> _externals;

    public BlockRegistry(IReadOnlyList<ExternalSymbol> externals)
    {
        _externals = externals;

        // Plan 79: the standard blocks are known before any unit of the project is, each as a block that is bound already (its layout is fixed, it has no
        // external variables, and its behaviour is C#). An instance of one is laid out and called like an instance of an own block.
        foreach (StandardBlock standard in StandardBlocks.All)
        {
            var source = new PouSource(standard.Name, PouKind.FunctionBlock, standard.Layout.Origin, Array.Empty<VariableBlock>(), Array.Empty<Statement>());
            _entries[standard.Name] = new BlockEntry(source, new List<IecDiagnostic>()) { Bound = standard.Layout };
        }
    }

    /// <summary>The external symbols every unit of the run is bound with: those of the scene, then those of the lists of global variables (plan 78).</summary>
    public IReadOnlyList<ExternalSymbol> Externals => _externals;

    /// <summary>
    /// Plan 78: true while the lists of global variables are made. The external symbols are not complete then, and a block or a function that is bound now would count too
    /// few slots, so none is bound: a list cannot use one (it is reported where that is tried).
    /// </summary>
    public bool BuildingGlobals { get; set; }

    /// <summary>Plan 78: the complete set of external symbols, once the lists of global variables are made.</summary>
    public void SetExternals(IReadOnlyList<ExternalSymbol> externals) => _externals = externals;

    public BlockEntry? Find(string name) => _entries.GetValueOrDefault(name);

    public FunctionEntry? FindFunction(string name) => _functions.GetValueOrDefault(name);

    public TypeEntry? FindType(string name) => _types.GetValueOrDefault(name);

    /// <summary>True when a block, a function or a data type has this name.</summary>
    public bool IsTaken(string name) => _entries.ContainsKey(name) || _functions.ContainsKey(name) || _types.ContainsKey(name);

    /// <summary>
    /// True for a name a unit of the project may not have: the name of a built-in type (it could never be used), and for a function also the name of a standard
    /// function (a call of that name goes to the standard one). The name of a standard block is not here but <see cref="StandardBlocks.Contains"/>: it has a message of its own.
    /// </summary>
    public static bool IsReserved(string name, bool isFunction) =>
        IecType.FromName(name) is not null
        || (isFunction
            && (StandardFunctions.Lookup(name) is not null
                || name.Equals("ADR", StringComparison.OrdinalIgnoreCase)
                || name.Equals("SIZEOF", StringComparison.OrdinalIgnoreCase)));

    /// <summary>Adds a block; false when something has that name already.</summary>
    public bool Add(BlockEntry entry) => !IsTaken(entry.Name) && _entries.TryAdd(entry.Name, entry);

    /// <summary>Adds a function; false when something has that name already.</summary>
    public bool Add(FunctionEntry entry) => !IsTaken(entry.Name) && _functions.TryAdd(entry.Name, entry);

    /// <summary>Adds a data type; false when something has that name already. The names of its members (an enumeration) are known from now on.</summary>
    public bool Add(TypeEntry entry)
    {
        if (IsTaken(entry.Name) || !_types.TryAdd(entry.Name, entry))
        {
            return false;
        }

        if (entry.Declaration.Spec is EnumType enumeration && !entry.Broken)
        {
            foreach (EnumMemberDeclaration member in enumeration.Members)
            {
                if (!_enumMembers.TryGetValue(member.Name, out List<TypeEntry>? same))
                {
                    _enumMembers[member.Name] = same = new List<TypeEntry>();
                }

                if (!same.Contains(entry))
                {
                    same.Add(entry);
                }
            }
        }

        return true;
    }

    /// <summary>The enumerations that have a member of this name, in the order of the declaration; empty when there is none.</summary>
    public IReadOnlyList<TypeEntry> EnumsWithMember(string member) =>
        _enumMembers.TryGetValue(member, out List<TypeEntry>? same) ? same : Array.Empty<TypeEntry>();

    /// <summary>
    /// The bound block, binding it first when that has not been done. Null for a block that contains itself: the chain goes into
    /// <paramref name="userDiagnostics"/> at <paramref name="useOrigin"/>, where the block is used.
    /// </summary>
    public BoundFunctionBlock? Resolve(BlockEntry entry, IecOrigin useOrigin, List<IecDiagnostic> userDiagnostics)
    {
        if (entry.Bound is not null)
        {
            return entry.Bound;
        }

        if (BuildingGlobals)
        {
            PouBinder.ReportConstruct(userDiagnostics, "function block in a global list", useOrigin);
            return null;
        }

        if (entry.Resolving)
        {
            int start = _stack.IndexOf(entry);
            string chain = string.Join(" → ", _stack.Skip(start).Select(e => e.Name).Append(entry.Name));
            userDiagnostics.Add(new IecDiagnostic(IecCodes.Recursion, IecSeverity.Error, useOrigin, new object?[] { chain }));
            return null;
        }

        entry.Resolving = true;
        _stack.Add(entry);
        try
        {
            var binder = new PouBinder(entry.Name, entry.Source.Origin, _externals, entry.Diagnostics, this, PouKind.FunctionBlock);
            entry.Bound = binder.BindBlock(entry.Source.Declarations, entry.Source.Body);
        }
        finally
        {
            _stack.RemoveAt(_stack.Count - 1);
            entry.Resolving = false;
        }

        return entry.Bound;
    }

    /// <summary>
    /// The bound function, binding it first when that has not been done. Null for a function that calls itself (directly or through other functions): the chain
    /// goes into <paramref name="userDiagnostics"/> at <paramref name="useOrigin"/>. Also null, without a message, for a function with an error in its text.
    /// </summary>
    public BoundFunction? Resolve(FunctionEntry entry, IecOrigin useOrigin, List<IecDiagnostic> userDiagnostics)
    {
        if (entry.Bound is not null)
        {
            return entry.Bound;
        }

        if (entry.Broken)
        {
            return null;
        }

        if (BuildingGlobals)
        {
            PouBinder.ReportConstruct(userDiagnostics, "function in a global list", useOrigin);
            return null;
        }

        if (entry.Resolving)
        {
            int start = _functionStack.IndexOf(entry);
            string chain = string.Join(" → ", _functionStack.Skip(start).Select(e => e.Name).Append(entry.Name));
            userDiagnostics.Add(new IecDiagnostic(IecCodes.Recursion, IecSeverity.Error, useOrigin, new object?[] { chain }));
            return null;
        }

        entry.Resolving = true;
        _functionStack.Add(entry);
        try
        {
            var binder = new PouBinder(entry.Name, entry.Source.Origin, _externals, entry.Diagnostics, this, PouKind.Function);
            entry.Bound = binder.BindFunction(entry.Source.ReturnType, entry.Source.Declarations, entry.Source.Body);
        }
        finally
        {
            _functionStack.RemoveAt(_functionStack.Count - 1);
            entry.Resolving = false;
        }

        return entry.Bound;
    }

    /// <summary>
    /// The type a data type declares, worked out first when that has not been done. Null for a type that contains itself (directly or through other types): the chain
    /// goes into <paramref name="userDiagnostics"/> at <paramref name="useOrigin"/>. A type with an error in its text is <see cref="IecType.Unknown"/> without a message.
    /// </summary>
    public TypeInfo? Resolve(TypeEntry entry, IecOrigin useOrigin, List<IecDiagnostic> userDiagnostics)
    {
        if (entry.Resolved is not null)
        {
            return entry.Resolved;
        }

        if (entry.Broken)
        {
            return entry.Resolved = new TypeInfo(IecType.Unknown, null);
        }

        if (entry.Resolving)
        {
            int start = _typeStack.IndexOf(entry);
            string chain = string.Join(" → ", _typeStack.Skip(start).Select(e => e.Name).Append(entry.Name));
            userDiagnostics.Add(new IecDiagnostic(IecCodes.Recursion, IecSeverity.Error, useOrigin, new object?[] { chain }));
            return null;
        }

        entry.Resolving = true;
        _typeStack.Add(entry);
        try
        {
            var binder = new PouBinder(entry.Name, entry.Declaration.Origin, _externals, entry.Diagnostics, this, PouKind.DataType);
            entry.Resolved = binder.BindTypeDeclaration(entry.Declaration);
        }
        finally
        {
            _typeStack.RemoveAt(_typeStack.Count - 1);
            entry.Resolving = false;
        }

        return entry.Resolved;
    }
}

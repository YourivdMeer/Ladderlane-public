namespace FactorySim.Core.Iec;

/// <summary>
/// The binder: it turns the syntax tree of a program into a checked program. Every name is resolved (not case-sensitive),
/// every node gets a type, constants are worked out, and every variable gets a fixed slot. What is wrong or not supported
/// becomes a message with a place; the binder never throws on source it does not understand.
/// </summary>
public static class IecBinder
{
    /// <summary>
    /// Binds every program and function block in a text. The <c>VAR_GLOBAL</c> blocks of the text join <paramref name="externals"/>.
    /// A program can use the function blocks of the same text, wherever they stand in it.
    /// </summary>
    public static BindResult Bind(StUnit unit, IReadOnlyList<ExternalSymbol>? externals = null)
    {
        var head = new List<IecDiagnostic>();
        var symbols = new List<ExternalSymbol>(externals ?? Array.Empty<ExternalSymbol>());
        symbols.AddRange(ExternalSymbol.FromBlocks(string.Empty, unit.GlobalBlocks, head));
        var sources = new List<PouSource>();
        foreach (PouNode node in unit.Pous)
        {
            switch (node)
            {
                case Pou pou:
                    sources.Add(new PouSource(pou.Name, PouKind.Program, pou.Origin, pou.Blocks, pou.Body));
                    break;
                case FunctionBlockPou block:
                    sources.Add(new PouSource(block.Name, PouKind.FunctionBlock, block.Origin, block.Blocks, block.Body));
                    break;
                case FunctionPou function:
                    sources.Add(new PouSource(function.Name, PouKind.Function, function.Origin, function.Blocks, function.Body) { ReturnType = function.ReturnType });
                    break;
                case TypePou types:
                    sources.Add(new PouSource(types.Name, PouKind.DataType, types.Origin, Array.Empty<VariableBlock>(), Array.Empty<Statement>()) { Types = types.Declarations });
                    break;
                case UnsupportedPou unsupported:
                    // A unit that is skipped: its message stands in the place of the unit, and the source is not bound because of it.
                    var message = new List<IecDiagnostic>();
                    PouBinder.ReportConstruct(message, unsupported.Construct, unsupported.Origin);
                    sources.Add(new PouSource(unsupported.Name, PouKind.Program, unsupported.Origin, Array.Empty<VariableBlock>(), Array.Empty<Statement>(), message));
                    break;
            }
        }

        return BindSources(sources, symbols, head);
    }

    /// <summary>
    /// Plan 76: binds all the units of a project together, the way the programming window keeps them (declaration and statements apart).
    /// The programs can use the function blocks, and the blocks each other. The messages are in the order of the sources: those of the
    /// parser first (<see cref="PouSource.Earlier"/>), then those of the binder. A source with an error from the parser is not bound.
    /// </summary>
    public static BindResult BindProject(IReadOnlyList<PouSource> pous, IReadOnlyList<ExternalSymbol>? externals = null) =>
        BindSources(pous, externals ?? Array.Empty<ExternalSymbol>(), new List<IecDiagnostic>());

    /// <summary>
    /// Binds one program from its declaration and its body, the way a <c>.exp</c> file keeps them apart. Pass the messages of the
    /// parser in <paramref name="earlier"/> to have them in the result too. There are no function blocks here: for those, see <see cref="BindProject"/>.
    /// </summary>
    public static BindResult BindPou(
        string name,
        IReadOnlyList<VariableBlock> declarations,
        IReadOnlyList<Statement> body,
        IReadOnlyList<ExternalSymbol>? externals = null,
        IEnumerable<IecDiagnostic>? earlier = null)
    {
        var diagnostics = new List<IecDiagnostic>(earlier ?? Array.Empty<IecDiagnostic>());
        var origin = IecOrigin.At(1, 1, 1) with { Pou = name };
        // Plan 79: a registry, so that the standard blocks (TON, CTU, …) are known to a program that comes from a .exp file too.
        IReadOnlyList<ExternalSymbol> symbols = externals ?? Array.Empty<ExternalSymbol>();
        BoundProgram program = new PouBinder(name, origin, symbols, diagnostics, new BlockRegistry(symbols)).Bind(declarations, body);
        return new BindResult(new[] { program }, diagnostics);
    }

    private static BindResult BindSources(IReadOnlyList<PouSource> sources, IReadOnlyList<ExternalSymbol> symbols, List<IecDiagnostic> head)
    {
        var registry = new BlockRegistry(symbols);
        var lists = new List<List<IecDiagnostic>>();
        var entries = new List<object?>();
        foreach (PouSource source in sources)
        {
            var list = new List<IecDiagnostic>(source.Earlier ?? Array.Empty<IecDiagnostic>());
            lists.Add(list);
            entries.Add(Register(registry, source, list));
        }

        BindGlobalLists(registry, sources, lists);
        var programs = new List<BoundProgram>();
        var blocks = new List<BoundFunctionBlock>();
        var functions = new List<BoundFunction>();
        for (int i = 0; i < sources.Count; i++)
        {
            PouSource source = sources[i];
            if (source.HasErrors && source.Kind != PouKind.DataType)
            {
                continue;
            }

            switch (source.Kind)
            {
                case PouKind.FunctionBlock:
                    if (entries[i] is BlockEntry entry && registry.Resolve(entry, source.Origin, lists[i]) is { } bound)
                    {
                        blocks.Add(bound);
                    }

                    break;
                case PouKind.Function:
                    if (entries[i] is FunctionEntry function && registry.Resolve(function, source.Origin, lists[i]) is { } boundFunction)
                    {
                        functions.Add(boundFunction);
                    }

                    break;
                case PouKind.DataType:
                    // Every type is worked out, also one that nothing uses, so that what is wrong in it is reported.
                    if (entries[i] is List<TypeEntry> declared)
                    {
                        foreach (TypeEntry type in declared)
                        {
                            registry.Resolve(type, type.Declaration.Origin, lists[i]);
                        }
                    }

                    break;
                case PouKind.GlobalList:
                    // Made before the rest: its variables are external symbols of every other unit.
                    break;
                default:
                    programs.Add(new PouBinder(source.Name, source.Origin, registry.Externals, lists[i], registry, PouKind.Program).Bind(source.Declarations, source.Body));
                    break;
            }
        }

        var diagnostics = new List<IecDiagnostic>(head);
        foreach (List<IecDiagnostic> list in lists)
        {
            diagnostics.AddRange(list);
        }

        return new BindResult(programs, diagnostics, blocks, functions);
    }

    /// <summary>
    /// Plan 78: makes the lists of global variables of a project, one after the other in the order of the sources, and adds their variables to the external symbols
    /// every other unit is bound with (<see cref="BlockRegistry.Externals"/>): the variables of the scene first, then those of each list. A list can use a constant of
    /// an earlier list. A list that is called <c>IO</c>, that has the name of a unit, a data type, a built-in type, another list, or a variable (of the scene or of a
    /// list), is reported and left out. A list whose text has an error is still made from what the parser understood, so that its variables do not give messages of their own
    /// in every unit that uses them. Nothing happens when the project has no list.
    /// </summary>
    private static void BindGlobalLists(BlockRegistry registry, IReadOnlyList<PouSource> sources, List<List<IecDiagnostic>> lists)
    {
        if (!sources.Any(source => source.Kind == PouKind.GlobalList))
        {
            return;
        }

        var combined = new List<ExternalSymbol>(registry.Externals);
        var made = new List<(string Name, IecOrigin Origin, List<IecDiagnostic> Diagnostics)>();
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var programs = new HashSet<string>(sources.Where(source => source.Kind == PouKind.Program).Select(source => source.Name), StringComparer.OrdinalIgnoreCase);
        registry.BuildingGlobals = true;
        try
        {
            for (int i = 0; i < sources.Count; i++)
            {
                PouSource source = sources[i];
                if (source.Kind != PouKind.GlobalList)
                {
                    continue;
                }

                void Report(string code) => lists[i].Add(new IecDiagnostic(code, IecSeverity.Error, source.Origin, new object?[] { source.Name }));
                if (source.Name.Equals(IoList, StringComparison.OrdinalIgnoreCase))
                {
                    Report(IecCodes.GlobalListReserved);
                    continue;
                }

                if (StandardBlocks.Contains(source.Name))
                {
                    continue;       // reported where the units are registered (T059)
                }

                if (BlockRegistry.IsReserved(source.Name, false))
                {
                    Report(IecCodes.TypeNameReserved);
                    continue;
                }

                if (registry.IsTaken(source.Name) || programs.Contains(source.Name) || !names.Add(source.Name))
                {
                    Report(IecCodes.GlobalListNameTaken);
                    continue;
                }

                var binder = new PouBinder(source.Name, source.Origin, combined.ToArray(), lists[i], registry, PouKind.GlobalList);
                combined.AddRange(binder.BindGlobalList(source.Name, source.Declarations));
                made.Add((source.Name, source.Origin, lists[i]));
            }
        }
        finally
        {
            registry.BuildingGlobals = false;
        }

        registry.SetExternals(combined);

        // The name of a list starts every name of a variable in it (Globaal.nCount), so a variable with that name would make such a name mean two things.
        foreach ((string name, IecOrigin origin, List<IecDiagnostic> diagnostics) in made)
        {
            if (combined.Any(symbol => symbol.Name.Split('.', '[')[0].Equals(name, StringComparison.OrdinalIgnoreCase)))
            {
                diagnostics.Add(new IecDiagnostic(IecCodes.GlobalListNameTaken, IecSeverity.Error, origin, new object?[] { name }));
            }
        }
    }

    /// <summary>The name of the list of variables of the scene; a list of the project cannot have it.</summary>
    private const string IoList = "IO";

    /// <summary>
    /// Makes the units of a source known by their name (not yet bound): a block, a function, or the types of a <c>TYPE</c> block. A name that something else has
    /// already, or that is the name of a built-in type, is reported and not registered. Returns what was registered (null for a program).
    /// </summary>
    private static object? Register(BlockRegistry registry, PouSource source, List<IecDiagnostic> list)
    {
        void Report(string code, IecOrigin origin, string name) => list.Add(new IecDiagnostic(code, IecSeverity.Error, origin, new object?[] { name }));

        // Plan 79: no unit of the project is named like a standard block (TON, CTU, …), whatever it is: a block, a function, a program or a list. A data type is checked per type, below.
        if (source.Kind != PouKind.DataType && StandardBlocks.Contains(source.Name))
        {
            Report(IecCodes.StandardBlockName, source.Origin, source.Name);
            return null;
        }

        switch (source.Kind)
        {
            case PouKind.FunctionBlock:
            case PouKind.Function:
            {
                // A unit with an error in its text is known by its name but not bound.
                bool isFunction = source.Kind == PouKind.Function;
                if (BlockRegistry.IsReserved(source.Name, isFunction))
                {
                    Report(IecCodes.TypeNameReserved, source.Origin, source.Name);
                    return null;
                }

                bool added;
                object entry;
                if (isFunction)
                {
                    var function = new FunctionEntry(source, list) { Broken = source.HasErrors };
                    entry = function;
                    added = registry.Add(function);
                }
                else
                {
                    var block = new BlockEntry(source, list) { Broken = source.HasErrors };
                    entry = block;
                    added = registry.Add(block);
                }

                if (!added)
                {
                    Report(IecCodes.DuplicateName, source.Origin, source.Name);
                    return null;
                }

                return entry;
            }

            case PouKind.DataType:
            {
                var declared = new List<TypeEntry>();
                foreach (TypeDeclaration declaration in source.Types ?? Array.Empty<TypeDeclaration>())
                {
                    if (declaration.Name.Length == 0)
                    {
                        continue;
                    }

                    if (StandardBlocks.Contains(declaration.Name))
                    {
                        Report(IecCodes.StandardBlockName, declaration.Origin, declaration.Name);
                        continue;
                    }

                    if (BlockRegistry.IsReserved(declaration.Name, false))
                    {
                        Report(IecCodes.TypeNameReserved, declaration.Origin, declaration.Name);
                        continue;
                    }

                    var type = new TypeEntry(source, declaration, list) { Broken = source.HasErrors };
                    if (!registry.Add(type))
                    {
                        Report(IecCodes.DuplicateName, declaration.Origin, declaration.Name);
                        continue;
                    }

                    declared.Add(type);
                }

                return declared;
            }

            default:
                return null;
        }
    }
}

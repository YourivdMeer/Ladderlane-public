using System.Globalization;
using System.Numerics;

namespace FactorySim.Core.Iec;

/// <summary>
/// Plan 78: arrays and bit access. An array is a place without a value of its own with a slot for every element behind it, row by row (like a structure); an element
/// with a fixed index is simply the slot with that name (<c>a[2]</c>, <c>m[1,3]</c>, <c>p[2].x</c>), and one with an index that is worked out while the program runs is a
/// <see cref="BoundAccess"/> that starts from the slot of the first element and steps over the elements in front of it. A bit (<c>w.3</c>) is part of such an access.
/// </summary>
internal sealed partial class PouBinder
{
    /// <summary>The most slots one array declaration may lay out: the places of its elements, and for an element that is a structure also the places of its fields.</summary>
    internal const int MaxArraySlots = 4096;

    /// <summary>
    /// Where a name with an index or a bit points: <see cref="Slot"/> is the slot the access starts from (the element that has every index at its lowest value), then the
    /// <see cref="Indices"/> that are worked out while the program runs, and the number of a <see cref="Bit"/>. <see cref="Type"/> is the type of the value (BOOL for a bit).
    /// </summary>
    private sealed record AccessPath(VariableSlot Slot, IReadOnlyList<BoundIndex> Indices, int? Bit, IecType Type)
    {
        /// <summary>True for a place that is just one slot: no index to work out, no bit.</summary>
        public bool IsPlain => Indices.Count == 0 && Bit is null;

        public static AccessPath Of(VariableSlot slot) => new(slot, Array.Empty<BoundIndex>(), null, slot.Type);
    }

    // ---------------------------------------------------------------- the type

    /// <summary><c>ARRAY [1..5, 0..2] OF INT</c>: the bounds must be fixed whole numbers with the first not above the last, the elements a type of the built-in PLC (not an array or a function block), and the whole array not too large.</summary>
    private TypeInfo ResolveArrayType(ArrayType node, string? owner)
    {
        string name = owner ?? "ARRAY";
        var dimensions = new List<IecArrayDimension>();
        bool ok = true;
        foreach (ArrayDimension dimension in node.Dimensions)
        {
            long? low = FixedBound(dimension.Low, name, ref ok);
            long? high = FixedBound(dimension.High, name, ref ok);
            if (low is null || high is null)
            {
                continue;
            }

            if (low > high)
            {
                Report(IecCodes.ArrayBounds, dimension.Origin, name);
                ok = false;
                continue;
            }

            dimensions.Add(new IecArrayDimension(low.Value, high.Value));
        }

        IecType element;
        object? elementStart = null;
        if (node.Element is ArrayType)
        {
            ReportConstruct("ARRAY OF ARRAY", node.Element.Origin);
            element = IecType.Unknown;
        }
        else
        {
            TypeInfo info = ResolveTypeInfo(node.Element, owner);
            element = info.Type;
            elementStart = info.Start;
            if (element.IsBlock)
            {
                ReportConstruct("ARRAY OF function block", node.Element.Origin);
                element = IecType.Unknown;
            }
        }

        if (!ok || element.IsUnknown || dimensions.Count == 0)
        {
            return new TypeInfo(IecType.Unknown, null);
        }

        BigInteger places = 1;
        foreach (IecArrayDimension dimension in dimensions)
        {
            places *= (BigInteger)dimension.High - dimension.Low + 1;
        }

        places *= SlotSpan(element);
        if (places > MaxArraySlots)
        {
            Report(IecCodes.ArrayTooLarge, node.Origin, name, places.ToString(CultureInfo.InvariantCulture), MaxArraySlots);
            return new TypeInfo(IecType.Unknown, null);
        }

        return new TypeInfo(IecType.ArrayOf(element, dimensions, elementStart), null);
    }

    /// <summary>One bound of an array: a fixed whole number. Anything else is reported (unless the expression was reported already) and gives null, with <paramref name="ok"/> false.</summary>
    private long? FixedBound(Expression expression, string owner, ref bool ok)
    {
        BoundExpression bound = BindExpression(expression);
        if (bound is BoundConstant { Value: long value } && bound.Type.IsInteger)
        {
            return value;
        }

        if (bound is not BoundInvalid)
        {
            Report(IecCodes.ArrayBounds, expression.Origin, owner);
        }

        ok = false;
        return null;
    }

    /// <summary>The number of slots one element of an array takes: one, and for a structure its place and everything behind it.</summary>
    private static int SlotSpan(IecType element) => element.IsStruct ? 1 + Flatten(element).Count() : 1;

    // ---------------------------------------------------------------- the declaration

    /// <summary>
    /// An array variable. Like a structure it gets a place of its own with the type of the array and no value, and behind it a slot for every element
    /// (<c>a[1]</c>, <c>m[2,1]</c>, and for a structure as element <c>p[1]</c> followed by <c>p[1].x</c>), with the start values of the declaration or of the type.
    /// </summary>
    private void DeclareArray(VariableBlock block, VariableDeclaration variable, IecType type, object? typeStart)
    {
        object?[]? values = variable.Initial is not null ? BindArrayStart(variable.Initial, type, variable.Name) : typeStart as object?[];
        if (block.IsConstant && variable.Initial is null && typeStart is null)
        {
            Report(IecCodes.NotConstant, variable.Origin, variable.Name);
        }

        var place = new VariableSlot(_slots.Count, variable.Name, string.Empty, type, false, block.IsConstant, null, variable.Origin, false, block.Kind);
        _slots.Add(place);
        _locals[variable.Name] = place;
        foreach ((string suffix, IecType elementType, object? initial) in Flatten(type, string.Empty, values))
        {
            string name = variable.Name + suffix;
            var element = new VariableSlot(_slots.Count, name, string.Empty, elementType, false, block.IsConstant, initial, null, false, block.Kind, null, variable.Name);
            _slots.Add(element);
            _locals[name] = element;
            if (block.Kind == VarKind.Temp)
            {
                _temps.Add(element);
            }
        }
    }

    /// <summary>
    /// The start values of an array, <c>[1, 2, 3]</c> or <c>[3(0), 5]</c>, one for every element from the first, row by row (null where none is given: the element keeps the
    /// start value of its type). More values than elements is an error. Null after a message, or when there is no row of values.
    /// </summary>
    private object?[]? BindArrayStart(Expression initial, IecType type, string name)
    {
        if (initial is not ArrayLiteral literal)
        {
            // a single value (or something that is not a start value at all) does not go into an array; the conversion says so
            BoundExpression single = BindExpression(initial);
            if (!single.Type.IsUnknown)
            {
                ConvertForAssignment(single, type);
            }

            return null;
        }

        IecType element = type.Element!;
        if (element.IsStruct)
        {
            ReportConstruct("array of structures with a start value", literal.Origin);
            return null;
        }

        long total = type.ElementCount;
        var values = new object?[total];
        long position = 0;
        BigInteger given = 0;
        foreach (ArrayItem item in literal.Items)
        {
            long repeat = 1;
            if (item.Count is not null)
            {
                BoundExpression count = BindExpression(item.Count);
                if (count is BoundConstant { Value: long number } && count.Type.IsInteger && number >= 0)
                {
                    repeat = number;
                }
                else
                {
                    if (count is not BoundInvalid)
                    {
                        Report(IecCodes.NotConstant, item.Count.Origin, name);
                    }

                    repeat = 0;
                }
            }

            BoundExpression value = ConvertForAssignment(BindExpression(item.Value), element);
            object? constant = null;
            if (value is BoundConstant fixedValue)
            {
                constant = fixedValue.Value;
            }
            else if (value is not BoundInvalid)
            {
                Report(IecCodes.NotConstant, item.Value.Origin, name);
            }

            given += repeat;
            for (long i = 0; i < repeat && position < total; i++)
            {
                values[position++] = constant;
            }
        }

        if (given > total)
        {
            Report(IecCodes.ArrayStartValues, literal.Origin, name, (int)BigInteger.Min(given, int.MaxValue), (int)total);
        }

        return values;
    }

    /// <summary>
    /// One variable of a <c>VAR_GLOBAL</c> block as external symbols: a single symbol, or for a structure or an array (plan 78) the place of it followed by a symbol
    /// for every field or element, named like the slots of a local one (<c>gTable</c>, <c>gTable[0]</c>, <c>gLine.a.x</c>, …), so that they can be reached with a
    /// fixed or a worked-out index. <paramref name="fromList"/> marks the symbols as those of a list of the project (plan 78).
    /// </summary>
    internal void DeclareGlobal(string gvl, VariableBlock block, VariableDeclaration variable, List<ExternalSymbol> into, bool fromList = false)
    {
        TypeInfo info = ResolveTypeInfo(variable.Type, variable.Name);
        IecType type = info.Type;
        if (type.IsBlock)
        {
            // An instance of a block (also a standard block, plan 79) lays out slots of its own; a list of global variables does not.
            ReportConstruct("function block in a global list", variable.Type.Origin);
            type = IecType.Unknown;
        }

        if (!type.IsArray && !type.IsStruct)
        {
            object? initial = InitialValue(variable, type, block.IsConstant, info.Start);
            into.Add(new ExternalSymbol(gvl, variable.Name, type, block.IsConstant, initial, false, null, fromList));
            return;
        }

        object?[]? values = null;
        if (type.IsArray)
        {
            values = variable.Initial is not null ? BindArrayStart(variable.Initial, type, variable.Name) : info.Start as object?[];
            if (block.IsConstant && variable.Initial is null && info.Start is null)
            {
                Report(IecCodes.NotConstant, variable.Origin, variable.Name);
            }
        }
        else if (variable.Initial is not null)
        {
            BindExpression(variable.Initial);
        }

        into.Add(new ExternalSymbol(gvl, variable.Name, type, block.IsConstant, null, false, null, fromList));
        foreach ((string suffix, IecType elementType, object? initial) in Flatten(type, string.Empty, values))
        {
            into.Add(new ExternalSymbol(gvl, variable.Name + suffix, elementType, block.IsConstant, initial, false, variable.Name, fromList));
        }
    }

    // ---------------------------------------------------------------- lists of global variables (plan 78)

    /// <summary>
    /// The variables of one list of global variables of the project, as external symbols of the list <paramref name="gvl"/>. This binder knows the symbols of the scene and
    /// of the lists before this one (<see cref="BlockRegistry.Externals"/>), and each variable of the list once it is declared, so that a start value or the bound of an
    /// array can use a constant. A block that is not <c>VAR_GLOBAL</c>, and a name that the list has twice, are reported at their place.
    /// </summary>
    internal IReadOnlyList<ExternalSymbol> BindGlobalList(string gvl, IReadOnlyList<VariableBlock> blocks)
    {
        foreach (ExternalSymbol known in _externals)
        {
            RegisterExternal(known);
        }

        var symbols = new List<ExternalSymbol>();
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (VariableBlock block in blocks)
        {
            if (block.Kind != VarKind.Global)
            {
                Report(IecCodes.GlobalListBlock, block.Origin, KeywordOf(block.Kind));
                continue;
            }

            if (block.IsRetain || block.IsPersistent)
            {
                Report(IecCodes.RetainIgnored, block.Origin, block.IsPersistent ? "PERSISTENT" : "RETAIN", string.Join(", ", block.Variables.Select(v => v.Name)));
            }

            foreach (VariableDeclaration variable in block.Variables)
            {
                if (!names.Add(variable.Name))
                {
                    Report(IecCodes.DuplicateName, variable.Origin, variable.Name);
                    continue;
                }

                int before = symbols.Count;
                DeclareGlobal(gvl, block, variable, symbols, fromList: true);
                for (int i = before; i < symbols.Count; i++)
                {
                    RegisterExternal(symbols[i]);
                }
            }
        }

        return symbols;
    }

    private static string KeywordOf(VarKind kind) => kind switch
    {
        VarKind.Input => "VAR_INPUT",
        VarKind.Output => "VAR_OUTPUT",
        VarKind.InOut => "VAR_IN_OUT",
        VarKind.External => "VAR_EXTERNAL",
        VarKind.Temp => "VAR_TEMP",
        VarKind.Global => "VAR_GLOBAL",
        _ => "VAR",
    };

    /// <summary>
    /// A <c>VAR_EXTERNAL</c> block (plan 78): it does not declare a variable, it says that the unit uses a global variable of a list of the project (or of the text). The
    /// variable must exist, with the same type; the name then means that global variable, as it does without the declaration.
    /// </summary>
    private void DeclareExternalBlock(VariableBlock block)
    {
        if (block.IsConstant)
        {
            ReportConstruct("VAR_EXTERNAL CONSTANT", block.Origin);
        }

        foreach (VariableDeclaration variable in block.Variables)
        {
            TypeInfo info = ResolveTypeInfo(variable.Type, variable.Name);
            if (variable.Initial is not null)
            {
                ReportConstruct("start value of VAR_EXTERNAL", variable.Initial.Origin);
            }

            List<VariableSlot> candidates = _externalsByBare.TryGetValue(variable.Name, out List<VariableSlot>? same)
                ? same.Where(s => s.FromList || s.Gvl.Length == 0).ToList()
                : new List<VariableSlot>();
            if (candidates.Count == 0)
            {
                Report(IecCodes.ExternalNotGlobal, variable.Origin, variable.Name);
                continue;
            }

            if (candidates.Count > 1)
            {
                Report(IecCodes.GlobalAmbiguous, variable.Origin, variable.Name, string.Join(", ", candidates.Select(s => s.Gvl)), candidates[0].FullName);
                continue;
            }

            VariableSlot global = candidates[0];
            if (!info.Type.IsUnknown && !global.Type.IsUnknown && !info.Type.Equals(global.Type))
            {
                Report(IecCodes.ExternalTypeMismatch, variable.Origin, variable.Name, info.Type.Name, global.Type.Name);
            }
        }
    }

    // ---------------------------------------------------------------- reading and writing an element or a bit

    private NameExpression Written(IecOrigin origin, string text) => new(origin, text.Split('.'));

    /// <summary>
    /// What a name with an index or a bit points at. Each array in the name is looked up by its name (with the indices that are fixed filled in, and the lowest value
    /// for those that are worked out while the program runs), the indices are checked against the bounds, and the number of the bit against the type. Null after a message.
    /// </summary>
    private AccessPath? ResolveAccess(AccessExpression access)
    {
        string text = string.Empty;
        var indices = new List<BoundIndex>();
        bool ok = true;
        for (int s = 0; s < access.Segments.Count; s++)
        {
            NameSegment segment = access.Segments[s];
            text = text.Length == 0 ? segment.Name : text + "." + segment.Name;
            if (segment.Indices is null)
            {
                continue;
            }

            VariableSlot? place = ResolveSlot(Written(segment.Origin, text));
            if (place is null || place.Type.IsUnknown)
            {
                BindRemainingIndices(access, s);
                return null;
            }

            Use(place);
            if (!place.Type.IsArray)
            {
                Report(IecCodes.NotAnArray, segment.Origin, text);
                BindRemainingIndices(access, s);
                return null;
            }

            IecType array = place.Type;
            if (segment.Indices.Count != array.Dimensions.Count)
            {
                Report(IecCodes.IndexCount, segment.Origin, text, array.Dimensions.Count, segment.Indices.Count);
                BindRemainingIndices(access, s);
                return null;
            }

            string display = text + "[" + string.Join(", ", array.Dimensions) + "]";
            int span = SlotSpan(array.Element!);
            var written = new List<long>();
            for (int d = 0; d < array.Dimensions.Count; d++)
            {
                Expression expression = segment.Indices[d];
                IecArrayDimension dimension = array.Dimensions[d];
                written.Add(dimension.Low);
                BoundExpression value = BindExpression(expression);
                if (value.Type.IsUnknown)
                {
                    ok = false;
                    continue;
                }

                if (!value.Type.IsInteger)
                {
                    Report(IecCodes.IndexNotInteger, expression.Origin, value.Type.Name);
                    ok = false;
                    continue;
                }

                if (value is BoundConstant { Value: long fixedIndex })
                {
                    if (fixedIndex < dimension.Low || fixedIndex > dimension.High)
                    {
                        Report(IecCodes.IndexOutOfBounds, expression.Origin, text, fixedIndex, dimension.Low, dimension.High);
                        ok = false;
                        continue;
                    }

                    written[d] = fixedIndex;
                    continue;
                }

                long stride = span;
                for (int j = d + 1; j < array.Dimensions.Count; j++)
                {
                    stride *= array.Dimensions[j].Length;
                }

                indices.Add(new BoundIndex(expression.Origin, value, dimension.Low, dimension.High, (int)stride, display));
            }

            text += "[" + string.Join(',', written.Select(i => i.ToString(CultureInfo.InvariantCulture))) + "]";
        }

        if (!ok)
        {
            return null;
        }

        VariableSlot? slot = ResolveSlot(Written(access.Origin, text));
        if (slot is null)
        {
            return null;
        }

        IecType type = slot.Type;
        int? bit = access.Bit;
        if (bit is { } number && !type.IsUnknown)
        {
            if (type.Kind is not (IecTypeKind.Int or IecTypeKind.Bits))
            {
                Report(IecCodes.BitAccessType, access.Origin, slot.FullName, type.Name);
                Use(slot);
                return null;
            }

            if (number >= type.Bits)
            {
                Report(IecCodes.BitOutOfRange, access.Origin, number, type.Name, type.Bits - 1);
                Use(slot);
                return null;
            }

            type = IecType.Bool;
        }

        return new AccessPath(slot, indices, bit, type);
    }

    /// <summary>Binds the indices of the rest of a name that cannot be resolved, to report what is wrong in them and to mark their variables as used.</summary>
    private void BindRemainingIndices(AccessExpression access, int from)
    {
        for (int s = from; s < access.Segments.Count; s++)
        {
            foreach (Expression expression in access.Segments[s].Indices ?? (IReadOnlyList<Expression>)Array.Empty<Expression>())
            {
                BindExpression(expression);
            }
        }
    }

    /// <summary>An element or a bit as a value.</summary>
    private BoundExpression BindAccess(AccessExpression access)
    {
        AccessPath? path = ResolveAccess(access);
        if (path is null)
        {
            return new BoundInvalid(access.Origin);
        }

        VariableSlot slot = path.Slot;
        if (path.IsPlain)
        {
            return ValueOf(slot, access.Origin);
        }

        Use(slot);
        if (path.Bit is null && slot.Type.IsPlaceholder)
        {
            // a whole structure, array or instance behind an index that is worked out while the program runs
            return ValueOf(slot, access.Origin);
        }

        if (path.Indices.Count == 0 && path.Bit is { } bit && slot is { IsConstant: true, Initial: long constant })
        {
            return new BoundConstant(access.Origin, IecType.Bool, ((constant >> bit) & 1) != 0);
        }

        return new BoundAccess(access.Origin, path.Type, slot, path.Indices, path.Bit);
    }

    /// <summary>The place an assignment (or <c>=&gt;</c>, or <c>VAR_IN_OUT</c>) writes to for a name with an index or a bit, or null after a message.</summary>
    private AccessPath? ResolveAccessTarget(AccessExpression access)
    {
        AccessPath? path = ResolveAccess(access);
        if (path is null)
        {
            return null;
        }

        Use(path.Slot);
        return CheckWritable(path.Slot, access.Origin) ? path : null;
    }

    /// <summary>The value of a place as an expression: the variable itself, or an access that works out its index and picks its bit.</summary>
    private static BoundExpression ReadOf(IecOrigin origin, AccessPath path) =>
        path.IsPlain ? new BoundVariable(origin, path.Type, path.Slot) : new BoundAccess(origin, path.Type, path.Slot, path.Indices, path.Bit);

    /// <summary>The assignment of a value to a place; <paramref name="value"/> is already in the type of the place.</summary>
    private static BoundStatement WriteOf(IecOrigin origin, AccessPath path, BoundExpression value) =>
        path.IsPlain ? new BoundAssignment(origin, path.Slot, value) : new BoundAccessAssignment(origin, path.Type, path.Slot, path.Indices, path.Bit, value);

    /// <summary>The slot that a structure or an array lays out behind its place at <paramref name="suffix"/> (see <see cref="Flatten"/>).</summary>
    private VariableSlot SlotAt(VariableSlot root, string suffix) => FindSlotText(root.FullName + suffix)!;
}

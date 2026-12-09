namespace FactorySim.Core.Iec;

/// <summary>
/// A type of the built-in PLC: <c>BOOL</c>, the whole numbers, the bit rows, <c>REAL</c>, <c>LREAL</c> and <c>TIME</c>, the type of an instance of a function
/// block, and (plan 77) an enumeration or a structure of the project. Two types are the same when kind, name, width and sign are the same: the members of an
/// enumeration and the fields of a structure are not compared (a name belongs to one type in a project).
/// </summary>
public sealed record IecType(IecTypeKind Kind, string Name, int Bits, bool Signed)
{
    /// <summary>The members of an enumeration, in the order of the declaration. Empty for every other type.</summary>
    public IReadOnlyList<IecEnumMember> Members { get; init; } = Array.Empty<IecEnumMember>();

    /// <summary>The fields of a structure, in the order of the declaration. Empty for every other type.</summary>
    public IReadOnlyList<IecStructField> Fields { get; init; } = Array.Empty<IecStructField>();

    /// <summary>Plan 78: the type of the elements of an array; null for every other type.</summary>
    public IecType? Element { get; init; }

    /// <summary>Plan 78: the bounds of an array, one per dimension, the first one running slowest in the layout. Empty for every other type.</summary>
    public IReadOnlyList<IecArrayDimension> Dimensions { get; init; } = Array.Empty<IecArrayDimension>();

    /// <summary>Plan 78: the start value that every element has when the type of the elements is an alias with a start value (null: the default of the type). Not part of the identity of the type.</summary>
    public object? ElementStart { get; init; }

    public static readonly IecType Unknown = new(IecTypeKind.Unknown, "?", 0, false);
    public static readonly IecType Bool = new(IecTypeKind.Bool, "BOOL", 1, false);
    public static readonly IecType Sint = new(IecTypeKind.Int, "SINT", 8, true);
    public static readonly IecType Int = new(IecTypeKind.Int, "INT", 16, true);
    public static readonly IecType Dint = new(IecTypeKind.Int, "DINT", 32, true);
    public static readonly IecType Usint = new(IecTypeKind.Int, "USINT", 8, false);
    public static readonly IecType Uint = new(IecTypeKind.Int, "UINT", 16, false);
    public static readonly IecType Udint = new(IecTypeKind.Int, "UDINT", 32, false);
    public static readonly IecType Byte = new(IecTypeKind.Bits, "BYTE", 8, false);
    public static readonly IecType Word = new(IecTypeKind.Bits, "WORD", 16, false);
    public static readonly IecType Dword = new(IecTypeKind.Bits, "DWORD", 32, false);
    public static readonly IecType Real = new(IecTypeKind.Real, "REAL", 32, true);
    public static readonly IecType Lreal = new(IecTypeKind.Real, "LREAL", 64, true);
    public static readonly IecType Time = new(IecTypeKind.Time, "TIME", 32, true);

    /// <summary>The type of an untyped whole number. It is called INT in messages.</summary>
    public static readonly IecType LiteralInt = new(IecTypeKind.LiteralInt, "INT", 64, true);

    /// <summary>The type of an untyped number with a fraction. It is called REAL in messages.</summary>
    public static readonly IecType LiteralReal = new(IecTypeKind.LiteralReal, "REAL", 64, true);

    /// <summary>All real types, in the order of the conversion functions: BOOL, the whole numbers, the bit rows, the reals, TIME.</summary>
    public static readonly IReadOnlyList<IecType> All = new[]
    {
        Bool, Sint, Int, Dint, Usint, Uint, Udint, Byte, Word, Dword, Real, Lreal, Time,
    };

    /// <summary>The type of an instance of the function block with this name.</summary>
    public static IecType Block(string name) => new(IecTypeKind.FunctionBlock, name, 0, false);

    /// <summary>An enumeration (plan 77), with its members and the width of an <c>INT</c>.</summary>
    public static IecType Enum(string name, IReadOnlyList<IecEnumMember> members) => new(IecTypeKind.Enum, name, 16, true) { Members = members };

    /// <summary>A structure (plan 77) with these fields.</summary>
    public static IecType Struct(string name, IReadOnlyList<IecStructField> fields) => new(IecTypeKind.Struct, name, 0, false) { Fields = fields };

    /// <summary>Plan 78: an array of <paramref name="element"/> with these bounds. Its name is written the way it is declared, <c>ARRAY [1..5] OF INT</c>.</summary>
    public static IecType ArrayOf(IecType element, IReadOnlyList<IecArrayDimension> dimensions, object? elementStart = null) =>
        new(IecTypeKind.Array, "ARRAY [" + string.Join(", ", dimensions.Select(d => d.ToString())) + "] OF " + element.Name, 0, false)
        {
            Element = element,
            Dimensions = dimensions,
            ElementStart = elementStart,
        };

    public bool IsUnknown => Kind == IecTypeKind.Unknown;

    public bool IsBlock => Kind == IecTypeKind.FunctionBlock;

    public bool IsEnum => Kind == IecTypeKind.Enum;

    public bool IsStruct => Kind == IecTypeKind.Struct;

    public bool IsArray => Kind == IecTypeKind.Array;

    /// <summary>Plan 78: the number of elements of an array (all dimensions); 0 for every other type.</summary>
    public long ElementCount => IsArray ? Dimensions.Aggregate(1L, (count, d) => count * d.Length) : 0;

    /// <summary>True for a type whose variable is a place without a value of its own, with the slots of its members behind it: an instance of a function block, a structure, and (plan 78) an array.</summary>
    public bool IsPlaceholder => Kind is IecTypeKind.FunctionBlock or IecTypeKind.Struct or IecTypeKind.Array;

    public bool IsInteger => Kind is IecTypeKind.Int or IecTypeKind.Bits or IecTypeKind.LiteralInt;

    public bool IsReal => Kind is IecTypeKind.Real or IecTypeKind.LiteralReal;

    public bool IsNumeric => IsInteger || IsReal;

    public bool IsLiteral => Kind is IecTypeKind.LiteralInt or IecTypeKind.LiteralReal;

    /// <summary>True for the types that have a sign (the signed whole numbers and the reals).</summary>
    public bool HasSign => Kind != IecTypeKind.Bits && Signed;

    /// <summary>The smallest value of a whole-number type.</summary>
    public long Min => IsInteger && HasSign ? (Bits >= 64 ? long.MinValue : -(1L << (Bits - 1))) : 0;

    /// <summary>The largest value of a whole-number type.</summary>
    public long Max => !IsInteger ? 0 : HasSign ? (Bits >= 64 ? long.MaxValue : (1L << (Bits - 1)) - 1) : (1L << Bits) - 1;

    public bool Fits(long value) => value >= Min && value <= Max;

    /// <summary>The type with this name (not case-sensitive), or null when it is no supported type.</summary>
    public static IecType? FromName(string name)
    {
        string upper = name.ToUpperInvariant();
        return All.FirstOrDefault(t => t.Name == upper);
    }

    public bool Equals(IecType? other) =>
        other is not null && Kind == other.Kind && Bits == other.Bits && Signed == other.Signed && string.Equals(Name, other.Name, StringComparison.Ordinal);

    public override int GetHashCode() => HashCode.Combine(Kind, Name, Bits, Signed);

    public override string ToString() => Name;
}

/// <summary>Plan 78: the bounds of one dimension of an array, both included.</summary>
public readonly record struct IecArrayDimension(long Low, long High)
{
    public long Length => High - Low + 1;

    public override string ToString() => Low.ToString(System.Globalization.CultureInfo.InvariantCulture) + ".." + High.ToString(System.Globalization.CultureInfo.InvariantCulture);
}

/// <summary>A member of an enumeration with its whole-number value.</summary>
public sealed record IecEnumMember(string Name, long Value);

/// <summary>
/// A field of a structure. <paramref name="Initial"/> is the start value (a <see cref="bool"/>, a <see cref="long"/> or a <see cref="double"/>), null for a field that is
/// a structure itself (its own fields have theirs). For an array (plan 78) it is the row of start values of its elements (an <c>object?[]</c>, null where a value is not given), or null.
/// </summary>
public sealed record IecStructField(string Name, IecType Type, object? Initial);

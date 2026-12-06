namespace FactorySim.Core.Iec;

/// <summary>A type of the built-in PLC: <c>BOOL</c>, the whole numbers, the bit rows, <c>REAL</c>, <c>LREAL</c> and <c>TIME</c>.</summary>
public sealed record IecType(IecTypeKind Kind, string Name, int Bits, bool Signed)
{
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

    public bool IsUnknown => Kind == IecTypeKind.Unknown;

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

    public override string ToString() => Name;
}

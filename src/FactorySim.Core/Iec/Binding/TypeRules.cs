namespace FactorySim.Core.Iec;

/// <summary>Which types go into which, and which type a calculation on two types gives.</summary>
public static class TypeRules
{
    /// <summary>What happens when a value of type <paramref name="from"/> goes into <paramref name="to"/>.</summary>
    public static ConversionKind Classify(IecType from, IecType to)
    {
        if (from.IsUnknown || to.IsUnknown || from == to)
        {
            return ConversionKind.Same;
        }

        // An enumeration (plan 77) only goes into a whole number, as the INT it is stored as; nothing but its own members goes into it. A structure and an array go nowhere.
        if (from.Kind is IecTypeKind.Enum or IecTypeKind.Struct or IecTypeKind.Array || to.Kind is IecTypeKind.Enum or IecTypeKind.Struct or IecTypeKind.Array)
        {
            return from.IsEnum && to.Kind == IecTypeKind.Int ? Classify(IecType.Int, to) : ConversionKind.Forbidden;
        }

        if (from.Kind is IecTypeKind.Bool or IecTypeKind.Time || to.Kind is IecTypeKind.Bool or IecTypeKind.Time)
        {
            return from.Kind == to.Kind ? ConversionKind.Same : ConversionKind.Forbidden;
        }

        if (to.IsReal)
        {
            if (from.IsInteger || from.Kind == IecTypeKind.LiteralReal)
            {
                return ConversionKind.Widen;
            }

            return from.Bits < to.Bits ? ConversionKind.Widen : ConversionKind.Narrow;
        }

        if (from.IsReal)
        {
            return ConversionKind.Narrow;
        }

        // whole number into whole number; a bit row counts as unsigned
        if (from.HasSign == to.HasSign)
        {
            return to.Bits > from.Bits ? ConversionKind.Widen : to.Bits == from.Bits ? ConversionKind.Same : ConversionKind.Narrow;
        }

        if (!from.HasSign && to.HasSign)
        {
            return to.Bits > from.Bits ? ConversionKind.Widen : ConversionKind.SignChange;
        }

        return ConversionKind.SignChange;
    }

    /// <summary>The name of the function that does the conversion: <c>DINT_TO_INT</c>.</summary>
    public static string ConversionFunction(IecType from, IecType to) => from.Name + "_TO_" + to.Name;

    /// <summary>The type of a calculation on two numbers; null when one is no number.</summary>
    public static IecType? CommonNumeric(IecType a, IecType b)
    {
        if (!a.IsNumeric || !b.IsNumeric)
        {
            return null;
        }

        if (a.IsReal || b.IsReal)
        {
            if (a == IecType.Lreal || b == IecType.Lreal)
            {
                return IecType.Lreal;
            }

            return a.IsLiteral && b.IsLiteral ? IecType.LiteralReal : IecType.Real;
        }

        if (a.Kind == IecTypeKind.LiteralInt)
        {
            return b;
        }

        if (b.Kind == IecTypeKind.LiteralInt)
        {
            return a;
        }

        if (a == b)
        {
            return a;
        }

        if (a.HasSign == b.HasSign)
        {
            return a.Bits >= b.Bits ? a : b;
        }

        IecType signed = a.HasSign ? a : b;
        IecType unsigned = a.HasSign ? b : a;
        if (signed.Bits > unsigned.Bits)
        {
            return signed;
        }

        return unsigned.Bits <= 8 ? IecType.Int : IecType.Dint;
    }

    /// <summary>A value brought into the range of its type the way a PLC does it (two's complement).</summary>
    public static long Wrap(IecType type, long value)
    {
        if (!type.IsInteger || type.IsLiteral || type.Bits >= 64)
        {
            return value;
        }

        int shift = 64 - type.Bits;
        return type.HasSign ? (value << shift) >> shift : (long)((ulong)value & ((1UL << type.Bits) - 1));
    }
}

namespace FactorySim.Core.Iec;

/// <summary>The standard functions: <c>ABS</c>, <c>SQRT</c>, <c>MIN</c>, <c>MAX</c>, <c>LIMIT</c>, <c>SEL</c>, <c>MUX</c>, <c>SHL</c>, <c>SHR</c>, <c>ROL</c>, <c>ROR</c>, <c>TRUNC</c> and the conversions.</summary>
public static class StandardFunctions
{
    private static readonly Dictionary<string, StandardFunction> Fixed = new(StringComparer.OrdinalIgnoreCase)
    {
        ["ABS"] = new("ABS", StandardFunctionKind.Abs, 1, 1),
        ["SQRT"] = new("SQRT", StandardFunctionKind.Sqrt, 1, 1),
        ["MIN"] = new("MIN", StandardFunctionKind.Min, 2, 16),
        ["MAX"] = new("MAX", StandardFunctionKind.Max, 2, 16),
        ["LIMIT"] = new("LIMIT", StandardFunctionKind.Limit, 3, 3),
        ["SEL"] = new("SEL", StandardFunctionKind.Sel, 3, 3),
        ["MUX"] = new("MUX", StandardFunctionKind.Mux, 3, 17),
        ["SHL"] = new("SHL", StandardFunctionKind.Shl, 2, 2),
        ["SHR"] = new("SHR", StandardFunctionKind.Shr, 2, 2),
        ["ROL"] = new("ROL", StandardFunctionKind.Rol, 2, 2),
        ["ROR"] = new("ROR", StandardFunctionKind.Ror, 2, 2),
        ["TRUNC"] = new("TRUNC", StandardFunctionKind.Trunc, 1, 1),
    };

    /// <summary>The function with this name (not case-sensitive), or null. <c>INT_TO_REAL</c> and the like are found too.</summary>
    public static StandardFunction? Lookup(string name)
    {
        if (Fixed.TryGetValue(name, out StandardFunction? found))
        {
            return found;
        }

        int split = name.IndexOf("_TO_", StringComparison.OrdinalIgnoreCase);
        if (split <= 0)
        {
            return null;
        }

        IecType? from = IecType.FromName(name[..split]);
        IecType? to = IecType.FromName(name[(split + 4)..]);
        return from is null || to is null
            ? null
            : new StandardFunction(from.Name + "_TO_" + to.Name, StandardFunctionKind.Conversion, 1, 1, from, to);
    }

    /// <summary>The names to suggest from: the fixed functions.</summary>
    public static IReadOnlyCollection<string> Names => Fixed.Keys;
}

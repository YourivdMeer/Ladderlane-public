namespace FactorySim.Core.Iec;

/// <summary>The standard functions of the built-in PLC.</summary>
public enum StandardFunctionKind
{
    Abs,
    Sqrt,
    Min,
    Max,
    Limit,
    Sel,
    Mux,
    Shl,
    Shr,
    Rol,
    Ror,
    Trunc,

    /// <summary>One of the <c>&lt;type&gt;_TO_&lt;type&gt;</c> functions.</summary>
    Conversion,
}

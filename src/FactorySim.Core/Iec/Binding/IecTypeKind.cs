namespace FactorySim.Core.Iec;

/// <summary>The family of an <see cref="IecType"/>.</summary>
public enum IecTypeKind
{
    /// <summary>A type that is not known or not supported. A message was given where it came from; nothing more is reported about it.</summary>
    Unknown,

    Bool,

    /// <summary><c>SINT</c> to <c>UDINT</c>: a whole number with a width and a sign.</summary>
    Int,

    /// <summary><c>BYTE</c>, <c>WORD</c>, <c>DWORD</c>: a row of bits, treated as an unsigned whole number that also takes AND, OR, XOR and NOT.</summary>
    Bits,

    /// <summary><c>REAL</c> and <c>LREAL</c>.</summary>
    Real,

    Time,

    /// <summary>The type of a whole number written in the source without a type (<c>5</c>). It becomes the type it is used for.</summary>
    LiteralInt,

    /// <summary>The type of a number with a fraction written without a type (<c>1.5</c>).</summary>
    LiteralReal,
}

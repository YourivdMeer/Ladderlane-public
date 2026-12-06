namespace FactorySim.Core.Iec;

public enum TokenKind
{
    /// <summary>A name (also a type name such as <c>INT</c>).</summary>
    Identifier,

    /// <summary>A reserved word such as <c>IF</c> or <c>END_VAR</c>.</summary>
    Keyword,

    /// <summary>A whole number, plain or with a base (<c>16#FF</c>) or a type (<c>INT#5</c>).</summary>
    Integer,

    /// <summary>A number with a fraction or exponent.</summary>
    Real,

    /// <summary><c>TRUE</c> or <c>FALSE</c>.</summary>
    Boolean,

    /// <summary><c>T#1h30m</c> or <c>TIME#1.5s</c>.</summary>
    Time,

    /// <summary>A text between single quotes.</summary>
    String,

    /// <summary>A direct address such as <c>%IX0.2</c>.</summary>
    DirectAddress,

    /// <summary>An operator or punctuation mark such as <c>:=</c>, <c>;</c> or <c>(</c>.</summary>
    Symbol,

    /// <summary>Something the lexer could not read; a message says why. The parser can skip it.</summary>
    Error,

    EndOfFile,
}

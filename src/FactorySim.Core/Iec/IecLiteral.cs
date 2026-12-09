using System.Globalization;
using System.Text;

namespace FactorySim.Core.Iec;

/// <summary>The result of <see cref="IecLiteral.Parse"/>: the value (a bool, a long or a double, as the process image holds it), or the message that says what is wrong.</summary>
public sealed record IecLiteralResult(object? Value, IecDiagnostic? Error)
{
    public bool Ok => Error is null;
}

/// <summary>
/// Plan 66: values in IEC notation, for the live values of the programming window. <see cref="Parse"/> reads what the user types
/// for a variable of a given type (<c>TRUE</c>, <c>42</c>, <c>16#FF</c>, <c>1.5</c>, <c>T#2s300ms</c>); <see cref="Format"/> writes a value
/// the same way. Always with a point as decimal mark, whatever the culture of the app: this is code notation, not UI text.
/// The text is read by the lexer of the language, so a value is written exactly as it is written in a program.
/// </summary>
public static class IecLiteral
{
    private const long TimeMin = int.MinValue;
    private const long TimeMax = int.MaxValue;

    /// <summary>An example that <see cref="Parse"/> accepts for the type, for a hint and for the message; empty for an unknown type.</summary>
    public static string Example(IecType type) => type.Kind switch
    {
        IecTypeKind.Bool => "TRUE/FALSE",
        IecTypeKind.Int => "42",
        IecTypeKind.Bits => "16#FF",
        IecTypeKind.Real => "1.5",
        IecTypeKind.Time => "T#2s300ms",
        IecTypeKind.Enum => type.Members.Count > 0 ? type.Members[0].Name : "0",
        _ => string.Empty,
    };

    /// <summary>
    /// Reads the text as a value of the type. A bool for BOOL (<c>TRUE</c>, <c>FALSE</c>, <c>1</c>, <c>0</c>), a long for the whole numbers,
    /// the bit rows and TIME (milliseconds), a double for REAL (rounded to 32 bits as the program does) and LREAL. A whole number must fit
    /// its type; it is not wrapped. The message is <see cref="IecCodes.ValueInvalid"/> or <see cref="IecCodes.ValueOutOfRange"/>.
    /// </summary>
    public static IecLiteralResult Parse(IecType type, string text)
    {
        string trimmed = (text ?? string.Empty).Trim();
        if (type.IsEnum)
        {
            return ParseEnum(type, trimmed);
        }

        if (type.Kind is not (IecTypeKind.Bool or IecTypeKind.Int or IecTypeKind.Bits or IecTypeKind.Real or IecTypeKind.Time))
        {
            return Invalid(type, trimmed);
        }

        // The lexer reads a number without its sign (the sign is a token of its own, except in a typed literal), so the sign is taken here.
        bool negative = false;
        string body = trimmed;
        bool signed = type.Kind != IecTypeKind.Bool && type.Kind != IecTypeKind.Time;
        if (signed && body.Length > 0 && body[0] is '+' or '-')
        {
            negative = body[0] == '-';
            body = body[1..].TrimStart();
        }

        LexResult lexed = StLexer.Lex(body);
        Token? token = lexed.Tokens.Count == 2 ? lexed.Tokens[0] : null;
        if (lexed.Diagnostics.Any(d => d.Severity == IecSeverity.Error))
        {
            return lexed.Diagnostics.Any(d => d.Code == IecCodes.NumberTooLarge) ? OutOfRange(type, trimmed) : Invalid(type, trimmed);
        }

        if (token is null || body.Length == 0 || (token.TypeName is { } prefix && prefix != type.Name))
        {
            return Invalid(type, trimmed);
        }

        switch (type.Kind)
        {
            case IecTypeKind.Bool:
                return token.Kind switch
                {
                    TokenKind.Boolean => new IecLiteralResult(token.BoolValue, null),
                    TokenKind.Integer when !token.Negative && token.IntegerValue <= 1 => new IecLiteralResult(token.IntegerValue == 1, null),
                    _ => Invalid(type, trimmed),
                };
            case IecTypeKind.Time:
                if (token.Kind != TokenKind.Time)
                {
                    return Invalid(type, trimmed);
                }

                return token.Milliseconds is >= TimeMin and <= TimeMax ? new IecLiteralResult(token.Milliseconds, null) : OutOfRange(type, trimmed);
            case IecTypeKind.Real:
                if (token.Kind is not (TokenKind.Real or TokenKind.Integer) || (negative && token.Negative))
                {
                    return Invalid(type, trimmed);
                }

                double real = token.Kind == TokenKind.Real ? token.RealValue : token.IntegerValue;
                if (negative != token.Negative)
                {
                    real = -real;
                }

                if (type == IecType.Real)
                {
                    if (Math.Abs(real) > float.MaxValue)
                    {
                        return OutOfRange(type, trimmed);
                    }

                    real = (double)(float)real;
                }

                return new IecLiteralResult(real, null);
            default:
                if (token.Kind != TokenKind.Integer || (negative && token.Negative))
                {
                    return Invalid(type, trimmed);
                }

                bool minus = negative != token.Negative;
                if (token.IntegerValue > (ulong)long.MaxValue)
                {
                    return OutOfRange(type, trimmed);
                }

                long value = minus ? -(long)token.IntegerValue : (long)token.IntegerValue;
                return type.Fits(value) ? new IecLiteralResult(value, null) : OutOfRange(type, trimmed);
        }
    }

    /// <summary>
    /// Plan 77: a value for an enumeration: the name of a member (<c>Red</c>, or <c>Color.Red</c> with the type in front, not case-sensitive) or a whole number in the
    /// range of an <c>INT</c> (the value is kept as it is, also when no member has it).
    /// </summary>
    private static IecLiteralResult ParseEnum(IecType type, string text)
    {
        string name = text.StartsWith(type.Name + ".", StringComparison.OrdinalIgnoreCase) ? text[(type.Name.Length + 1)..] : text;
        if (type.Members.FirstOrDefault(m => m.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) is { } member)
        {
            return new IecLiteralResult(member.Value, null);
        }

        IecLiteralResult number = Parse(IecType.Int, text);
        return number.Ok ? number : Invalid(type, text);
    }

    /// <summary>A value in IEC notation: <c>TRUE</c>, <c>42</c>, <c>16#FF</c>, <c>1.5</c>, <c>T#2s300ms</c>. A point as decimal mark, whatever the culture. An enumeration is shown by the name of the member (the number when no member has the value).</summary>
    public static string Format(IecType type, PlcValue value)
    {
        switch (type.Kind)
        {
            case IecTypeKind.Bool:
                return value.I != 0 ? "TRUE" : "FALSE";
            case IecTypeKind.Bits:
                return "16#" + value.I.ToString("X", CultureInfo.InvariantCulture);
            case IecTypeKind.Time:
                return FormatTime(value.I);
            case IecTypeKind.Real:
                return FormatReal(type, value.D);
            case IecTypeKind.Int:
                return value.I.ToString(CultureInfo.InvariantCulture);
            case IecTypeKind.Enum:
                return type.Members.FirstOrDefault(m => m.Value == value.I)?.Name ?? value.I.ToString(CultureInfo.InvariantCulture);
            default:
                return "?";
        }
    }

    private static string FormatReal(IecType type, double value)
    {
        if (double.IsNaN(value))
        {
            return "NaN";
        }

        if (double.IsInfinity(value))
        {
            return value > 0 ? "INF" : "-INF";
        }

        string text = type == IecType.Real
            ? ((float)value).ToString("R", CultureInfo.InvariantCulture)
            : value.ToString("R", CultureInfo.InvariantCulture);
        int exponent = text.IndexOf('E');
        if (text.Contains('.'))
        {
            return text;
        }

        // A real always shows that it is one: 2.0, 1.0E+30.
        return exponent < 0 ? text + ".0" : text.Insert(exponent, ".0");
    }

    private static string FormatTime(long milliseconds)
    {
        if (milliseconds == 0)
        {
            return "T#0ms";
        }

        var text = new StringBuilder("T#");
        long rest = milliseconds;
        if (rest < 0)
        {
            text.Append('-');
            rest = -rest;
        }

        (string Unit, long Size)[] units = { ("d", 86_400_000), ("h", 3_600_000), ("m", 60_000), ("s", 1000), ("ms", 1) };
        foreach ((string unit, long size) in units)
        {
            if (rest >= size)
            {
                text.Append(rest / size).Append(unit);
                rest %= size;
            }
        }

        return text.ToString();
    }

    private static IecLiteralResult Invalid(IecType type, string text) =>
        Fail(IecCodes.ValueInvalid, text, type.Name, Example(type));

    private static IecLiteralResult OutOfRange(IecType type, string text)
    {
        (string low, string high) = type.Kind switch
        {
            IecTypeKind.Time => (FormatTime(TimeMin), FormatTime(TimeMax)),
            IecTypeKind.Real => type == IecType.Real
                ? (FormatReal(type, -float.MaxValue), FormatReal(type, float.MaxValue))
                : (FormatReal(type, -double.MaxValue), FormatReal(type, double.MaxValue)),
            _ => (type.Min.ToString(CultureInfo.InvariantCulture), type.Max.ToString(CultureInfo.InvariantCulture)),
        };
        return Fail(IecCodes.ValueOutOfRange, text, type.Name, low, high);
    }

    private static IecLiteralResult Fail(string code, string text, params object?[] rest)
    {
        object?[] args = new object?[rest.Length + 1];
        args[0] = text;
        rest.CopyTo(args, 1);
        return new IecLiteralResult(null, new IecDiagnostic(code, IecSeverity.Error, IecOrigin.At(1, 1, Math.Max(text.Length, 1)), args));
    }
}

namespace FactorySim.Core.Iec;

/// <summary>One piece of ST source with its place. The value fields are set for the literal kinds only.</summary>
public sealed record Token(TokenKind Kind, string Text, IecOrigin Origin)
{
    /// <summary>The text in capitals: keywords and names compare on this; <see cref="Text"/> keeps the spelling.</summary>
    public string Upper => Text.ToUpperInvariant();

    /// <summary>For <see cref="TokenKind.Integer"/>: the value. The sign is a separate token, except in a typed literal.</summary>
    public ulong IntegerValue { get; init; }

    /// <summary>True when a typed literal such as <c>INT#-5</c> carried a minus sign.</summary>
    public bool Negative { get; init; }

    /// <summary>For <see cref="TokenKind.Real"/>.</summary>
    public double RealValue { get; init; }

    /// <summary>For <see cref="TokenKind.Boolean"/>.</summary>
    public bool BoolValue { get; init; }

    /// <summary>For <see cref="TokenKind.Time"/>: the length in milliseconds (negative for <c>T#-5s</c>).</summary>
    public long Milliseconds { get; init; }

    /// <summary>The type written in front of a literal (<c>INT</c> in <c>INT#5</c>), in capitals; null when there is none.</summary>
    public string? TypeName { get; init; }

    /// <summary>The base of a whole number: 2, 8, 10 or 16.</summary>
    public int Base { get; init; } = 10;

    public bool IsSymbol(string text) => Kind == TokenKind.Symbol && Text == text;

    public bool IsKeyword(string upper) => Kind == TokenKind.Keyword && Upper == upper;
}

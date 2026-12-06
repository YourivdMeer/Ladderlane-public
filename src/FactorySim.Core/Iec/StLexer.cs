using System.Globalization;

namespace FactorySim.Core.Iec;

/// <summary>
/// Plan 54: splits ST source into tokens, each with its place. Keywords and names do not depend on capitals.
/// Comments are skipped; a pragma in braces is skipped with a warning. A piece the lexer cannot read becomes an
/// <see cref="TokenKind.Error"/> token plus a message, and reading goes on, so one run shows more than one mistake.
/// Line and column are 1-based, a tab is one column, and <c>\r\n</c>, <c>\n</c> and <c>\r</c> each end one line.
/// </summary>
public static class StLexer
{
    private static readonly HashSet<string> Keywords = new(StringComparer.OrdinalIgnoreCase)
    {
        "PROGRAM", "END_PROGRAM", "FUNCTION", "END_FUNCTION", "FUNCTION_BLOCK", "END_FUNCTION_BLOCK",
        "VAR", "VAR_INPUT", "VAR_OUTPUT", "VAR_IN_OUT", "VAR_GLOBAL", "VAR_TEMP", "VAR_EXTERNAL", "END_VAR",
        "CONSTANT", "RETAIN", "PERSISTENT", "AT",
        "IF", "THEN", "ELSIF", "ELSE", "END_IF",
        "CASE", "OF", "END_CASE",
        "FOR", "TO", "BY", "DO", "END_FOR",
        "WHILE", "END_WHILE", "REPEAT", "UNTIL", "END_REPEAT",
        "EXIT", "RETURN", "CONTINUE",
        "AND", "OR", "XOR", "NOT", "MOD",
        "TYPE", "END_TYPE", "STRUCT", "END_STRUCT", "ARRAY",
    };

    /// <summary>The keywords, for completion.</summary>
    public static IReadOnlyCollection<string> KeywordNames => Keywords;

    private static readonly string[] TwoCharacterSymbols = { ":=", "=>", "<=", ">=", "<>", "**", ".." };

    private const string OneCharacterSymbols = "+-*/=<>()[],;:.&^";

    public static LexResult Lex(string source, string? pou = null, IecPart part = IecPart.Body)
    {
        var run = new Run(source, pou, part);
        run.Go();
        return new LexResult(run.Tokens, run.Diagnostics);
    }

    private static bool IsLetter(char c) => c is (>= 'a' and <= 'z') or (>= 'A' and <= 'Z') or '_';

    private static bool IsDigit(char c) => c is >= '0' and <= '9';

    private static bool IsHexDigit(char c) => IsDigit(c) || c is (>= 'a' and <= 'f') or (>= 'A' and <= 'F');

    private sealed class Run
    {
        private readonly string _s;
        private readonly string? _pou;
        private readonly IecPart _part;
        private int _i;
        private int _line = 1;
        private int _column = 1;

        public Run(string source, string? pou, IecPart part)
        {
            _s = source;
            _pou = pou;
            _part = part;
        }

        public List<Token> Tokens { get; } = new();

        public List<IecDiagnostic> Diagnostics { get; } = new();

        private char At(int index) => index < _s.Length ? _s[index] : '\0';

        private IecOrigin Origin(int line, int column, int length) => new(_pou, _part, line, column, length);

        private void Report(string code, IecSeverity severity, IecOrigin origin, params object?[] args) =>
            Diagnostics.Add(new IecDiagnostic(code, severity, origin, args));

        /// <summary>Moves forward <paramref name="count"/> characters and keeps the line and column right.</summary>
        private void Advance(int count)
        {
            for (int n = 0; n < count && _i < _s.Length; n++)
            {
                char c = _s[_i++];
                if (c == '\n' || (c == '\r' && At(_i) != '\n'))
                {
                    _line++;
                    _column = 1;
                }
                else if (c != '\r')
                {
                    _column++;
                }
            }
        }

        public void Go()
        {
            while (_i < _s.Length)
            {
                char c = _s[_i];
                if (c is ' ' or '\t' or '\r' or '\n' or '\f' or '\v')
                {
                    Advance(1);
                }
                else if (c == '(' && At(_i + 1) == '*')
                {
                    BlockComment();
                }
                else if (c == '/' && At(_i + 1) == '/')
                {
                    while (_i < _s.Length && _s[_i] != '\n' && _s[_i] != '\r')
                    {
                        Advance(1);
                    }
                }
                else if (c == '{')
                {
                    Pragma();
                }
                else if (IsLetter(c))
                {
                    Word();
                }
                else if (IsDigit(c))
                {
                    NumberToken();
                }
                else if (c == '\'')
                {
                    StringLiteral();
                }
                else if (c == '%')
                {
                    DirectAddress();
                }
                else
                {
                    Symbol();
                }
            }

            Tokens.Add(new Token(TokenKind.EndOfFile, string.Empty, Origin(_line, _column, 0)));
        }

        private void BlockComment()
        {
            int line = _line, column = _column;
            Advance(2);
            while (_i < _s.Length && !(_s[_i] == '*' && At(_i + 1) == ')'))
            {
                Advance(1);
            }

            if (_i >= _s.Length)
            {
                Report(IecCodes.CommentNotClosed, IecSeverity.Error, Origin(line, column, 2));
                return;
            }

            Advance(2);
        }

        private void Pragma()
        {
            int start = _i, line = _line, column = _column;
            while (_i < _s.Length && _s[_i] != '}')
            {
                Advance(1);
            }

            if (_i >= _s.Length)
            {
                Report(IecCodes.PragmaNotClosed, IecSeverity.Error, Origin(line, column, 1));
                return;
            }

            Advance(1);
            string text = _s[start.._i];
            Report(IecCodes.PragmaIgnored, IecSeverity.Warning, Origin(line, column, text.Length), text);
        }

        private void Word()
        {
            int start = _i, line = _line, column = _column;
            while (IsLetter(At(_i)) || IsDigit(At(_i)))
            {
                Advance(1);
            }

            string word = _s[start.._i];
            if (At(_i) == '#')
            {
                string upper = word.ToUpperInvariant();
                if (upper is "T" or "TIME")
                {
                    TimeLiteral(start, line, column);
                }
                else
                {
                    TypedLiteral(start, line, column, upper);
                }

                return;
            }

            IecOrigin origin = Origin(line, column, word.Length);
            if (word.Equals("TRUE", StringComparison.OrdinalIgnoreCase) || word.Equals("FALSE", StringComparison.OrdinalIgnoreCase))
            {
                Tokens.Add(new Token(TokenKind.Boolean, word, origin) { BoolValue = word.Equals("TRUE", StringComparison.OrdinalIgnoreCase) });
            }
            else
            {
                Tokens.Add(new Token(Keywords.Contains(word) ? TokenKind.Keyword : TokenKind.Identifier, word, origin));
            }
        }

        /// <summary>What <see cref="ReadNumber"/> found.</summary>
        private sealed class Number
        {
            public TokenKind Kind = TokenKind.Integer;
            public ulong Integer;
            public double Real;
            public int Base = 10;
            public bool Failed;
        }

        private void NumberToken()
        {
            int start = _i, line = _line, column = _column;
            Number number = ReadNumber(start, line, column, start);
            AddNumberToken(start, line, column, number, null, false);
        }

        private void AddNumberToken(int start, int line, int column, Number number, string? typeName, bool negative)
        {
            string text = _s[start.._i];
            IecOrigin origin = Origin(line, column, text.Length);
            if (number.Failed)
            {
                Tokens.Add(new Token(TokenKind.Error, text, origin));
                return;
            }

            Tokens.Add(new Token(number.Kind, text, origin)
            {
                IntegerValue = number.Integer,
                RealValue = number.Real,
                Base = number.Base,
                TypeName = typeName,
                Negative = negative,
            });
        }

        /// <summary>
        /// Reads a number at <see cref="_i"/>: digits with <c>_</c>, a base (<c>16#FF</c>), a fraction and an exponent.
        /// Messages point at the place of the character inside the token that starts at <paramref name="tokenStart"/>.
        /// </summary>
        private Number ReadNumber(int numberStart, int line, int column, int tokenStart)
        {
            var number = new Number();
            int ColumnOf(int index) => column + (index - tokenStart);

            ReadDigits();
            string digits = _s[numberStart.._i].Replace("_", string.Empty);

            if (At(_i) == '#' && digits is "2" or "8" or "16")
            {
                number.Base = int.Parse(digits, CultureInfo.InvariantCulture);
                Advance(1);
                int runStart = _i;
                while (IsHexDigit(At(_i)) || (At(_i) == '_' && IsHexDigit(At(_i + 1))))
                {
                    Advance(1);
                }

                if (_i == runStart)
                {
                    Report(IecCodes.TypedLiteralInvalid, IecSeverity.Error, Origin(line, column, _i - tokenStart), _s[tokenStart.._i]);
                    number.Failed = true;
                    return number;
                }

                ulong value = 0;
                for (int k = runStart; k < _i; k++)
                {
                    char c = _s[k];
                    if (c == '_')
                    {
                        continue;
                    }

                    int digit = int.Parse(c.ToString(), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                    if (digit >= number.Base)
                    {
                        Report(IecCodes.DigitNotInBase, IecSeverity.Error, Origin(line, ColumnOf(k), 1), c.ToString(), number.Base);
                        number.Failed = true;
                        return number;
                    }

                    if (value > (ulong.MaxValue - (ulong)digit) / (ulong)number.Base)
                    {
                        Report(IecCodes.NumberTooLarge, IecSeverity.Error, Origin(line, column, _i - tokenStart), _s[tokenStart.._i]);
                        number.Failed = true;
                        return number;
                    }

                    value = value * (ulong)number.Base + (ulong)digit;
                }

                number.Integer = value;
                return number;
            }

            bool isReal = false;
            if (At(_i) == '.' && IsDigit(At(_i + 1)))
            {
                isReal = true;
                Advance(1);
                ReadDigits();
            }

            if (At(_i) is 'e' or 'E')
            {
                int look = _i + 1;
                if (At(look) is '+' or '-')
                {
                    look++;
                }

                if (IsDigit(At(look)))
                {
                    isReal = true;
                    Advance(look - _i);
                    ReadDigits();
                }
            }

            string text = _s[numberStart.._i].Replace("_", string.Empty);
            if (isReal)
            {
                number.Kind = TokenKind.Real;
                number.Real = double.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture);
                if (double.IsInfinity(number.Real))
                {
                    Report(IecCodes.NumberTooLarge, IecSeverity.Error, Origin(line, column, _i - tokenStart), _s[tokenStart.._i]);
                    number.Failed = true;
                }

                return number;
            }

            if (!ulong.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out number.Integer))
            {
                Report(IecCodes.NumberTooLarge, IecSeverity.Error, Origin(line, column, _i - tokenStart), _s[tokenStart.._i]);
                number.Failed = true;
            }

            return number;
        }

        private void ReadDigits()
        {
            while (IsDigit(At(_i)) || (At(_i) == '_' && IsDigit(At(_i + 1))))
            {
                Advance(1);
            }
        }

        private void TypedLiteral(int start, int line, int column, string typeName)
        {
            Advance(1);
            bool negative = false;
            if (At(_i) == '-' || At(_i) == '+')
            {
                negative = At(_i) == '-';
                Advance(1);
            }

            if (IsDigit(At(_i)))
            {
                Number number = ReadNumber(_i, line, column, start);
                AddNumberToken(start, line, column, number, typeName, negative);
                return;
            }

            if (IsLetter(At(_i)))
            {
                int wordStart = _i;
                while (IsLetter(At(_i)) || IsDigit(At(_i)))
                {
                    Advance(1);
                }

                string value = _s[wordStart.._i];
                bool isTrue = value.Equals("TRUE", StringComparison.OrdinalIgnoreCase);
                if (!negative && (isTrue || value.Equals("FALSE", StringComparison.OrdinalIgnoreCase)))
                {
                    Tokens.Add(new Token(TokenKind.Boolean, _s[start.._i], Origin(line, column, _i - start)) { BoolValue = isTrue, TypeName = typeName });
                    return;
                }
            }

            string text = _s[start.._i];
            Report(IecCodes.TypedLiteralInvalid, IecSeverity.Error, Origin(line, column, text.Length), text);
            Tokens.Add(new Token(TokenKind.Error, text, Origin(line, column, text.Length)));
        }

        private void TimeLiteral(int start, int line, int column)
        {
            Advance(1);
            bool negative = false;
            if (At(_i) == '-')
            {
                negative = true;
                Advance(1);
            }

            double total = 0;
            bool ok = false;
            while (IsDigit(At(_i)))
            {
                int numberStart = _i;
                ReadDigits();
                if (At(_i) == '.' && IsDigit(At(_i + 1)))
                {
                    Advance(1);
                    ReadDigits();
                }

                double amount = double.Parse(_s[numberStart.._i].Replace("_", string.Empty), NumberStyles.Float, CultureInfo.InvariantCulture);
                char unit = char.ToLowerInvariant(At(_i));
                double factor;
                if (unit == 'm' && char.ToLowerInvariant(At(_i + 1)) == 's')
                {
                    factor = 1;
                    Advance(2);
                }
                else
                {
                    factor = unit switch { 'd' => 86_400_000, 'h' => 3_600_000, 'm' => 60_000, 's' => 1000, _ => 0 };
                    if (factor == 0)
                    {
                        ok = false;
                        break;
                    }

                    Advance(1);
                }

                total += amount * factor;
                ok = true;
            }

            if (ok && (IsLetter(At(_i)) || At(_i) == '.'))
            {
                ok = false;
            }

            if (!ok)
            {
                while (IsLetter(At(_i)) || IsDigit(At(_i)) || At(_i) == '.')
                {
                    Advance(1);
                }
            }

            string text = _s[start.._i];
            IecOrigin origin = Origin(line, column, text.Length);
            if (!ok)
            {
                Report(IecCodes.TimeLiteralInvalid, IecSeverity.Error, origin, text);
                Tokens.Add(new Token(TokenKind.Error, text, origin));
                return;
            }

            long milliseconds = (long)Math.Round(total, MidpointRounding.AwayFromZero);
            Tokens.Add(new Token(TokenKind.Time, text, origin) { Milliseconds = negative ? -milliseconds : milliseconds });
        }

        private void StringLiteral()
        {
            int start = _i, line = _line, column = _column;
            Advance(1);
            while (_i < _s.Length && _s[_i] != '\'' && _s[_i] != '\n' && _s[_i] != '\r')
            {
                Advance(_s[_i] == '$' && At(_i + 1) != '\n' && At(_i + 1) != '\r' ? 2 : 1);
            }

            if (At(_i) != '\'')
            {
                string open = _s[start.._i];
                IecOrigin bad = Origin(line, column, open.Length);
                Report(IecCodes.StringNotClosed, IecSeverity.Error, bad);
                Tokens.Add(new Token(TokenKind.Error, open, bad));
                return;
            }

            Advance(1);
            string text = _s[start.._i];
            Tokens.Add(new Token(TokenKind.String, text, Origin(line, column, text.Length)));
        }

        private void DirectAddress()
        {
            int start = _i, line = _line, column = _column;
            int look = _i + 1;
            if (At(look) is 'I' or 'Q' or 'M' or 'i' or 'q' or 'm')
            {
                look++;
                if (At(look) is 'X' or 'B' or 'W' or 'D' or 'L' or 'x' or 'b' or 'w' or 'd' or 'l')
                {
                    look++;
                }

                if (IsDigit(At(look)))
                {
                    while (IsDigit(At(look)) || (At(look) == '.' && IsDigit(At(look + 1))))
                    {
                        look++;
                    }

                    Advance(look - _i);
                    string text = _s[start.._i];
                    Tokens.Add(new Token(TokenKind.DirectAddress, text, Origin(line, column, text.Length)));
                    return;
                }
            }

            Symbol();
        }

        private void Symbol()
        {
            int line = _line, column = _column;
            foreach (string symbol in TwoCharacterSymbols)
            {
                if (_s[_i] == symbol[0] && At(_i + 1) == symbol[1])
                {
                    Advance(2);
                    Tokens.Add(new Token(TokenKind.Symbol, symbol, Origin(line, column, 2)));
                    return;
                }
            }

            string one = _s[_i].ToString();
            Advance(1);
            if (OneCharacterSymbols.Contains(one[0]))
            {
                Tokens.Add(new Token(TokenKind.Symbol, one, Origin(line, column, 1)));
                return;
            }

            IecOrigin origin = Origin(line, column, 1);
            Report(IecCodes.UnknownCharacter, IecSeverity.Error, origin, one);
            Tokens.Add(new Token(TokenKind.Error, one, origin));
        }
    }
}

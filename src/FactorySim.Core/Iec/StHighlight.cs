namespace FactorySim.Core.Iec;

/// <summary>
/// Plan 62: the coloured pieces of ST source, from the lexer, so keywords in any spelling and comments over more
/// than one line are right. The lexer makes no tokens of comments and pragmas; they are the text between two
/// tokens, and are cut into one piece per line. <c>IO.name</c> (in any case) is one piece of its own kind.
/// </summary>
public static class StHighlight
{
    private static readonly HashSet<string> TypeNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "BOOL", "SINT", "INT", "DINT", "LINT", "USINT", "UINT", "UDINT", "ULINT", "BYTE", "WORD", "DWORD", "LWORD",
        "REAL", "LREAL", "TIME", "STRING", "WSTRING", "DATE", "TOD", "DT",
    };

    /// <summary>The pieces in order of place, without overlap.</summary>
    public static IReadOnlyList<StHighlightSpan> Spans(string source)
    {
        var spans = new List<StHighlightSpan>();
        if (source.Length == 0)
        {
            return spans;
        }

        List<int> lineStarts = LineStarts(source);
        IReadOnlyList<Token> tokens = StLexer.Lex(source).Tokens;
        int previousEnd = 0;
        for (int i = 0; i < tokens.Count; i++)
        {
            Token token = tokens[i];
            int start = token.Kind == TokenKind.EndOfFile
                ? source.Length
                : Offset(lineStarts, token.Origin.Line, token.Origin.Column, source.Length);
            if (start > previousEnd)
            {
                Gap(source, previousEnd, start, lineStarts, spans);
            }

            int end = Math.Min(start + token.Origin.Length, source.Length);
            if (token.Kind == TokenKind.Identifier && token.Upper == "IO" && i + 2 < tokens.Count
                && tokens[i + 1].IsSymbol(".") && tokens[i + 2].Kind == TokenKind.Identifier
                && tokens[i + 2].Origin.Line == token.Origin.Line)
            {
                Token name = tokens[i + 2];
                end = Math.Min(Offset(lineStarts, name.Origin.Line, name.Origin.Column, source.Length) + name.Origin.Length, source.Length);
                AddRange(source, start, end, StHighlightKind.IoVariable, lineStarts, spans);
                i += 2;
            }
            else if (KindOf(token) is { } kind)
            {
                AddRange(source, start, end, kind, lineStarts, spans);
            }

            previousEnd = Math.Max(previousEnd, end);
        }

        spans.Sort((a, b) => a.Line != b.Line ? a.Line.CompareTo(b.Line) : a.Column.CompareTo(b.Column));
        return spans;
    }

    private static StHighlightKind? KindOf(Token token) => token.Kind switch
    {
        TokenKind.Keyword => StHighlightKind.Keyword,
        TokenKind.Identifier => TypeNames.Contains(token.Text) ? StHighlightKind.Type : null,
        TokenKind.Integer or TokenKind.Real or TokenKind.Boolean or TokenKind.Time or TokenKind.DirectAddress => StHighlightKind.Number,
        TokenKind.String => StHighlightKind.String,
        TokenKind.Error => StHighlightKind.Error,
        _ => null,
    };

    /// <summary>The text between two tokens holds white space, comments and pragmas, and nothing else.</summary>
    private static void Gap(string s, int from, int to, List<int> lineStarts, List<StHighlightSpan> spans)
    {
        int i = from;
        while (i < to)
        {
            char c = s[i];
            if (char.IsWhiteSpace(c))
            {
                i++;
                continue;
            }

            int end;
            if (c == '(' && i + 1 < to && s[i + 1] == '*')
            {
                int close = s.IndexOf("*)", i + 2, to - (i + 2), StringComparison.Ordinal);
                end = close < 0 ? to : close + 2;
            }
            else if (c == '/' && i + 1 < to && s[i + 1] == '/')
            {
                end = i;
                while (end < to && s[end] != '\n' && s[end] != '\r')
                {
                    end++;
                }
            }
            else if (c == '{')
            {
                int close = s.IndexOf('}', i + 1, to - (i + 1));
                end = close < 0 ? to : close + 1;
            }
            else
            {
                end = i + 1;
            }

            AddRange(s, i, end, StHighlightKind.Comment, lineStarts, spans);
            i = end;
        }
    }

    /// <summary>Adds the range, cut at line ends.</summary>
    private static void AddRange(string s, int start, int end, StHighlightKind kind, List<int> lineStarts, List<StHighlightSpan> spans)
    {
        int i = start;
        while (i < end)
        {
            int pieceEnd = i;
            while (pieceEnd < end && s[pieceEnd] != '\n' && s[pieceEnd] != '\r')
            {
                pieceEnd++;
            }

            if (pieceEnd > i)
            {
                (int line, int column) = Place(lineStarts, i);
                spans.Add(new StHighlightSpan(line, column, pieceEnd - i, kind));
            }

            i = pieceEnd < end ? pieceEnd + 1 : end;
        }
    }

    /// <summary>The start of each line; <c>\r\n</c>, <c>\n</c> and <c>\r</c> each end one line, as in the lexer.</summary>
    private static List<int> LineStarts(string s)
    {
        var starts = new List<int> { 0 };
        for (int i = 0; i < s.Length; i++)
        {
            if (s[i] == '\n' || (s[i] == '\r' && !(i + 1 < s.Length && s[i + 1] == '\n')))
            {
                starts.Add(i + 1);
            }
        }

        return starts;
    }

    private static int Offset(List<int> lineStarts, int line, int column, int length) =>
        Math.Min(lineStarts[Math.Clamp(line - 1, 0, lineStarts.Count - 1)] + column - 1, length);

    private static (int Line, int Column) Place(List<int> lineStarts, int offset)
    {
        int index = lineStarts.BinarySearch(offset);
        if (index < 0)
        {
            index = ~index - 1;
        }

        return (index + 1, offset - lineStarts[index] + 1);
    }
}

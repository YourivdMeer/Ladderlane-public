namespace FactorySim.Core.Iec;

/// <summary>
/// Plan 65: finds and replaces a name in ST source. It reads the tokens of <see cref="StLexer"/>, so a name in a comment, a string or a
/// pragma is never touched and capitals do not matter. A qualified name (<c>IO.iStart</c>) matches the three tokens in a row; a name
/// without a point (<c>nCount</c>) matches a name that does not stand behind a point, so <c>IO.nCount</c> is left alone.
/// </summary>
public static class StRename
{
    /// <summary>The places where <paramref name="name"/> is used: the first token of each match.</summary>
    public static IReadOnlyList<IecOrigin> Find(string text, string name) =>
        Matches(text, name).Select(m => m.First).ToList();

    /// <summary>The numbers (1-based) of the lines where <paramref name="name"/> is used, each once, in order.</summary>
    public static IReadOnlyList<int> Lines(string text, string name) =>
        Find(text, name).Select(o => o.Line).Distinct().ToList();

    /// <summary>Replaces every use of <paramref name="oldName"/> by <paramref name="newName"/>; the rest of the text stays as it is.</summary>
    public static string Apply(string text, string oldName, string newName)
    {
        List<Match> matches = Matches(text, oldName);
        if (matches.Count == 0)
        {
            return text;
        }

        int[] lineStarts = LineStarts(text);
        var result = new System.Text.StringBuilder(text);
        for (int i = matches.Count - 1; i >= 0; i--)                // from the back, so the earlier places stay valid
        {
            int start = Index(lineStarts, matches[i].First);
            int end = Index(lineStarts, matches[i].Last) + matches[i].Last.Length;
            result.Remove(start, end - start);
            result.Insert(start, newName);
        }

        return result.ToString();
    }

    private readonly record struct Match(IecOrigin First, IecOrigin Last);

    private static List<Match> Matches(string text, string name)
    {
        string[] parts = name.Split('.', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var found = new List<Match>();
        if (parts.Length == 0)
        {
            return found;
        }

        IReadOnlyList<Token> tokens = StLexer.Lex(text).Tokens;
        for (int i = 0; i < tokens.Count; i++)
        {
            bool afterPoint = i > 0 && tokens[i - 1].IsSymbol(".");
            if (afterPoint && parts.Length == 1)
            {
                continue;
            }

            int last = i + (parts.Length - 1) * 2;
            if (last >= tokens.Count || !MatchesAt(tokens, i, parts))
            {
                continue;
            }

            found.Add(new Match(tokens[i].Origin, tokens[last].Origin));
            i = last;
        }

        return found;
    }

    private static bool MatchesAt(IReadOnlyList<Token> tokens, int at, string[] parts)
    {
        for (int p = 0; p < parts.Length; p++)
        {
            Token name = tokens[at + p * 2];
            if (name.Kind != TokenKind.Identifier || !string.Equals(name.Text, parts[p], StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            if (p < parts.Length - 1 && !tokens[at + p * 2 + 1].IsSymbol("."))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>The index of the first character of every line; <c>\r\n</c>, <c>\n</c> and <c>\r</c> each end one line, as in the lexer.</summary>
    private static int[] LineStarts(string text)
    {
        var starts = new List<int> { 0 };
        for (int i = 0; i < text.Length; i++)
        {
            if (text[i] == '\r' && i + 1 < text.Length && text[i + 1] == '\n')
            {
                i++;
                starts.Add(i + 1);
            }
            else if (text[i] is '\r' or '\n')
            {
                starts.Add(i + 1);
            }
        }

        return starts.ToArray();
    }

    private static int Index(int[] lineStarts, IecOrigin origin) => lineStarts[origin.Line - 1] + origin.Column - 1;
}

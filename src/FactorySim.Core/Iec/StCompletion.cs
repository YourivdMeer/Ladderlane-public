namespace FactorySim.Core.Iec;

/// <summary>What kind of thing an item of the completion is.</summary>
public enum StCompletionKind
{
    Variable,
    Io,
    Keyword,
    Function,
}

/// <summary>One offer of the completion: the text to insert (for a member after the dot, just the name) and what it is.</summary>
public sealed record StCompletionItem(string Text, StCompletionKind Kind, string Detail);

/// <summary>
/// Plan 63: what the editor offers at a place in the text. After <c>IO.</c> (in any case) only the variables of that list; elsewhere
/// the local variables, the name of every list, the keywords and the standard functions. Nothing in a comment or a string.
/// </summary>
public static class StCompletion
{
    /// <summary>
    /// The offers at line and column (1-based; the column of the character after the cursor), filtered on the letters before
    /// the cursor, not case-sensitive. <paramref name="symbols"/> with a list name are members of that list; without one they are local.
    /// </summary>
    public static IReadOnlyList<StCompletionItem> At(string text, int line, int column, IReadOnlyList<ExternalSymbol> symbols)
    {
        int cursor = Offset(text, line, column);
        if (InCommentOrString(text, line, column))
        {
            return Array.Empty<StCompletionItem>();
        }

        int start = cursor;
        while (start > 0 && IsWordCharacter(text[start - 1]))
        {
            start--;
        }

        string prefix = text[start..cursor];
        var items = new List<StCompletionItem>();
        if (start > 0 && text[start - 1] == '.')
        {
            int end = start - 1;
            int begin = end;
            while (begin > 0 && IsWordCharacter(text[begin - 1]))
            {
                begin--;
            }

            string list = text[begin..end];
            if (list.Length > 0)
            {
                foreach (ExternalSymbol symbol in symbols.Where(s => s.Gvl.Length > 0 && string.Equals(s.Gvl, list, StringComparison.OrdinalIgnoreCase)))
                {
                    Add(items, symbol.Name, StCompletionKind.Io, symbol.Type.Name, prefix);
                }
            }

            return items;
        }

        foreach (ExternalSymbol symbol in symbols.Where(s => s.Gvl.Length == 0))
        {
            Add(items, symbol.Name, StCompletionKind.Variable, symbol.Type.Name, prefix);
        }

        foreach (string gvl in symbols.Where(s => s.Gvl.Length > 0).Select(s => s.Gvl).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            Add(items, gvl, StCompletionKind.Io, string.Empty, prefix);
        }

        foreach (string keyword in StLexer.KeywordNames.Order(StringComparer.Ordinal))
        {
            Add(items, keyword, StCompletionKind.Keyword, string.Empty, prefix);
        }

        foreach (string function in StandardFunctions.Names.Order(StringComparer.Ordinal))
        {
            Add(items, function, StCompletionKind.Function, string.Empty, prefix);
        }

        return items;
    }

    /// <summary>
    /// The variables of a declaration text as local symbols (no list name), for the editor of the body. A text that does not parse
    /// completely gives the variables that did.
    /// </summary>
    public static IReadOnlyList<ExternalSymbol> LocalSymbols(string declaration)
    {
        var symbols = new List<ExternalSymbol>();
        foreach (VariableBlock block in StParser.ParseDeclarations(declaration).Value)
        {
            foreach (VariableDeclaration variable in block.Variables)
            {
                IecType type = variable.Type is NamedType named ? IecType.FromName(named.Name) ?? IecType.Unknown : IecType.Unknown;
                symbols.Add(new ExternalSymbol(string.Empty, variable.Name, type, block.IsConstant));
            }
        }

        return symbols;
    }

    private static void Add(List<StCompletionItem> items, string name, StCompletionKind kind, string detail, string prefix)
    {
        if (name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) && !items.Exists(i => i.Text == name && i.Kind == kind))
        {
            items.Add(new StCompletionItem(name, kind, detail));
        }
    }

    private static bool IsWordCharacter(char c) => char.IsLetterOrDigit(c) || c == '_';

    private static int Offset(string text, int line, int column)
    {
        int offset = 0;
        for (int l = 1; l < line; l++)
        {
            int next = text.IndexOf('\n', offset);
            if (next < 0)
            {
                return text.Length;
            }

            offset = next + 1;
        }

        return Math.Min(offset + Math.Max(column - 1, 0), text.Length);
    }

    /// <summary>True when the cursor stands inside a comment or a string (also one that is not closed).</summary>
    private static bool InCommentOrString(string text, int line, int column)
    {
        foreach (StHighlightSpan span in StHighlight.Spans(text))
        {
            bool quoted = span.Kind is StHighlightKind.Comment or StHighlightKind.String
                || (span.Kind == StHighlightKind.Error && Offset(text, span.Line, span.Column) is var at && at < text.Length && text[at] is '\'' or '"');
            if (span.Line == line && quoted && column > span.Column && column <= span.Column + span.Length)
            {
                return true;
            }
        }

        return false;
    }
}

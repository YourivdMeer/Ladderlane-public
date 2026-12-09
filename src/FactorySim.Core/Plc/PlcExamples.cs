using FactorySim.Core.Iec;
using FactorySim.Core.Scenes;

namespace FactorySim.Core.Plc;

/// <summary>
/// Plan 69: the example programs the app brings (<c>plc/voorbeelden/&lt;language&gt;/*.st</c>, one folder per language) and which of them fit a scene. An example fits when every
/// <c>IO.</c> name it uses exists in the scene (case does not matter); <em>Voorbeeld invoegen…</em> offers only those. The names are found
/// with the lexer, so a name in a comment or in a string does not count.
/// </summary>
public static class PlcExamples
{
    /// <summary>The names after <c>IO.</c> in the code of a text, each once (the first spelling), in the order of the text.</summary>
    public static IReadOnlyList<string> IoNames(string text)
    {
        var names = new List<string>();
        IReadOnlyList<Token> tokens = StLexer.Lex(text).Tokens;
        for (int i = 0; i + 2 < tokens.Count; i++)
        {
            if (tokens[i].Kind == TokenKind.Identifier && tokens[i].Upper == "IO" && tokens[i + 1].IsSymbol(".") && tokens[i + 2].Kind == TokenKind.Identifier
                && !names.Contains(tokens[i + 2].Text, StringComparer.OrdinalIgnoreCase))
            {
                names.Add(tokens[i + 2].Text);
            }
        }

        return names;
    }

    /// <summary>The <c>IO.</c> names of the text that the scene does not have.</summary>
    public static IReadOnlyList<string> Missing(string text, IEnumerable<IoVariable> variables)
    {
        var known = new HashSet<string>(
            variables.Where(variable => string.Equals(variable.Gvl, "IO", StringComparison.OrdinalIgnoreCase)).Select(variable => variable.Name),
            StringComparer.OrdinalIgnoreCase);
        return IoNames(text).Where(name => !known.Contains(name)).ToList();
    }

    /// <summary>True when every <c>IO.</c> name of the text exists in the scene.</summary>
    public static bool Fits(string text, IEnumerable<IoVariable> variables) => Missing(text, variables).Count == 0;

    /// <summary>
    /// Which language folder of examples the menu shows: the one of the active language; else English
    /// (<see cref="Localization.Strings.FallbackLanguage"/>); else the first; null when there is none.
    /// </summary>
    public static string? LanguageOf(IEnumerable<string> folders, string active)
    {
        string[] codes = folders.Order(StringComparer.OrdinalIgnoreCase).ToArray();
        return codes.FirstOrDefault(code => string.Equals(code, active, StringComparison.OrdinalIgnoreCase))
            ?? codes.FirstOrDefault(code => string.Equals(code, Localization.Strings.FallbackLanguage, StringComparison.OrdinalIgnoreCase))
            ?? codes.FirstOrDefault();
    }

    /// <summary>The name of an example for the menu: the name of its <c>PROGRAM</c>, or else the name of the file without its extension, with a capital.</summary>
    public static string TitleOf(string fileName, string text)
    {
        IReadOnlyList<Token> tokens = StLexer.Lex(text).Tokens;
        if (tokens.Count > 2 && tokens[0].IsKeyword("PROGRAM") && tokens[1].Kind == TokenKind.Identifier)
        {
            return tokens[1].Text;
        }

        string name = Path.GetFileNameWithoutExtension(fileName);
        return name.Length == 0 ? fileName : char.ToUpperInvariant(name[0]) + name[1..];
    }
}

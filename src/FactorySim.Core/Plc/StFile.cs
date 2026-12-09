using System.Text;
using FactorySim.Core.Iec;

namespace FactorySim.Core.Plc;

/// <summary>What an ST file holds for <c>PLC_PRG</c>: the declaration (the <c>VAR</c> blocks) and the body (the statements), as the two panes of the programming window have them.</summary>
public sealed record StFileContent(string Declaration, string Body);

/// <summary>
/// Plan 69: <c>PLC_PRG</c> as one <c>.st</c> text, in the form of <c>codesys/acceptatie/PLC_PRG.st</c> (<em>Exporteren als ST…</em> and
/// <em>Importeren uit ST…</em>). The export is a header comment that says where it comes from, a marker line, <c>PROGRAM PLC_PRG</c> with
/// the declaration, a second marker line and the body, with Windows line ends and no <c>END_PROGRAM</c>, so the two parts can be pasted into
/// the two windows of a program in CODESYS. The texts are written as they are, not reformatted, so comments and spacing stay.
/// <para>
/// The import takes the text of a program back: the file of this export (split at its marker lines, so every declaration and every body
/// comes back as it went out), a file of another source with a <c>PROGRAM</c> line (the name does not matter, the text goes into <c>PLC_PRG</c>), a file
/// that starts straight with <c>VAR</c>, or a file with only statements. The structure is found with the lexer, never with a text search, so
/// <c>END_VAR</c> in a comment or in a name is not structure. A file with a function, a function block or more than one program, or with a global
/// variable list, is refused, with a reason (<see cref="ReasonKeys"/>) for the app to say in its own language.
/// </para>
/// </summary>
public static class StFile
{
    public const string Extension = ".st";

    /// <summary>The line in front of <c>PROGRAM PLC_PRG</c>, as in the acceptance program.</summary>
    public const string DeclarationMarker = "(* ---------- Declaratie ---------- *)";

    /// <summary>The line in front of the body.</summary>
    public const string BodyMarker = "(* ---------- Programma ---------- *)";

    public const string ReasonEmpty = "stfile.reason.empty";
    public const string ReasonSeveral = "stfile.reason.several";
    public const string ReasonGlobal = "stfile.reason.global";

    /// <summary>The keys of every reason an ST file can be refused; the language files must have a text for each.</summary>
    public static readonly IReadOnlyList<string> ReasonKeys = new[] { ReasonEmpty, ReasonSeveral, ReasonGlobal };

    private static readonly HashSet<string> BlockStarts = new(StringComparer.Ordinal)
    {
        "VAR", "VAR_INPUT", "VAR_OUTPUT", "VAR_IN_OUT", "VAR_TEMP", "VAR_EXTERNAL",
    };

    /// <summary>
    /// The text of <c>PLC_PRG</c> as an ST file. <paramref name="sceneName"/> goes into the header; a name with a comment end in it cannot
    /// close the comment early.
    /// </summary>
    public static string Export(string declaration, string body, string sceneName)
    {
        var text = new StringBuilder();
        text.Append("(* ").Append(PlcProject.MainName).Append(" — gemaakt door ").Append(AppInfo.Name).Append(' ').Append(AppInfo.Version);
        if (!string.IsNullOrWhiteSpace(sceneName))
        {
            text.Append(" uit de scène \"").Append(sceneName.Trim().Replace("*)", "* )")).Append('"');
        }

        text.Append(". Eigen tekst.\n");
        text.Append("   In CODESYS: het declaratiedeel in het bovenste venster van ").Append(PlcProject.MainName)
            .Append(" plakken, het programmadeel in het onderste.\n");
        text.Append("   De variabelen van de scène (GVL IO) komen uit de GVL-export van ").Append(AppInfo.Name).Append(". *)\n\n");
        text.Append(DeclarationMarker).Append('\n');
        text.Append("PROGRAM ").Append(PlcProject.MainName).Append('\n');
        text.Append(LineEnds(declaration)).Append("\n\n");
        text.Append(BodyMarker).Append("\n\n");
        text.Append(LineEnds(body)).Append('\n');
        return text.ToString().Replace("\n", "\r\n", StringComparison.Ordinal);
    }

    /// <summary>The path a user chose for an export: <c>.st</c> is added to a name without an extension; a name with one is left as typed.</summary>
    public static string WithExtension(string path) => Path.GetExtension(path).Length == 0 ? path + Extension : path;

    /// <summary>The export of a POU, by its two texts.</summary>
    public static string Export(PlcPou pou, string sceneName) => Export(pou.Declaration, pou.Body, sceneName);

    /// <summary>
    /// True when <c>PLC_PRG</c> holds more than the empty program of a new scene: a body that is not blank, or a declaration that is not blank
    /// and not the empty <c>VAR … END_VAR</c> of a new program. An import or an example asks before it replaces that.
    /// </summary>
    public static bool HasCode(string declaration, string body) =>
        body.Trim().Length > 0 || (Squeezed(declaration).Length > 0 && Squeezed(declaration) != Squeezed(PlcProject.DefaultDeclaration));

    /// <summary>
    /// Reads an ST text into a declaration and a body. Throws a <see cref="PlcProjectException"/> (key <see cref="ReasonKeys"/>) for a text
    /// that has no program, more than one unit, or a global variable list.
    /// </summary>
    public static StFileContent Import(string text)
    {
        string source = LineEnds(text.TrimStart('﻿'));
        StUnit unit = StParser.ParseUnit(source).Value;
        if (unit.GlobalBlocks.Count > 0)
        {
            throw new PlcProjectException(ReasonGlobal, "The file is a global variable list, not a program.");
        }

        // A function block (plan 76), a function and a data type (plan 77) are units of their own, but a file with one is still refused here: reading more than one unit is for plan 81.
        PouNode? other = unit.Pous.FirstOrDefault(pou => pou is not Pou);
        if (other is not null || unit.Pous.Count > 1)
        {
            string what = other switch
            {
                UnsupportedPou unsupported => unsupported.Construct + (unsupported.Name.Length > 0 ? " " + unsupported.Name : string.Empty),
                FunctionBlockPou block => "FUNCTION_BLOCK " + block.Name,
                FunctionPou function => "FUNCTION " + function.Name,
                TypePou types => types.Name.Length > 0 ? "TYPE " + types.Name : "TYPE",
                _ => "PROGRAM " + unit.Pous[1].Name,
            };
            throw new PlcProjectException(ReasonSeveral, $"The file has more than one unit ({what}); only one PROGRAM can go into {PlcProject.MainName}.", new object?[] { what });
        }

        if (unit.Pous.Count == 0)
        {
            throw new PlcProjectException(ReasonEmpty, "The file has no program.");
        }

        IReadOnlyList<Token> tokens = StLexer.Lex(source).Tokens;
        List<int> lineStarts = LineStartsOf(source);

        // Behind PROGRAM <name>: what comes before it is the header of the file and is not taken over.
        int index = 0;
        int afterHeader = 0;
        if (tokens[0].IsKeyword("PROGRAM"))
        {
            index = tokens.Count > 1 && tokens[1].Kind == TokenKind.Identifier ? 2 : 1;
            afterHeader = AfterLine(source, EndOf(tokens[index - 1], lineStarts, source.Length));
        }

        (int Start, int End)? marker = FindBodyMarker(source, afterHeader);
        string declaration;
        string body;
        if (marker is { } found)
        {
            // The form of the export: the declaration lies between the PROGRAM line and the blank line in front of the marker.
            declaration = source[afterHeader..found.Start];
            declaration = declaration.EndsWith("\n\n", StringComparison.Ordinal) ? declaration[..^2] : declaration.EndsWith('\n') ? declaration[..^1] : declaration;
            body = source[found.End..];
            body = body.StartsWith('\n') ? body[1..] : body;
            body = WithoutEndProgram(body, source.Length - body.Length, tokens, lineStarts, source.Length);
            body = body.EndsWith('\n') ? body[..^1] : body;
        }
        else
        {
            int declarationEnd = -1;
            while (index < tokens.Count && tokens[index].Kind == TokenKind.Keyword && BlockStarts.Contains(tokens[index].Upper))
            {
                int close = IndexOfEndVar(tokens, index + 1);
                if (close < 0)
                {
                    declarationEnd = source.Length;
                    index = tokens.Count - 1;
                    break;
                }

                declarationEnd = EndOf(tokens[close], lineStarts, source.Length);
                index = close + 1;
            }

            if (declarationEnd < 0)
            {
                declaration = PlcProject.DefaultDeclaration;
                body = source[afterHeader..];
            }
            else
            {
                declaration = TrimBlankLines(source[afterHeader..declarationEnd]);
                body = source[AfterLine(source, declarationEnd)..];
            }

            body = WithoutEndProgram(body, source.Length - body.Length, tokens, lineStarts, source.Length);
            body = TrimBlankLines(body);
        }

        return new StFileContent(declaration, body);
    }

    // ---------------------------------------------------------------- pieces

    private static string LineEnds(string text) => text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');

    private static string Squeezed(string text) => new(text.Where(c => !char.IsWhiteSpace(c)).ToArray());

    private static string TrimBlankLines(string text)
    {
        string[] lines = text.Split('\n');
        int first = 0;
        while (first < lines.Length && lines[first].Trim().Length == 0)
        {
            first++;
        }

        return string.Join('\n', lines.Skip(first)).TrimEnd();
    }

    private static int IndexOfEndVar(IReadOnlyList<Token> tokens, int from)
    {
        for (int i = from; i < tokens.Count; i++)
        {
            if (tokens[i].IsKeyword("END_VAR"))
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>The offset after the line that ends at <paramref name="offset"/>, when nothing but blanks follow it on that line; else the offset itself.</summary>
    private static int AfterLine(string source, int offset)
    {
        int i = offset;
        while (i < source.Length && source[i] is ' ' or '\t')
        {
            i++;
        }

        return i >= source.Length ? source.Length : source[i] == '\n' ? i + 1 : offset;
    }

    /// <summary>The line of the marker in front of the body, from <paramref name="from"/> on: its start and the offset after its line end.</summary>
    private static (int Start, int End)? FindBodyMarker(string source, int from)
    {
        int start = from;
        while (start < source.Length)
        {
            int end = source.IndexOf('\n', start);
            int next = end < 0 ? source.Length : end + 1;
            string line = source[start..(end < 0 ? source.Length : end)].Trim();
            if (string.Equals(line, BodyMarker, StringComparison.OrdinalIgnoreCase))
            {
                return (start, next);
            }

            start = next;
        }

        return null;
    }

    /// <summary>
    /// The body without a closing <c>END_PROGRAM</c> (and its <c>;</c>) when that ends the text. <paramref name="bodyStart"/> is where the body
    /// begins in the source, so the tokens of the end can be found.
    /// </summary>
    private static string WithoutEndProgram(string body, int bodyStart, IReadOnlyList<Token> tokens, List<int> lineStarts, int length)
    {
        int last = tokens.Count - 2;                       // the last token before the end of the file
        if (last >= 0 && tokens[last].IsSymbol(";"))
        {
            last--;
        }

        if (last < 0 || !tokens[last].IsKeyword("END_PROGRAM"))
        {
            return body;
        }

        int at = OffsetOf(tokens[last], lineStarts, length);
        return at >= bodyStart ? body[..(at - bodyStart)] : body;
    }

    private static List<int> LineStartsOf(string source)
    {
        var starts = new List<int> { 0 };
        for (int i = 0; i < source.Length; i++)
        {
            if (source[i] == '\n')
            {
                starts.Add(i + 1);
            }
        }

        return starts;
    }

    private static int OffsetOf(Token token, List<int> lineStarts, int length)
    {
        int line = Math.Clamp(token.Origin.Line - 1, 0, lineStarts.Count - 1);
        return Math.Min(lineStarts[line] + token.Origin.Column - 1, length);
    }

    private static int EndOf(Token token, List<int> lineStarts, int length) =>
        Math.Min(OffsetOf(token, lineStarts, length) + token.Origin.Length, length);
}

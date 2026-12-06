using FactorySim.Core.Iec;
using FactorySim.Core.Scenes;

namespace FactorySim.Core.Plc;

/// <summary>
/// Plan 65: what a change of the scene means for the program. <see cref="Build"/> compares the I/O the program was last loaded against
/// with the I/O of now (<see cref="IoVariables.Diff"/>) and adds, for every variable that is gone, the lines where the program uses it.
/// <see cref="ReplaceInBody"/> and <see cref="ReplaceInDeclaration"/> carry a rename into the text. Both the qualified name
/// (<c>IO.iStart</c>) and the bare name (<c>iStart</c>) count, because the binder resolves a bare name to the I/O variable when no local
/// variable has that name; a bare name is left alone when the declaration of the POU declares it.
/// </summary>
public static class IoChanges
{
    /// <summary>
    /// The changes of <paramref name="now"/> against <paramref name="loaded"/>. Without a loaded I/O (nothing was loaded yet) nothing is marked.
    /// </summary>
    public static IoChangeSet Build(PlcProject project, IReadOnlyList<IoVariable>? loaded, IReadOnlyList<IoVariable> now)
    {
        if (loaded is null)
        {
            return IoChangeSet.Empty;
        }

        IoDiff diff = IoVariables.Diff(loaded, now);
        var marks = new Dictionary<IoVariable, IoMarks>(ReferenceEqualityComparer.Instance);
        foreach (IoVariable added in diff.Added)
        {
            marks[added] = new IoMarks(true, null, null);
        }

        var renamedUses = new Dictionary<IoVariable, IReadOnlyList<IoUse>>(ReferenceEqualityComparer.Instance);
        foreach ((IoVariable old, IoVariable renamed) in diff.Renamed)
        {
            marks[renamed] = (marks.GetValueOrDefault(renamed) ?? IoMarks.None) with { RenamedFrom = old };
            renamedUses[renamed] = UsesOf(project, old);
        }

        foreach ((IoVariable old, IoVariable changed) in diff.TypeChanged)
        {
            marks[changed] = (marks.GetValueOrDefault(changed) ?? IoMarks.None) with { TypeFrom = old };
        }

        var gone = diff.Removed.Select(variable => new IoGone(variable, UsesOf(project, variable))).ToList();
        return new IoChangeSet(diff, gone, marks, renamedUses);
    }

    /// <summary>
    /// The places in the program where a variable is used, in the order of the POUs (declaration, then body, each by line). A name in a
    /// comment or a string does not count; the bare name counts unless the declaration of that POU declares a variable of that name.
    /// </summary>
    public static IReadOnlyList<IoUse> UsesOf(PlcProject project, IoVariable variable)
    {
        var uses = new List<IoUse>();
        foreach (PlcPou pou in project.Pous)
        {
            foreach (int line in StRename.Lines(pou.Declaration, variable.FullName))
            {
                uses.Add(new IoUse(pou.Name, IecPart.Declaration, line));
            }

            IEnumerable<int> lines = StRename.Lines(pou.Body, variable.FullName);
            if (!Declares(pou.Declaration, variable.Name))
            {
                lines = lines.Concat(StRename.Lines(pou.Body, variable.Name));
            }

            foreach (int line in lines.Distinct().Order())
            {
                uses.Add(new IoUse(pou.Name, IecPart.Body, line));
            }
        }

        return uses;
    }

    /// <summary>
    /// The text of a body with every renamed variable replaced by its new name. All names are replaced at once: two variables that swap
    /// names do not run into each other. <paramref name="declaration"/> is the declaration of the same POU: a bare name that it declares
    /// is a local variable and stays.
    /// </summary>
    public static string ReplaceInBody(string body, string declaration, IReadOnlyList<(IoVariable Old, IoVariable New)> renames) =>
        Replace(body, renames, bare: name => !Declares(declaration, name));

    /// <summary>The text of a declaration with the qualified names replaced (a declaration only declares local variables, so a bare name stays).</summary>
    public static string ReplaceInDeclaration(string declaration, IReadOnlyList<(IoVariable Old, IoVariable New)> renames) =>
        Replace(declaration, renames, bare: _ => false);

    private static string Replace(string text, IReadOnlyList<(IoVariable Old, IoVariable New)> renames, Func<string, bool> bare)
    {
        // Two steps through a name that nobody uses, so that a swap (A becomes B and B becomes A) comes out right.
        string result = text;
        for (int i = 0; i < renames.Count; i++)
        {
            string middle = Middle(i);
            result = StRename.Apply(result, renames[i].Old.FullName, "IO." + middle);
            if (bare(renames[i].Old.Name))
            {
                result = StRename.Apply(result, renames[i].Old.Name, middle);
            }
        }

        for (int i = 0; i < renames.Count; i++)
        {
            string middle = Middle(i);
            result = StRename.Apply(result, "IO." + middle, renames[i].New.FullName);
            result = StRename.Apply(result, middle, renames[i].New.Name);
        }

        return result;
    }

    private static string Middle(int index) => "zzIoRename" + index + "zz";

    /// <summary>True when a declaration declares a variable with this name (not case-sensitive): the name is then local, not the I/O variable.</summary>
    private static bool Declares(string declaration, string name) =>
        StLexer.Lex(declaration).Tokens.Any(token => token.Kind == TokenKind.Identifier && string.Equals(token.Text, name, StringComparison.OrdinalIgnoreCase));
}

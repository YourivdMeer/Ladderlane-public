namespace FactorySim.Core.Plc;

/// <summary>
/// Plan 62: the program of the built-in PLC, in memory. A new project has an empty <c>PLC_PRG</c>. Saving it in a file
/// next to the scene comes later.
/// </summary>
public sealed class PlcProject
{
    public const string MainName = "PLC_PRG";

    /// <summary>The declaration of the empty <c>PLC_PRG</c> of a new project.</summary>
    public const string DefaultDeclaration = "VAR\n\nEND_VAR";

    /// <summary>Plan 78: the name of the list of global variables that a project has by default (see <see cref="EnsureDefaultGlobalList"/>).</summary>
    public const string DefaultGlobalName = "Globaal";

    /// <summary>Plan 78: the declaration of an empty list of global variables.</summary>
    public const string DefaultGlobalDeclaration = "VAR_GLOBAL\n\nEND_VAR";

    private readonly List<PlcPou> _pous = new();

    public PlcProject()
    {
        Add(new PlcPou(MainName, PlcPouKind.Program, PlcLanguage.St, DefaultDeclaration, string.Empty));
    }

    /// <summary>
    /// Plan 68: a project made from POUs that were read from a file. <c>PLC_PRG</c> goes first, the other POUs keep their order; the
    /// project is not marked as changed. Throws <see cref="ArgumentException"/> without a <c>PLC_PRG</c> or with a name twice.
    /// </summary>
    public static PlcProject FromPous(IEnumerable<PlcPou> pous, IReadOnlyList<Scenes.IoVariable>? loadedIo)
    {
        PlcPou[] all = pous.ToArray();
        PlcPou? main = all.FirstOrDefault(pou => pou.Name == MainName);
        if (main is null)
        {
            throw new ArgumentException($"A program needs a POU named {MainName}.", nameof(pous));
        }

        if (all.Select(pou => pou.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count() != all.Length)
        {
            throw new ArgumentException("A POU name occurs more than once.", nameof(pous));
        }

        var project = new PlcProject();
        project._pous.Clear();
        project.Add(main);
        foreach (PlcPou pou in all.Where(pou => !ReferenceEquals(pou, main)))
        {
            project.Add(pou);
        }

        project.LoadedIo = loadedIo;
        return project;
    }

    /// <summary>
    /// Plan 68: true when there is something to keep in a file next to the scene: a text that is not the empty <c>PLC_PRG</c>, another
    /// POU, or the I/O of a <em>Laden</em>. A scene for which no program was ever made gets no program file.
    /// </summary>
    public bool HasProgram =>
        LoadedIo is not null || _pous.Count(pou => !IsEmptyDefaultGlobalList(pou)) != 1 || Main.Declaration != DefaultDeclaration || Main.Body.Length != 0;

    /// <summary>
    /// Plan 78: true for the default list of global variables as long as nothing is declared in it. Such a list is a convenience of the window, not part
    /// of the program: it does not make a program (<see cref="HasProgram"/>) and is not written to the file, so a project without variables of its own
    /// is written exactly as before the lists existed.
    /// </summary>
    public static bool IsEmptyDefaultGlobalList(PlcPou pou) =>
        pou.Kind == PlcPouKind.GlobalList
        && pou.Name.Equals(DefaultGlobalName, StringComparison.OrdinalIgnoreCase)
        && pou.Declaration.Replace("\r", string.Empty, StringComparison.Ordinal).Trim() is "" or "VAR_GLOBAL\n\nEND_VAR" or "VAR_GLOBAL\nEND_VAR";

    /// <summary>
    /// Plan 78: a project has one list of global variables by default, called <see cref="DefaultGlobalName"/>. A new project does not hold it yet (so a
    /// new scene has no program of its own to keep): the window asks for it with this call when the user wants to declare a global variable. Returns the
    /// first list of the project when there is one, the list it made when the name is free, and null when the name is taken by something that is not a list.
    /// </summary>
    public PlcPou? EnsureDefaultGlobalList()
    {
        PlcPou? existing = _pous.FirstOrDefault(pou => pou.Kind == PlcPouKind.GlobalList);
        if (existing is not null)
        {
            return existing;
        }

        if (_pous.Any(pou => pou.Name.Equals(DefaultGlobalName, StringComparison.OrdinalIgnoreCase)))
        {
            return null;
        }

        var list = new PlcPou(DefaultGlobalName, PlcPouKind.GlobalList, PlcLanguage.St, DefaultGlobalDeclaration, string.Empty);
        Add(list);
        return list;
    }

    /// <summary>Raised when the text of a POU changed.</summary>
    public event Action? Changed;

    public IReadOnlyList<PlcPou> Pous => _pous;

    /// <summary>The main program, <c>PLC_PRG</c>.</summary>
    public PlcPou Main => _pous[0];

    /// <summary>True when a text changed since the project was made or last marked saved.</summary>
    public bool IsChanged { get; private set; }

    public void MarkSaved() => IsChanged = false;

    /// <summary>
    /// Plan 65: the I/O variables of the scene as they were at the last successful <em>Laden</em>, or null before the first one. The
    /// programming window compares them with the I/O of now (<see cref="Scenes.IoVariables.Diff"/>) to show what the scene changed.
    /// A rebind after a scene change does not touch it.
    /// </summary>
    public IReadOnlyList<Scenes.IoVariable>? LoadedIo { get; set; }

    /// <summary>A copy with the same texts and the same loaded I/O; it is not marked as changed.</summary>
    public PlcProject Clone()
    {
        var copy = new PlcProject();
        copy._pous.Clear();
        foreach (PlcPou pou in _pous)
        {
            copy.Add(new PlcPou(pou.Name, pou.Kind, pou.Language, pou.Declaration, pou.Body, pou.ReturnType));
        }

        copy.LoadedIo = LoadedIo;
        copy.IsChanged = false;
        return copy;
    }

    private void Add(PlcPou pou)
    {
        pou.Touched = () =>
        {
            IsChanged = true;
            Changed?.Invoke();
        };
        _pous.Add(pou);
    }
}

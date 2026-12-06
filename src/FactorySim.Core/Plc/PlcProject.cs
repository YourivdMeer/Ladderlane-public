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
    public bool HasProgram => LoadedIo is not null || _pous.Count != 1 || Main.Declaration != DefaultDeclaration || Main.Body.Length != 0;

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
            copy.Add(new PlcPou(pou.Name, pou.Kind, pou.Language, pou.Declaration, pou.Body));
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

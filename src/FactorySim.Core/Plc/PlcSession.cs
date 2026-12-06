using FactorySim.Core.Iec;
using FactorySim.Core.Scenes;
using FactorySim.Core.Tags;

namespace FactorySim.Core.Plc;

/// <summary>The state of the built-in PLC as the programming window shows it.</summary>
public enum PlcRunState
{
    /// <summary>No program runs: nothing was loaded, it was stopped, or the scene changed.</summary>
    Stop,

    /// <summary>The program is scanned once per simulation tick.</summary>
    Run,

    /// <summary>The program stopped itself (a division by zero, the watchdog); loading it again starts it.</summary>
    Fault,
}

/// <summary>What <see cref="PlcSession.Load"/> did: the messages, and whether the program now runs.</summary>
public sealed record PlcLoadResult(IReadOnlyList<IecDiagnostic> Diagnostics, bool Loaded);

/// <summary>
/// Plan 64: the loop of the programming window, without Godot. <see cref="Load"/> compiles the program with the check of
/// <em>Controleren</em> and, when it has no errors, makes a new link with a cold start; a program with errors changes nothing.
/// <see cref="Stop"/> ends the scans and switches the outputs off. The state is not stored but derived from the link that the app
/// has now (<see cref="StateOf"/>): a reset, a scene change or another connection change it without telling this class.
/// "Changed, not loaded yet" compares the texts with those of the last load, so typing a change back undoes it.
/// </summary>
public sealed class PlcSession
{
    private string? _loaded;
    private PlcProject? _snapshot;

    public PlcSession(PlcProject project)
    {
        Project = project;
    }

    /// <summary>The program that is edited.</summary>
    public PlcProject Project { get; private set; }

    /// <summary>The link made by the last successful <see cref="Load"/> and not stopped since, or null.</summary>
    public EmbeddedPlcLink? Link { get; private set; }

    /// <summary>A copy of the program as it was loaded (not what was typed since), or null when nothing is loaded.</summary>
    public PlcProject? Loaded => _snapshot;

    /// <summary>True when a program was loaded and the texts are no longer the ones that were loaded.</summary>
    public bool IsChangedSinceLoad => _loaded is not null && Signature(Project) != _loaded;

    /// <summary>Shows another program (a new scene, another scene): what was loaded is forgotten.</summary>
    public void Bind(PlcProject project)
    {
        Project = project;
        Link = null;
        _loaded = null;
        _snapshot = null;
    }

    /// <summary>
    /// The state of the PLC, given the link that the app has now: STOP unless it is our own link and it is connected; FOUT when the
    /// program stopped itself.
    /// </summary>
    public PlcRunState StateOf(IPlcLink? current)
    {
        if (Link is null || !ReferenceEquals(current, Link) || Link.Status != LinkStatus.Connected)
        {
            return PlcRunState.Stop;
        }

        return Link.Program.IsFaulted ? PlcRunState.Fault : PlcRunState.Run;
    }

    /// <summary>
    /// Compiles and, without errors, starts the program: a new link on <paramref name="store"/> with every variable on its start value.
    /// <paramref name="ioDiagnostics"/> are the messages about the I/O variables; an error there also stops the load. With errors,
    /// nothing changes and the old program keeps running. The caller connects <see cref="Link"/> to the simulation.
    /// </summary>
    public PlcLoadResult Load(
        IReadOnlyList<ExternalSymbol> externals,
        IReadOnlyList<IecDiagnostic> ioDiagnostics,
        IReadOnlyList<IoVariable> variables,
        TagStore store)
    {
        var all = new List<IecDiagnostic>(ioDiagnostics);
        PlcCompileResult compiled = PlcCheck.Compile(Project, externals);
        all.AddRange(compiled.Diagnostics);
        if (compiled.Program is null || all.Any(d => d.Severity == IecSeverity.Error))
        {
            return new PlcLoadResult(all, false);
        }

        Link?.Dispose();
        var link = new EmbeddedPlcLink(compiled.Program, new IoProcessImage(store, variables, compiled.Program.Slots));
        link.Start();
        Link = link;
        _loaded = Signature(Project);
        _snapshot = Project.Clone();
        Project.LoadedIo = variables;
        return new PlcLoadResult(all, true);
    }

    /// <summary>
    /// Plan 65: the scene changed and has new tags. Compiles the program that was <em>loaded</em> (not what was typed since) against the
    /// new I/O. Without errors the PLC stays in RUN: a new link on the new store, with a cold start. With errors it goes to STOP and the
    /// messages say what is wrong, for example a variable that is gone. Without a loaded program that runs, nothing happens.
    /// </summary>
    public PlcLoadResult Rebind(
        IReadOnlyList<ExternalSymbol> externals,
        IReadOnlyList<IecDiagnostic> ioDiagnostics,
        IReadOnlyList<IoVariable> variables,
        TagStore store)
    {
        if (Link is null || _snapshot is null)
        {
            return new PlcLoadResult(Array.Empty<IecDiagnostic>(), false);
        }

        var all = new List<IecDiagnostic>(ioDiagnostics);
        PlcCompileResult compiled = PlcCheck.Compile(_snapshot, externals);
        all.AddRange(compiled.Diagnostics);
        Link.Dispose();
        if (compiled.Program is null || all.Any(d => d.Severity == IecSeverity.Error))
        {
            Link = null;
            return new PlcLoadResult(all, false);
        }

        var link = new EmbeddedPlcLink(compiled.Program, new IoProcessImage(store, variables, compiled.Program.Slots));
        link.Start();
        Link = link;
        return new PlcLoadResult(all, true);
    }

    /// <summary>The PLC goes to STOP: no more scans, and every output off, as with a PLC in STOP. The simulation is not touched.</summary>
    public void Stop(TagStore store)
    {
        Link?.Dispose();
        Link = null;
        store.ApplyActuators(new bool[store.ActuatorNames.Count]);
        store.ApplyActuatorNumbers(new int[store.AnalogActuatorNames.Count]);
        store.LatchActuators();
    }

    private static string Signature(PlcProject project) =>
        string.Join("\u0001", project.Pous.Select(p => p.Name + "\u0002" + p.Declaration + "\u0002" + p.Body));
}

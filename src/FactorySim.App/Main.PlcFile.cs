using System;
using FactorySim.Core.Plc;
using Godot;
using static FactorySim.App.Tr;

namespace FactorySim.App;

/// <summary>
/// Plan 68: the program of the built-in PLC in a file next to the scene. <c>&lt;name&gt;.fsscene.json</c> has <c>&lt;name&gt;.fsplc.json</c>
/// (<see cref="PlcProjectFile"/>); opening a scene loads it, saving a scene writes it, and the scene file never changes because of it.
/// </summary>
public partial class Main
{
    /// <summary>
    /// What was wrong with the program file of the scene that was opened last, in the language of the UI; empty when it was fine or
    /// not there. The scene opens anyway, with an empty <c>PLC_PRG</c>.
    /// </summary>
    public string PlcFileNotice { get; private set; } = string.Empty;

    /// <summary>True when the last <see cref="SaveSceneFile"/> also wrote a program file.</summary>
    public bool LastSaveWroteProgram { get; private set; }

    /// <summary>
    /// Makes this program the one of the scene: first the same as a new, empty one (<see cref="ResetPlcProject"/>), then the given project
    /// in the session and the programming window. Opening a scene and restoring an automatic copy come through here.
    /// </summary>
    public void InstallPlcProject(PlcProject project)
    {
        ResetPlcProject();
        _plcProject = project;
        _plcSession.Bind(project);
        _plcWindow?.Workbench.Bind(project);
    }

    /// <summary>
    /// A scene was opened from this path: its program is the file with the same name, or an empty <c>PLC_PRG</c> when there is none. A
    /// file that cannot be read is reported in <see cref="PlcFileNotice"/> and the program starts empty; a program of the scene before
    /// is never kept.
    /// </summary>
    private void LoadPlcProject(string scenePath)
    {
        PlcFileNotice = string.Empty;
        string file = PlcProjectFile.PathFor(scenePath);
        if (!FileAccess.FileExists(file))
        {
            ResetPlcProject();
            return;
        }

        try
        {
            InstallPlcProject(PlcProjectFile.FromJson(FileAccess.GetFileAsString(file)));
        }
        catch (PlcProjectException e)
        {
            ResetPlcProject();
            PlcFileNotice = T("plcfile.broken", System.IO.Path.GetFileName(file), PlcReason(e));
        }
    }

    /// <summary>Why a program file cannot be read, in the language of the UI.</summary>
    public static string PlcReason(PlcProjectException problem) => T(problem.Key, problem.Args);

    /// <summary>What the program file next to the scene at this path (res://, user:// or a file system path) is: missing, valid or broken.</summary>
    public PlcFileCheck PlcFileAt(string scenePath)
    {
        string file = PlcProjectFile.PathFor(scenePath);
        if (!FileAccess.FileExists(file))
        {
            return new PlcFileCheck(PlcFileStatus.Missing, null);
        }

        return PlcProjectFile.Inspect(FileAccess.GetFileAsString(file));
    }

    /// <summary>
    /// <em>Opslaan</em> from the programming window (the menu <em>Project</em> and Ctrl+S): the same as <em>Opslaan</em> in the main window,
    /// so the scene and the program are saved together. Returns an error text, or null.
    /// </summary>
    public string? SaveFromPlcWindow() => _editor.SaveTo(_editor.DefaultSavePath());
}

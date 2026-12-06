using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using FactorySim.Core.Plc;
using FactorySim.Core.Scenes;
using Godot;

namespace FactorySim.App;

/// <summary>
/// Plan 16: automatic copies of the scene while designing. Every two minutes of real time
/// (<see cref="Time.GetTicksMsec"/>, not the scaled delta) and on leaving design mode, when the scene
/// differs from the last save or copy, a copy goes to <c>user://autosave</c>. The newest three per scene
/// stay; a normal save removes them. On opening a scene a newer copy is offered for restore.
/// Self-tests switch this off; the editor self-test switches it on with a folder of its own.
/// Plan 68: the program of the scene counts too. A change in the program alone (also while simulating, when only the programming
/// window is open) makes a copy; a copy of the scene is then written together with a copy of the program, with the same name and
/// time but the extension <c>.fsplc.json</c>. Restoring puts both back; saving removes both.
/// </summary>
public partial class SceneEditor
{
    /// <summary>Where the app keeps its automatic copies.</summary>
    public const string DefaultAutosaveFolder = "user://autosave";

    private string _savedJson = string.Empty;
    private string? _savedProgramJson;
    private ulong _lastSaveMs;
    private ConfirmationDialog _autosaveDialog = null!;
    private string? _offeredCopy;

    /// <summary>The folder for automatic copies (user://, or a file system path); null switches automatic saving off.</summary>
    public string? AutosaveFolder { get; set; }

    /// <summary>The scene file the copies are named after: the file it came from, or where Opslaan would write it.</summary>
    public string AutosaveScenePath => _main.CurrentScenePath ?? DefaultSavePath();

    /// <summary>True when the scene or its program differs from the last save, load or copy.</summary>
    public bool ChangedSinceSave => AutosavePolicy.IsChanged(_main.Scene.ToJson(), _savedJson, ProgramJson(), _savedProgramJson);

    /// <summary>True when the program differs from the last save, load or copy.</summary>
    public bool ProgramChangedSinceSave => ProgramJson() != _savedProgramJson;

    /// <summary>
    /// The program as it would be saved, or null while there is none to save: the same rule as <see cref="PlcProjectFile.SaveWithScene"/>
    /// (there is a program, or a program file is there that an empty program would replace).
    /// </summary>
    private string? ProgramJson() =>
        _main.PlcProject.HasProgram || Godot.FileAccess.FileExists(PlcProjectFile.PathFor(AutosaveScenePath))
            ? PlcProjectFile.ToJson(_main.PlcProject)
            : null;

    /// <summary>The copies of the current scene in the folder, newest first (full paths).</summary>
    public IReadOnlyList<string> AutosaveCopies()
    {
        string? folder = AutosaveFolderPath();
        return folder is null
            ? Array.Empty<string>()
            : AutosavePolicy.CopiesOf(ListFolder(folder), AutosavePolicy.Key(AutosaveScenePath))
                .Select(c => Path.Combine(folder, c.FileName)).ToList();
    }

    /// <summary>
    /// Writes a copy now when the scene changed. <paramref name="at"/> fixes the time in the name (the
    /// self-test); without it the copy gets the current time. Returns the full path, or null when
    /// nothing was written.
    /// </summary>
    public string? AutosaveNow(DateTime? at = null)
    {
        string? folder = AutosaveFolderPath();
        if (folder is null)
        {
            return null;
        }

        _lastSaveMs = Time.GetTicksMsec();
        string json = _main.Scene.ToJson();
        string? programJson = ProgramJson();
        if (!AutosavePolicy.IsChanged(json, _savedJson, programJson, _savedProgramJson))
        {
            return null;
        }

        string scenePath = AutosaveScenePath;
        DateTime time = at ?? DateTime.Now;
        string target = Path.Combine(folder, AutosavePolicy.FileName(scenePath, time));
        while (at is null && File.Exists(target))
        {
            time = time.AddSeconds(1);          // two copies within one second: keep both
            target = Path.Combine(folder, AutosavePolicy.FileName(scenePath, time));
        }

        try
        {
            Directory.CreateDirectory(folder);
            // Write next to it and rename, so a crash while writing leaves no half copy.
            string temporary = target + ".tmp";
            File.WriteAllText(temporary, json);
            File.Move(temporary, target, overwrite: true);
            if (programJson is not null)
            {
                string programTarget = Path.Combine(folder, AutosavePolicy.PlcCopyOf(target));
                File.WriteAllText(programTarget + ".tmp", programJson);
                File.Move(programTarget + ".tmp", programTarget, overwrite: true);
            }

            string key = AutosavePolicy.Key(scenePath);
            IReadOnlyList<string> files = ListFolder(folder).ToList();
            foreach (string old in AutosavePolicy.PlcToDelete(files, key).Concat(AutosavePolicy.ToDelete(files, key)))
            {
                File.Delete(Path.Combine(folder, old));
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            ShowStatus(T("autosave.failed", e.Message), isError: true);
            return null;
        }

        _savedJson = json;
        _savedProgramJson = programJson;
        ShowStatus(T("autosave.saved", time.ToString("HH:mm", CultureInfo.InvariantCulture)));
        return target;
    }

    /// <summary>The newest copy of the scene at this path that is newer than the file itself, or null.</summary>
    public string? AutosaveToRestore(string scenePath)
    {
        string? folder = AutosaveFolderPath();
        if (folder is null)
        {
            return null;
        }

        ulong modified = Godot.FileAccess.FileExists(scenePath) ? Godot.FileAccess.GetModifiedTime(scenePath) : 0;
        DateTime fileTime = modified == 0
            ? DateTime.MinValue
            : DateTimeOffset.FromUnixTimeSeconds((long)modified).LocalDateTime;
        string[] files = ListFolder(folder).ToArray();
        AutosaveCopy? copy = AutosavePolicy.NewestNewerThan(files, AutosavePolicy.Key(scenePath), fileTime);
        if (copy is null && ScenePaths.Legacy(scenePath) is { } legacy)
        {
            copy = AutosavePolicy.NewestNewerThan(files, AutosavePolicy.Key(legacy), fileTime);     // plan 22: a copy from before the rename
        }

        return copy is null ? null : Path.Combine(folder, copy.FileName);
    }

    /// <summary>
    /// Makes the copy the current scene. The scene keeps its own file (so the next Opslaan writes to the
    /// own folder as usual) and the copy stays until then. Returns an error text, or null.
    /// </summary>
    public string? RestoreAutosave(string copyPath)
    {
        Scene scene;
        try
        {
            scene = Scene.FromJson(File.ReadAllText(copyPath));
        }
        catch (Exception e) when (e is SceneException or IOException or UnauthorizedAccessException)
        {
            ShowStatus(T("autosave.restore.failed", e.Message), isError: true);
            return e.Message;
        }

        Select(null);
        string? error = _main.ApplyScene(scene);
        if (error is not null)
        {
            ShowStatus(T("autosave.restore.failed2", error), isError: true);
            return error;
        }

        _history.Clear();
        UpdateHistoryButtons();
        _sceneName.Text = _main.Scene.Name;
        AutosaveCopy? copy = AutosavePolicy.Parse(copyPath);
        string? programError = RestoreProgramCopy(copyPath, copy);
        MarkSaved();
        string restored = T("autosave.restored", copy is null ? string.Empty : $" ({Stamp(copy.Time)})");
        ShowStatus(programError is null ? restored : restored + " " + programError, isError: programError is not null);
        return null;
    }

    /// <summary>
    /// Plan 68: puts the program copy that was written with this scene copy back. Without one the program stays as it was loaded
    /// with the scene. Returns a text for the status line when the copy could not be read, or null.
    /// </summary>
    private string? RestoreProgramCopy(string sceneCopyPath, AutosaveCopy? copy)
    {
        string? folder = Path.GetDirectoryName(sceneCopyPath);
        if (copy is null || folder is null || AutosavePolicy.PlcCopyFor(ListFolder(folder), copy) is not { } programCopy)
        {
            return null;
        }

        try
        {
            _main.InstallPlcProject(PlcProjectFile.FromJson(File.ReadAllText(Path.Combine(folder, programCopy))));
            return null;
        }
        catch (PlcProjectException e)
        {
            return T("plcfile.restore.failed", Main.PlcReason(e));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return T("plcfile.restore.failed", e.Message);
        }
    }

    /// <summary>Removes all copies of the scenes at these paths.</summary>
    private void ClearAutosaves(params string[] scenePaths)
    {
        string? folder = AutosaveFolderPath();
        if (folder is null)
        {
            return;
        }

        foreach (string key in scenePaths.Select(AutosavePolicy.Key).Distinct())
        {
            IReadOnlyList<string> files = ListFolder(folder).ToList();
            foreach (string old in AutosavePolicy.ToDelete(files, key, keep: 0).Concat(AutosavePolicy.PlcToDelete(files, key, keep: 0)))
            {
                try
                {
                    File.Delete(Path.Combine(folder, old));
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                {
                    GD.PushWarning($"Cannot delete {old}: {e.Message}");
                }
            }
        }
    }

    /// <summary>The scene as it is now counts as saved: no copy until it changes.</summary>
    private void MarkSaved()
    {
        _savedJson = _main.Scene.ToJson();
        _savedProgramJson = ProgramJson();
        _lastSaveMs = Time.GetTicksMsec();
    }

    private void BuildAutosave()
    {
        AutosaveFolder = _main.SelfTestRun ? null : DefaultAutosaveFolder;
        _autosaveDialog = new ConfirmationDialog
        {
            Title = T("autosave.title"),
            OkButtonText = T("autosave.restore"),
            CancelButtonText = T("autosave.notnow"),
        };
        _autosaveDialog.Confirmed += () =>
        {
            if (_offeredCopy is not null)
            {
                RestoreAutosave(_offeredCopy);
            }

            _offeredCopy = null;
        };
        _autosaveDialog.Canceled += () => _offeredCopy = null;
        AddChild(_autosaveDialog);
        MarkSaved();
        Callable.From(OfferAutosave).CallDeferred();      // the scene of the start
    }

    /// <summary>Asks whether to restore a newer copy of the current scene. Never in a self-test.</summary>
    private void OfferAutosave()
    {
        if (_main.SelfTestRun || _main.CurrentScenePath is not { } path)
        {
            return;
        }

        string? copy = AutosaveToRestore(path);
        if (copy is null)
        {
            return;
        }

        _offeredCopy = copy;
        AutosaveCopy? parsed = AutosavePolicy.Parse(copy);
        _autosaveDialog.DialogText = T("autosave.ask", (parsed is null ? T("autosave.unknown") : Stamp(parsed.Time)));
        _autosaveDialog.PopupCentered();
    }

    /// <summary>Every frame: after two minutes of real time, write a copy if the scene changed (while designing) or the program changed.</summary>
    private void PollAutosave()
    {
        if (AutosaveFolder is null || !AutosavePolicy.IsTimeDue((long)Time.GetTicksMsec(), (long)_lastSaveMs))
        {
            return;
        }

        if (AutosaveWanted(Time.GetTicksMsec()))
        {
            AutosaveNow();
        }
        else
        {
            _lastSaveMs = Time.GetTicksMsec();          // look again in two minutes
        }
    }

    /// <summary>
    /// True when a copy is due at this time (<see cref="Time.GetTicksMsec"/>): automatic saving is on, two minutes have passed, and something
    /// changed. Plan 68: while simulating the scene cannot change, but the program can (in the programming window); only that counts then.
    /// </summary>
    public bool AutosaveWanted(ulong nowMs) =>
        AutosaveFolder is not null && AutosavePolicy.IsTimeDue((long)nowMs, (long)_lastSaveMs) && (DesignMode ? ChangedSinceSave : ProgramChangedSinceSave);

    /// <summary>For the self-test: the time of the last save or copy, in the clock of <see cref="AutosaveWanted"/>.</summary>
    public ulong LastAutosaveMs => _lastSaveMs;

    private void AutosaveIfChanged()
    {
        if (AutosaveFolder is not null && ChangedSinceSave)
        {
            AutosaveNow();
        }
    }

    /// <summary>The full path of <see cref="AutosaveFolder"/>, or null when automatic saving is off.</summary>
    public string? AutosaveFolderPath() =>
        AutosaveFolder is null ? null
        : AutosaveFolder.StartsWith("user://", StringComparison.Ordinal) ? ProjectSettings.GlobalizePath(AutosaveFolder)
        : AutosaveFolder;

    private static IEnumerable<string> ListFolder(string folder) =>
        Directory.Exists(folder) ? Directory.GetFiles(folder).Select(Path.GetFileName).Select(f => f!) : Array.Empty<string>();

    private static string Stamp(DateTime time) => time.ToString("dd-MM-yyyy HH:mm", CultureInfo.InvariantCulture);
}

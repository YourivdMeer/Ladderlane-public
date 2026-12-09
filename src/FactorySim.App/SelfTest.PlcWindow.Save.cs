using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using FactorySim.App.Ui.Plc;
using FactorySim.Core.Plc;
using FactorySim.Core.Scenes;
using Godot;
using static FactorySim.App.Tr;

namespace FactorySim.App;

/// <summary>
/// Self-test "plcwin", plan 68 (step 9 of the design, with the program in a file next to the scene): the scene is saved in a folder of its
/// own and a <c>.fsplc.json</c> is next to it, the scene file has no field <c>plc</c> and is what the scene writes; a new scene and a scene
/// without a program have an empty <c>PLC_PRG</c>; opening it again gives the same texts and the saved I/O (from the file, not from memory);
/// export and import take the program along; the gallery knows which scenes have one; a program file that cannot be read does not stop
/// the scene from opening and is not overwritten before the user says so; Ctrl+S and the menu of the programming window save both;
/// automatic copies carry the program, also while only the programming window is in use, and restoring and saving tidy up both.
/// The phases are numbered from 80 so that the phases of other steps can come before them.
/// </summary>
public partial class SelfTest
{
    private const string PlcSaveFolder = "user://selftest/plcsave";
    private const string PlcSaveSceneA = PlcSaveFolder + "/a/lijn" + SceneEditor.FileExtension;
    private const string PlcSaveSceneEmpty = PlcSaveFolder + "/a/leeg" + SceneEditor.FileExtension;

    private PlcProject? _pwProjectBefore;
    private string _pwBody = string.Empty;
    private string _pwDeclaration = string.Empty;
    private IReadOnlyList<IoVariable>? _pwIoBefore;

    private static string PlcSaveOs(string path) => ProjectSettings.GlobalizePath(path);

    private const int PlcWinSaveFirstPhase = 80;

    private void RunPlcWinSaveFrame()
    {
        switch (_pwPhase)
        {
            case PlcWinSaveFirstPhase:
                PlcWinSaveFiles();
                break;
            case 81:
                PlcWinSaveBroken();
                break;
            case 82:
                PlcWinSaveKeys();
                break;
            case 83:
                PlcWinSaveAutosave();
                break;
            default:
                // A merge that dropped a phase of another plan would otherwise hang the test until the timeout.
                PlcWinCheck($"the phase {_pwPhase} exists", false);
                _reported = true;
                GD.Print("SELFTEST RESULT: FAIL");
                GetTree().Quit(1);
                break;
        }
    }

    private static void PlcWinDeleteFiles(params string[] files)
    {
        foreach (string file in files.Where(File.Exists))
        {
            File.Delete(file);
        }
    }

    private void PlcWinSaveFiles()
    {
        string root = PlcSaveOs(PlcSaveFolder);
        if (Directory.Exists(root))
        {
            Directory.Delete(root, recursive: true);
        }

        // The program of the MVP scene, loaded once, so that the file also holds the I/O of a load.
        Editor.SetDesignMode(true);
        PlcWinCheck("MVP scene opened for saving", Editor.LoadFrom("res://scenes/mvp_sorting.fsscene.json") is null);
        PlcWinCheck("a scene from the examples has no program file: an empty PLC_PRG, nothing to report",
            !Main.PlcProject.HasProgram && Main.PlcFileNotice.Length == 0 && !Godot.FileAccess.FileExists("res://scenes/mvp_sorting.fsplc.json"));
        PlcWorkbench bench = Main.OpenPlcWindow().Workbench;
        PouView view = bench.ViewOf(Main.PlcProject.Main)!;
        (string declaration, string body) = PlcWinSorter();
        PlcWinType(view.Declaration, declaration);
        PlcWinType(view.Body, body);
        PlcWinCheck("the sorter is loaded: the I/O of the load is in the project", bench.LoadAndStart(true) && Main.PlcProject.LoadedIo is { Count: > 0 });
        Main.StopPlc();
        _pwProjectBefore = Main.PlcProject;
        _pwBody = Main.PlcProject.Main.Body;
        _pwDeclaration = Main.PlcProject.Main.Declaration;
        _pwIoBefore = Main.PlcProject.LoadedIo;

        // 1. Opslaan: the scene, and the program next to it under the same name.
        Editor.SetSceneName("Programma naast de scène");
        PlcWinCheck("Opslaan writes the scene and the program", Editor.SaveTo(PlcSaveSceneA) is null && Main.LastSaveWroteProgram);
        string sceneFile = PlcSaveOs(PlcSaveSceneA);
        string programFile = PlcSaveOs(PlcProjectFile.PathFor(PlcSaveSceneA));
        PlcWinCheck($"the program file is next to the scene, with its name ({Path.GetFileName(programFile)})",
            File.Exists(sceneFile) && File.Exists(programFile) && Path.GetFileName(programFile) == "lijn.fsplc.json"
            && Path.GetDirectoryName(programFile) == Path.GetDirectoryName(sceneFile));
        using (JsonDocument document = JsonDocument.Parse(File.ReadAllText(sceneFile)))
        {
            PlcWinCheck("the scene file has no field plc and is exactly what the scene writes",
                !document.RootElement.TryGetProperty("plc", out _) && File.ReadAllText(sceneFile) == Main.Scene.ToJson());
        }

        PlcProject written = PlcProjectFile.FromJson(File.ReadAllText(programFile));
        PlcWinCheck("the program file holds the texts and the I/O of the load",
            written.Main.Body == _pwBody && written.Main.Declaration == _pwDeclaration && written.LoadedIo?.Count == _pwIoBefore!.Count);
        PlcWinCheck("saving marks the program as saved", !Main.PlcProject.IsChanged);

        // 2. A scene without a program gets no file, and does not inherit the program of the scene before.
        Editor.NewScene();
        PlcWinCheck("a new scene has a new, empty program, shown in the window",
            !ReferenceEquals(Main.PlcProject, _pwProjectBefore) && !Main.PlcProject.HasProgram && Main.PlcProject.Main.Body.Length == 0
            && ReferenceEquals(bench.Project, Main.PlcProject));
        PlcWinCheck("a scene without a program is saved without a program file",
            Editor.SaveTo(PlcSaveSceneEmpty) is null && !Main.LastSaveWroteProgram && File.Exists(PlcSaveOs(PlcSaveSceneEmpty))
            && !File.Exists(PlcSaveOs(PlcProjectFile.PathFor(PlcSaveSceneEmpty))));

        // 3. Opening: the program comes from the file (the project is a new one), and a scene without one has an empty PLC_PRG.
        PlcWinCheck("opening the scene with a program", Editor.LoadFrom(PlcSaveSceneA) is null);
        PlcProject opened = Main.PlcProject;
        PlcWinCheck("its program is a new project with the same texts and the saved I/O (no difference with the I/O of the load)",
            !ReferenceEquals(opened, _pwProjectBefore) && opened.Main.Body == _pwBody && opened.Main.Declaration == _pwDeclaration && !opened.IsChanged
            && opened.LoadedIo is { } io && io.Count == _pwIoBefore!.Count && IoVariables.Diff(_pwIoBefore, io).IsEmpty);
        PlcWinCheck("the window shows it", ReferenceEquals(bench.Project, opened) && bench.ViewOf(opened.Main)!.Body.Text == _pwBody);
        PlcWinCheck("opening a program does not start the PLC", Main.PlcState == PlcRunState.Stop && Main.Link is null);

        // Undo of the scene is the history of the scene; the program is not part of it (the code has the undo of its own editor).
        Editor.SetDesignMode(true);
        SceneItem? placed = Editor.Place("belt_conveyor_4m", 5.0f, 4.0f);
        bool undone = placed is not null && Editor.Undo() && Main.Scene.Items.All(item => item.Id != placed.Id);
        PlcWinCheck("undo of the scene leaves the program as it is", undone && Main.PlcProject.Main.Body == _pwBody && !Main.PlcProject.IsChanged);
        PlcWinCheck("opening the scene without a program gives an empty PLC_PRG: nothing of the scene before is kept",
            Editor.LoadFrom(PlcSaveSceneEmpty) is null && !Main.PlcProject.HasProgram && Main.PlcProject.Main.Body.Length == 0
            && bench.ViewOf(Main.PlcProject.Main)!.Body.Text.Length == 0 && Main.PlcFileNotice.Length == 0);

        // 4. Exporteren and Importeren: the program goes along, under the name of the chosen file.
        Editor.LoadFrom(PlcSaveSceneA);
        string exported = PlcSaveFolder + "/b/export" + SceneEditor.FileExtension;
        PlcWinCheck("Exporteren writes the program next to the exported scene",
            Editor.SaveTo(exported) is null && Main.LastSaveWroteProgram && File.Exists(PlcSaveOs(PlcProjectFile.PathFor(exported)))
            && File.ReadAllBytes(PlcSaveOs(exported)).SequenceEqual(File.ReadAllBytes(sceneFile)));
        Editor.NewScene();
        PlcWinCheck("Importeren from another folder brings the program along",
            Editor.LoadFrom(exported) is null && Main.PlcProject.Main.Body == _pwBody && Main.PlcProject.LoadedIo is { Count: > 0 }
            && Main.CurrentScenePath == exported);

        // 5. The gallery says which scenes have a program.
        GalleryEntry[] own = Editor.GalleryEntries(PlcSaveFolder + "/a").Where(entry => entry.Group == SceneEditor.GroupOwn).ToArray();
        PlcWinCheck("the gallery knows which scenes have a program",
            own.Length == 2 && own.Single(entry => entry.FileName.StartsWith("lijn.", StringComparison.Ordinal)).HasProgram
            && !own.Single(entry => entry.FileName.StartsWith("leeg.", StringComparison.Ordinal)).HasProgram);
        PlcWinGo(81, 3);
    }

    private void PlcWinSaveBroken()
    {
        string sceneFile = PlcSaveOs(PlcSaveSceneA);
        string programFile = PlcSaveOs(PlcProjectFile.PathFor(PlcSaveSceneA));
        PlcWorkbench bench = PlcWin.Workbench;

        // A program file that cannot be read: the scene opens, with a message and an empty PLC_PRG.
        File.WriteAllText(programFile, "{ half a file");
        PlcWinCheck("a broken program file does not stop the scene from opening", Editor.LoadFrom(PlcSaveSceneA) is null && Main.Scene.Items.Count > 0);
        PlcWinCheck("... there is a message with the name of the file, and an empty PLC_PRG",
            Main.PlcFileNotice.Contains("lijn.fsplc.json", StringComparison.Ordinal) && !Main.PlcProject.HasProgram && Main.PlcProject.Main.Body.Length == 0
            && ReferenceEquals(bench.Project, Main.PlcProject));

        // Saving over it asks first. No (or no answer yet): nothing is written, not even the scene.
        byte[] sceneBefore = File.ReadAllBytes(sceneFile);
        Editor.SetSceneName("Anders");
        string? refused = Editor.SaveTo(PlcSaveSceneA);
        PlcWinCheck("saving over a program file that cannot be read writes nothing",
            refused is not null && File.ReadAllText(programFile) == "{ half a file" && File.ReadAllBytes(sceneFile).SequenceEqual(sceneBefore));
        string other = PlcSaveFolder + "/c/lijn" + SceneEditor.FileExtension;
        PlcWinCheck("saving under another name is not held up", Editor.SaveTo(other) is null && File.Exists(PlcSaveOs(other)));

        // Yes: replaced, and the scene is saved.
        PlcWinCheck("after yes the file is replaced and the scene is saved",
            Editor.SaveTo(PlcSaveSceneA, replaceBrokenProgram: true) is null && PlcProjectFile.InspectBeside(sceneFile).Status == PlcFileStatus.Valid
            && !File.ReadAllBytes(sceneFile).SequenceEqual(sceneBefore) && File.ReadAllText(sceneFile).Contains("Anders", StringComparison.Ordinal));

        // A program from a newer version is refused with its version in the message.
        File.WriteAllText(programFile, File.ReadAllText(programFile).Replace("\"version\": 1", "\"version\": 7", StringComparison.Ordinal));
        PlcWinCheck("a program from a newer version: the scene opens, the message names the version",
            Editor.LoadFrom(PlcSaveSceneA) is null && Main.PlcFileNotice.Contains(T("plcfile.reason.newer", 7, PlcProjectFile.MaxVersion), StringComparison.Ordinal) && !Main.PlcProject.HasProgram);
        PlcWinCheck("... and saving over it asks first, too", Editor.SaveTo(PlcSaveSceneA) is not null);
        PlcWinCheck("a scene with a program that is fine has no message", Editor.LoadFrom(PlcSaveSceneEmpty) is null && Main.PlcFileNotice.Length == 0);

        // Plan 78: a program file made by hand with a list of global variables and an array opens like any other; the window has a tab for each unit.
        string newer = File.ReadAllText(programFile);
        File.WriteAllText(
            programFile,
            "{ \"format\": \"factorysim-plc\", \"version\": 4, \"pous\": ["
            + "{ \"name\": \"PLC_PRG\", \"kind\": \"program\", \"language\": \"st\", \"declaration\": \"VAR\\n  a : ARRAY [0..2] OF INT := [1, 2, 3];\\n  n : INT;\\nEND_VAR\", \"body\": \"n := a[2] + Motor.nSpeed;\" },"
            + "{ \"name\": \"Motor\", \"kind\": \"globalList\", \"language\": \"st\", \"declaration\": \"VAR_GLOBAL\\n  nSpeed : INT := 40;\\nEND_VAR\", \"body\": \"\" } ] }");
        PlcWinCheck("a program file with a list of global variables and an array opens without a message and the window has a tab for each unit",
            Editor.LoadFrom(PlcSaveSceneA) is null && Main.PlcFileNotice.Length == 0 && Main.PlcProject.Pous.Count == 2 && ReferenceEquals(bench.Project, Main.PlcProject)
            && bench.PouTabs.GetTabCount() == 2 && PlcCheck.Run(Main.PlcProject, System.Array.Empty<FactorySim.Core.Iec.ExternalSymbol>()).Count == 0);
        File.WriteAllText(programFile, newer);
        PlcWinCheck("... and the scene without a program opens again after it", Editor.LoadFrom(PlcSaveSceneEmpty) is null && Main.PlcProject.Pous.Count == 1);
        PlcWinGo(82, 3);
    }

    private void PlcWinSaveKeys()
    {
        PlcWorkbench bench = PlcWin.Workbench;
        Editor.NewScene();
        Editor.SetSceneName("zelftest plcsave");
        string path = Editor.DefaultSavePath();
        string sceneFile = PlcSaveOs(path);
        string programFile = PlcSaveOs(PlcProjectFile.PathFor(path));
        PlcWinDeleteFiles(sceneFile, programFile);

        PouView view = bench.ViewOf(Main.PlcProject.Main)!;
        PlcWinType(view.Body, "(* Ctrl+S *)\nx := 1;");
        PlcWinSend(PlcWin, new InputEventKey { PhysicalKeycode = Key.S, Keycode = Key.S, CtrlPressed = true, Pressed = true });
        PlcWinCheck("Ctrl+S in the programming window saves the scene and the program together",
            File.Exists(sceneFile) && File.Exists(programFile) && PlcProjectFile.FromJson(File.ReadAllText(programFile)).Main.Body == "(* Ctrl+S *)\nx := 1;");
        string saved = T("plcwin.saved", "\u0001");
        PlcWinCheck($"the status bar of the window says so ('{bench.SavedText}')", bench.SavedText.StartsWith(saved[..saved.IndexOf('\u0001')], StringComparison.Ordinal));

        // The same through the menu Project, and a text typed after that.
        PlcWinType(view.Body, "(* menu *)\ny := 2;");
        var menu = (MenuButton)bench.FindChild("ProjectMenu", true, false)!;
        menu.GetPopup().EmitSignal(PopupMenu.SignalName.IdPressed, (long)PlcWorkbench.ProjectMenuSave);
        PlcWinCheck("Project, Opslaan does the same",
            PlcProjectFile.FromJson(File.ReadAllText(programFile)).Main.Body == "(* menu *)\ny := 2;");

        PlcWinDeleteFiles(sceneFile, programFile);
        PlcWinGo(83, 3);
    }

    private void PlcWinSaveAutosave()
    {
        PlcWorkbench bench = PlcWin.Workbench;
        string root = PlcSaveOs(PlcSaveFolder);
        string folderPath = PlcSaveFolder + "/autosave";
        string folder = PlcSaveOs(folderPath);
        const string first = "(* een *)\nx := 1;";
        string Typed(int n) => $"(* {n} *)\nx := {n};";

        // A saved scene with a program, opened again.
        PlcWinDeleteFiles(PlcSaveOs(PlcProjectFile.PathFor(PlcSaveSceneA)));      // the one of the step before is from a newer version
        Editor.NewScene();
        Editor.SetSceneName("Autosave met programma");
        PlcWinType(bench.ViewOf(Main.PlcProject.Main)!.Body, first);
        PlcWinCheck("saved with a program", Editor.SaveTo(PlcSaveSceneA) is null && Main.LastSaveWroteProgram);
        PlcWinCheck("opened again: nothing changed, in the scene or in the program",
            Editor.LoadFrom(PlcSaveSceneA) is null && !Editor.ChangedSinceSave && !Editor.ProgramChangedSinceSave);
        Editor.SetDesignMode(false);                                           // only the programming window is in use now
        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, recursive: true);
        }

        Editor.AutosaveFolder = folderPath;
        PouView view = bench.ViewOf(Main.PlcProject.Main)!;
        PlcWinType(view.Body, Typed(2));
        ulong due = Editor.LastAutosaveMs + (ulong)AutosavePolicy.IntervalMs;
        PlcWinCheck("a change in the program is a change", Editor.ProgramChangedSinceSave && Editor.ChangedSinceSave);
        PlcWinCheck("while simulating, a change in the program alone makes a copy due after two minutes, not before",
            !Editor.DesignMode && Editor.AutosaveWanted(due) && !Editor.AutosaveWanted(due - 1));
        PlcWinType(view.Body, first);
        PlcWinCheck("typing it back is no change any more: no copy due", !Editor.ProgramChangedSinceSave && !Editor.AutosaveWanted(due));
        PlcWinType(view.Body, Typed(2));

        // Copies: the scene and the program together, with the same name and time; the newest three stay.
        DateTime start = DateTime.Now.AddMinutes(5);
        string? copy = Editor.AutosaveNow(start);
        string[] files = Directory.GetFiles(folder);
        GD.Print($"SELFTEST plcwin autosave: copy={copy} files=[{string.Join(", ", files.Select(Path.GetFileName))}]");
        PlcWinCheck("a change in the program alone writes a scene copy and a program copy with the same name and time",
            copy is not null && files.Length == 2 && File.Exists(Path.Combine(folder, AutosavePolicy.PlcCopyOf(copy)))
            && PlcProjectFile.FromJson(File.ReadAllText(Path.Combine(folder, AutosavePolicy.PlcCopyOf(copy)))).Main.Body == Typed(2));
        PlcWinCheck("without a further change no copy", Editor.AutosaveNow(start.AddMinutes(1)) is null && Editor.AutosaveCopies().Count == 1);
        string? newest = null;
        for (int n = 3; n <= 5; n++)
        {
            PlcWinType(view.Body, Typed(n));
            newest = Editor.AutosaveNow(start.AddMinutes(2 * (n - 2)));
        }

        PlcWinCheck("four copies were written: the newest three of the scene and of the program stay",
            Editor.AutosaveCopies().Count == 3 && Directory.GetFiles(folder).Length == 6 && newest is not null && Editor.AutosaveCopies()[0] == newest);

        // Restoring: the program of the newest copy, shown in the window.
        PlcWinCheck("opened again, the program is the one of the file", Editor.LoadFrom(PlcSaveSceneA) is null && Main.PlcProject.Main.Body == first);
        GD.Print($"SELFTEST plcwin autosave: body after reopening='{Main.PlcProject.Main.Body.Replace('\n', '|')}' notice='{Main.PlcFileNotice}'");
        string? offered = Editor.AutosaveToRestore(PlcSaveSceneA);
        PlcProject beforeRestore = Main.PlcProject;
        PlcWinCheck("the newest copy is offered", offered == newest);
        PlcWinCheck("restoring puts the scene and the program back, and the window shows it",
            offered is not null && Editor.RestoreAutosave(offered) is null && Main.PlcProject.Main.Body == Typed(5)
            && !ReferenceEquals(Main.PlcProject, beforeRestore) && ReferenceEquals(bench.Project, Main.PlcProject)
            && bench.ViewOf(Main.PlcProject.Main)!.Body.Text == Typed(5) && !Editor.ChangedSinceSave);

        // A scene copy without its program copy leaves the program as it was loaded; an unreadable program copy, too.
        Editor.LoadFrom(PlcSaveSceneA);
        File.Delete(Path.Combine(folder, AutosavePolicy.PlcCopyOf(newest!)));
        PlcWinCheck("a scene copy without a program copy: the program stays as it was loaded",
            Editor.RestoreAutosave(newest!) is null && Main.PlcProject.Main.Body == first);
        string second = Editor.AutosaveCopies()[1];
        File.WriteAllText(Path.Combine(folder, AutosavePolicy.PlcCopyOf(second)), "{ not a program");
        Editor.LoadFrom(PlcSaveSceneA);
        PlcWinCheck("a program copy that cannot be read: the scene is restored, the program stays as it was loaded",
            Editor.RestoreAutosave(second) is null && Main.PlcProject.Main.Body == first);

        // Opslaan: both kinds of copy go.
        PlcWinCheck("a normal save removes the copies of the scene and of the program",
            Editor.SaveTo(PlcSaveSceneA) is null && Directory.GetFiles(folder).Length == 0);
        Editor.AutosaveFolder = null;
        if (Directory.Exists(root))
        {
            Directory.Delete(root, recursive: true);
        }

        PlcWinGo(PlcWinStFirstPhase, 3);         // plan 69: the program on its own; its last phase reports
    }
}

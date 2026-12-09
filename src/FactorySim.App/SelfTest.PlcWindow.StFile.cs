using System;
using System.IO;
using System.Linq;
using FactorySim.App.Ui.Plc;
using FactorySim.Core;
using FactorySim.Core.Iec;
using FactorySim.Core.Plc;
using FactorySim.Core.Scenes;
using Godot;
using static FactorySim.App.Tr;

namespace FactorySim.App;

/// <summary>
/// Self-test "plcwin", plan 69 (step 9 of the design, the program on its own): the example programs that fit the scene (the sorter for the MVP
/// scene, none for an empty scene) and inserting one, with the question when there is code already and undo; <em>Exporteren als ST…</em> to a
/// folder of its own, <em>Importeren uit ST…</em> after the program was emptied: the same texts and it compiles, a file that is not a program
/// says why; <em>Programma opslaan als…</em> writes a copy and leaves the program file of the scene alone; <em>Programma openen…</em> of a
/// program of another scene shows what does not fit in the I/O table and the bar, stops the PLC, asks first when there are unsaved changes,
/// is refused for a file that cannot be read without changing anything, and is what <em>Opslaan</em> writes next. The menu items open their
/// dialogs and the answers of the dialogs are sent as signals; nothing here uses a real file dialog. The phases are numbered from 90, after those
/// of plan 68, and the last one reports the result of the whole test.
/// </summary>
public partial class SelfTest
{
    private const string PlcStFolder = "user://selftest/plcst";
    private const int PlcWinStFirstPhase = 90;

    private string _pwStSorterBody = string.Empty;
    private string _pwStSorterDeclaration = string.Empty;
    private string _pwStTypedBefore = string.Empty;
    private string _pwStCopy = string.Empty;
    private byte[] _pwStSceneProgramBytes = Array.Empty<byte>();

    private void RunPlcWinStFileFrame()
    {
        switch (_pwPhase)
        {
            case PlcWinStFirstPhase:
                PlcWinStExamples();
                break;
            case PlcWinStFirstPhase + 1:
                PlcWinStUndoAndExport();
                break;
            case PlcWinStFirstPhase + 2:
                PlcWinStImport();
                break;
            case PlcWinStFirstPhase + 3:
                PlcWinStCopy();
                break;
            case PlcWinStFirstPhase + 4:
                PlcWinStOpen();
                break;
            case PlcWinStFirstPhase + 5:
                PlcWinButtonLink();                  // plan 70: the button, the row and the link text, in SelfTest.PlcWindow.Button.cs
                break;
            case PlcWinStFirstPhase + 6:
                PlcWinButtonRow();
                break;
            case PlcWinStFirstPhase + 7:
                PlcWinStFinish();
                break;
            default:
                PlcWinCheck($"the phase {_pwPhase} exists", false);
                _reported = true;
                GD.Print("SELFTEST RESULT: FAIL");
                GetTree().Quit(1);
                break;
        }
    }

    private static MenuButton PlcWinStMenu(PlcWorkbench bench) => (MenuButton)bench.FindChild("ProjectMenu", true, false)!;

    private static void PlcWinStPress(PlcWorkbench bench, int id) => PlcWinStMenu(bench).GetPopup().EmitSignal(PopupMenu.SignalName.IdPressed, (long)id);

    private static string PlcWinStOs(string file) => PlcSaveOs(PlcStFolder + "/" + file);

    private void PlcWinStExamples()
    {
        string root = PlcSaveOs(PlcStFolder);
        if (Directory.Exists(root))
        {
            Directory.Delete(root, recursive: true);
        }

        Editor.SetDesignMode(true);
        PlcWinCheck("MVP scene opened for the examples", Editor.LoadFrom("res://scenes/mvp_sorting.fsscene.json") is null);
        PlcWorkbench bench = Main.OpenPlcWindow().Workbench;
        PouView view = bench.ViewOf(Main.PlcProject.Main)!;
        StFileContent sorter = StFile.Import(Godot.FileAccess.GetFileAsString(Main.PlcExamplesFolder + "/nl/sorteren.st"));      // line ends as the editors keep them
        (_pwStSorterDeclaration, _pwStSorterBody) = (sorter.Declaration, sorter.Body);

        // The menu: opening it builds the list of the examples that fit this scene.
        PlcWinStMenu(bench).GetPopup().EmitSignal(Window.SignalName.AboutToPopup);
        PlcWinCheck($"the examples that fit the MVP scene: just the sorter ({string.Join(", ", bench.ExampleTitles)})",
            bench.ExampleTitles.SequenceEqual(new[] { "Sorteren" }) && bench.ExamplesMenu!.GetItemCount() == 1 && bench.ExamplesMenu.GetItemText(0) == "Sorteren"
            && !bench.ExamplesMenu.IsItemDisabled(0));
        PlcWinCheck("every file of the examples folder that fits is in the list",
            Main.PlcFittingExamples().Select(example => example.Title).SequenceEqual(bench.ExampleTitles)
            && Godot.FileAccess.FileExists(Main.PlcExamplesFolder + "/nl/sorteren.st"));

        // An empty PLC_PRG takes the example without a question: it compiles, and it is what the example file says.
        PlcWinCheck("the new PLC_PRG is empty", !StFile.HasCode(view.Declaration.Text, view.Body.Text));
        PlcWinCheck("inserting the sorter needs no question", bench.InsertExample(0) && bench.Question is not { Visible: true });
        PlcWinCheck("PLC_PRG is the sorter, in the editors and in the POU",
            view.Declaration.Text == _pwStSorterDeclaration && view.Body.Text == _pwStSorterBody
            && Main.PlcProject.Main.Declaration == _pwStSorterDeclaration && Main.PlcProject.Main.Body == _pwStSorterBody);
        PlcWinCheck("it compiles without a message and the status bar says what was read",
            bench.Check(true).Count == 0 && bench.SavedText == T("plcwin.st.imported", "Sorteren"));

        // With code in PLC_PRG the question comes first, and no changes anything.
        _pwStTypedBefore = "(* eigen code *)\nIO.oRunLamp := TRUE;";
        PlcWinType(view.Body, _pwStTypedBefore);
        PlcWinCheck("with code in PLC_PRG the question comes first and nothing changes yet",
            !bench.InsertExample(0) && bench.Question is { Visible: true } && view.Body.Text == _pwStTypedBefore);
        bench.Question!.EmitSignal(ConfirmationDialog.SignalName.Canceled);
        bench.Question.Hide();
        PlcWinCheck("no leaves the code as it was", view.Body.Text == _pwStTypedBefore && Main.PlcProject.Main.Body == _pwStTypedBefore);
        PlcWinCheck("the same example again asks again", !bench.InsertExample(0) && bench.Question.Visible);
        bench.Question.EmitSignal(ConfirmationDialog.SignalName.Confirmed);
        bench.Question.Hide();
        PlcWinCheck("yes puts the sorter in", view.Body.Text == _pwStSorterBody && Main.PlcProject.Main.Body == _pwStSorterBody);
        view.Body.Undo();                                   // one step that undo takes back; the editor tells the POU in the next frame
        PlcWinGo(PlcWinStFirstPhase + 1, 3);
    }

    private void PlcWinStUndoAndExport()
    {
        PlcWorkbench bench = PlcWin.Workbench;
        PouView view = bench.ViewOf(Main.PlcProject.Main)!;
        PlcWinCheck("undo in the editor takes the example back to the code that was there",
            view.Body.Text == _pwStTypedBefore && Main.PlcProject.Main.Body == _pwStTypedBefore);

        // No example fits a scene without the I/O of the MVP scene: the submenu says so, in a disabled item.
        Editor.NewScene();
        PlcWinStMenu(bench).GetPopup().EmitSignal(Window.SignalName.AboutToPopup);
        PlcWinCheck("an empty scene fits no example: one disabled item says so",
            bench.ExampleTitles.Count == 0 && bench.ExamplesMenu!.GetItemCount() == 1 && bench.ExamplesMenu.IsItemDisabled(0)
            && bench.ExamplesMenu.GetItemText(0) == T("plcwin.menu.example.none") && !bench.InsertExample(0));

        // Back in the MVP scene with the sorter: Exporteren als ST…, through the menu and its dialog.
        Editor.SetDesignMode(true);
        Editor.LoadFrom("res://scenes/mvp_sorting.fsscene.json");
        bench = PlcWin.Workbench;
        view = bench.ViewOf(Main.PlcProject.Main)!;
        PlcWinType(view.Declaration, _pwStSorterDeclaration);
        PlcWinType(view.Body, _pwStSorterBody);
        PlcWinStPress(bench, PlcWorkbench.ProjectMenuExportSt);
        PlcWinCheck("Exporteren als ST… opens the file dialog to save, with the name of the scene and the extension .st",
            bench.FileChooser is { Visible: true } chooser && chooser.FileMode == FileDialog.FileModeEnum.SaveFile && chooser.Title == T("plcwin.exportst.title")
            && chooser.CurrentFile == AutosavePolicy.SafeName(Main.Scene.Name) + ".st");
        string chosen = PlcSaveOs(PlcStFolder + "/export/lijn");                       // a name without extension
        bench.FileChooser!.EmitSignal(FileDialog.SignalName.FileSelected, chosen);
        bench.FileChooser.Hide();
        string stFile = chosen + ".st";
        PlcWinCheck("the file is there with .st added", File.Exists(stFile));
        string text = File.Exists(stFile) ? File.ReadAllText(stFile) : string.Empty;
        PlcWinCheck("it has the form of PLC_PRG.st: a header from the app with the scene, the markers, PROGRAM PLC_PRG, and the texts",
            text.StartsWith("(* PLC_PRG", StringComparison.Ordinal) && text.Contains(AppInfo.Name, StringComparison.Ordinal) && text.Contains(Main.Scene.Name, StringComparison.Ordinal)
            && text.Contains(StFile.DeclarationMarker, StringComparison.Ordinal) && text.Contains("PROGRAM PLC_PRG", StringComparison.Ordinal)
            && text.Contains(StFile.BodyMarker, StringComparison.Ordinal) && text.Contains(_pwStSorterBody.Replace("\n", "\r\n", StringComparison.Ordinal), StringComparison.Ordinal)
            && !text.Contains("END_PROGRAM", StringComparison.Ordinal));
        PlcWinCheck($"the status bar says it ('{bench.SavedText}')", bench.SavedText == T("plcwin.st.exported", "lijn.st"));
        PlcWinCheck("exporting to a folder that is not there makes it, and a path that cannot be written says why and returns false",
            bench.ExportSt(PlcSaveOs(PlcStFolder + "/ver/weg/lijn.st")) && File.Exists(PlcSaveOs(PlcStFolder + "/ver/weg/lijn.st"))
            && !bench.ExportSt(PlcWinStOs("export/lijn.st/x.st")) && bench.SavedText.StartsWith(T("plcwin.st.export.failed", "").TrimEnd(), StringComparison.Ordinal));

        // The program is made empty, and the ST comes back in.
        PlcWinType(view.Declaration, PlcProject.DefaultDeclaration);
        PlcWinType(view.Body, string.Empty);
        PlcWinCheck("PLC_PRG is empty now", !StFile.HasCode(Main.PlcProject.Main.Declaration, Main.PlcProject.Main.Body));
        PlcWinGo(PlcWinStFirstPhase + 2, 3);
    }

    private void PlcWinStImport()
    {
        PlcWorkbench bench = PlcWin.Workbench;
        PouView view = bench.ViewOf(Main.PlcProject.Main)!;
        string stFile = PlcWinStOs("export/lijn.st");

        // Importeren uit ST…, through the menu and its dialog; there is no code, so no question.
        PlcWinStPress(bench, PlcWorkbench.ProjectMenuImportSt);
        PlcWinCheck("Importeren uit ST… opens the file dialog to open",
            bench.FileChooser is { Visible: true } chooser && chooser.FileMode == FileDialog.FileModeEnum.OpenFile && chooser.Title == T("plcwin.importst.title"));
        bench.FileChooser!.EmitSignal(FileDialog.SignalName.FileSelected, stFile);
        bench.FileChooser.Hide();
        PlcWinCheck("the same declaration and body come back, in the editors and in the POU",
            view.Declaration.Text == _pwStSorterDeclaration && view.Body.Text == _pwStSorterBody
            && Main.PlcProject.Main.Declaration == _pwStSorterDeclaration && Main.PlcProject.Main.Body == _pwStSorterBody);
        PlcWinCheck("it compiles without a message", bench.Check(true).Count == 0);
        PlcWinCheck("and loads and runs", bench.LoadAndStart(true) && Main.PlcState == PlcRunState.Run);
        Main.StopPlc();

        // With code in PLC_PRG the question comes first; yes replaces it, no does not.
        PlcWinType(view.Body, "x := 1;");
        PlcWinCheck("a program that has code asks first and nothing changes yet",
            !bench.ImportSt(stFile) && bench.Question is { Visible: true } && view.Body.Text == "x := 1;");
        bench.Question!.EmitSignal(ConfirmationDialog.SignalName.Canceled);
        bench.Question.Hide();
        PlcWinCheck("no changes nothing", view.Body.Text == "x := 1;" && Main.PlcProject.Main.Body == "x := 1;");
        bench.ImportSt(stFile);
        bench.Question.EmitSignal(ConfirmationDialog.SignalName.Confirmed);
        bench.Question.Hide();
        PlcWinCheck("yes brings the sorter back", view.Body.Text == _pwStSorterBody && Main.PlcProject.Main.Body == _pwStSorterBody);

        // Files that are not a program: nothing changes and the message says why, in the language of the UI.
        string gvl = PlcWinStOs("kapot/io.st");
        Directory.CreateDirectory(Path.GetDirectoryName(gvl)!);
        File.WriteAllText(gvl, "VAR_GLOBAL\n    iStart : BOOL;\nEND_VAR\n");
        PlcWinCheck("a list of global variables is refused and says why",
            !bench.ImportSt(gvl, confirmed: true) && bench.SavedText == T("plcwin.st.import.failed", "io.st", T(StFile.ReasonGlobal)) && view.Body.Text == _pwStSorterBody);
        string function = PlcWinStOs("kapot/blok.st");
        File.WriteAllText(function, "FUNCTION_BLOCK Motor\nEND_FUNCTION_BLOCK\n");
        PlcWinCheck("a function block is refused and named",
            !bench.ImportSt(function, confirmed: true) && bench.SavedText == T("plcwin.st.import.failed", "blok.st", T(StFile.ReasonSeveral, "FUNCTION_BLOCK Motor")));
        string empty = PlcWinStOs("kapot/leeg.st");
        File.WriteAllText(empty, "(* niets *)\n");
        PlcWinCheck("a file without a program is refused", !bench.ImportSt(empty, confirmed: true) && bench.SavedText == T("plcwin.st.import.failed", "leeg.st", T(StFile.ReasonEmpty)));
        PlcWinCheck("a file that is not there is refused", !bench.ImportSt(PlcWinStOs("kapot/bestaat-niet.st"), confirmed: true) && bench.SavedText.StartsWith(T("plcwin.st.import.failed", "bestaat-niet.st", "").Replace(" ()", string.Empty), StringComparison.Ordinal));
        PlcWinCheck("none of them changed the program", Main.PlcProject.Main.Body == _pwStSorterBody && Main.PlcProject.Main.Declaration == _pwStSorterDeclaration);
        PlcWinGo(PlcWinStFirstPhase + 3, 3);
    }

    private void PlcWinStCopy()
    {
        PlcWorkbench bench = PlcWin.Workbench;
        PouView view = bench.ViewOf(Main.PlcProject.Main)!;

        // Scene A: the MVP scene with the sorter, loaded once (so the file has the I/O of a load), saved in a folder of its own.
        PlcWinCheck("the sorter is loaded: the I/O of the load is in the project", bench.LoadAndStart(true) && Main.PlcProject.LoadedIo is { Count: 11 });
        Main.StopPlc();
        string sceneA = PlcStFolder + "/a/lijn" + SceneEditor.FileExtension;
        PlcWinCheck("scene A is saved with its program", Editor.SaveTo(sceneA) is null && Main.LastSaveWroteProgram);
        string programA = PlcSaveOs(PlcProjectFile.PathFor(sceneA));
        _pwStSceneProgramBytes = File.ReadAllBytes(programA);
        PlcWinCheck("nothing is unsaved", !Editor.ProgramChangedSinceSave && !Main.PlcProject.IsChanged);

        // Programma opslaan als…, through the menu and its dialog; a name without the extension gets it.
        PlcWinStPress(bench, PlcWorkbench.ProjectMenuSaveAs);
        PlcWinCheck("Programma opslaan als… opens the file dialog to save, with the name of the program file of the scene",
            bench.FileChooser is { Visible: true } chooser && chooser.FileMode == FileDialog.FileModeEnum.SaveFile && chooser.Title == T("plcwin.saveas.title")
            && chooser.CurrentFile.EndsWith(PlcProjectFile.Extension, StringComparison.Ordinal));
        string chosen = PlcSaveOs(PlcStFolder + "/kopie/uit-a");
        bench.FileChooser!.EmitSignal(FileDialog.SignalName.FileSelected, chosen);
        bench.FileChooser.Hide();
        _pwStCopy = chosen + PlcProjectFile.Extension;
        PlcWinCheck("the copy is there with .fsplc.json", File.Exists(_pwStCopy) && !File.Exists(chosen));
        PlcProject copy = PlcProjectFile.FromJson(File.ReadAllText(_pwStCopy));
        PlcWinCheck("the copy has the texts and the I/O of the load",
            copy.Main.Body == _pwStSorterBody && copy.Main.Declaration == _pwStSorterDeclaration && copy.LoadedIo is { Count: 11 });
        PlcWinCheck($"the status bar says it ('{bench.SavedText}')", bench.SavedText == T("plcwin.copied", "uit-a.fsplc.json"));
        PlcWinCheck("the link with the scene stays: its program file is as it was, the scene is the same one, nothing counts as changed",
            File.ReadAllBytes(programA).SequenceEqual(_pwStSceneProgramBytes) && Main.CurrentScenePath == sceneA && !Editor.ProgramChangedSinceSave
            && !Editor.ChangedSinceSave && !Main.PlcProject.IsChanged);

        // A later Opslaan writes the program of the scene, not the copy.
        PlcWinType(view.Body, _pwStSorterBody + "\n(* na de kopie *)");
        PlcWinCheck("Opslaan writes the scene's own program file and leaves the copy alone",
            Editor.SaveTo(sceneA) is null && PlcProjectFile.FromJson(File.ReadAllText(programA)).Main.Body.EndsWith("(* na de kopie *)", StringComparison.Ordinal)
            && PlcProjectFile.FromJson(File.ReadAllText(_pwStCopy)).Main.Body == _pwStSorterBody);
        PlcWinCheck("a folder that cannot be made says why and writes nothing",
            !bench.SaveProgramCopy(PlcSaveOs(PlcStFolder + "/a/lijn.fsscene.json/kopie")) && bench.SavedText.StartsWith(T("plcwin.copy.failed", "").TrimEnd(), StringComparison.Ordinal));
        PlcWinGo(PlcWinStFirstPhase + 4, 3);
    }

    private void PlcWinStOpen()
    {
        // Scene B: the MVP scene as it is in the examples, with one photo-eye more and the photo-eye At pusher renamed: it has no program yet.
        Editor.SetDesignMode(true);
        PlcWinCheck("scene B opened", Editor.LoadFrom("res://scenes/mvp_sorting.fsscene.json") is null && !Main.PlcProject.HasProgram);
        PlcWorkbench bench = PlcWin.Workbench;
        string assetId = Main.Scene.Items.First(item => item.Id == "eye-low").Asset;
        PlcWinCheck("a photo-eye is placed", Editor.Place(assetId, -2.0f, 3.0f) is not null);
        Editor.Select("eye-low");
        PlcWinCheck("and At pusher is renamed", Editor.RenameSelected("At ram") is null && Main.Scene.Find("eye-low")!.Name == "At ram");
        PlcWinCheck("the I/O table has no marks before a program of another scene comes: nothing was loaded", bench.IoChangesNow.IsEmpty && !bench.IoBar.Visible);
        PlcProject emptyB = Main.PlcProject;

        // Programma openen…, through the menu and its dialog. There is nothing unsaved in B, so no question.
        PlcWinStPress(bench, PlcWorkbench.ProjectMenuOpen);
        PlcWinCheck("Programma openen… opens the file dialog to open",
            bench.FileChooser is { Visible: true } chooser && chooser.FileMode == FileDialog.FileModeEnum.OpenFile && chooser.Title == T("plcwin.open.title"));
        bench.FileChooser!.EmitSignal(FileDialog.SignalName.FileSelected, _pwStCopy);
        bench.FileChooser.Hide();
        PlcWinCheck("no question, and the program of scene A is the program of scene B now, shown in the window",
            bench.Question is not { Visible: true } && !ReferenceEquals(Main.PlcProject, emptyB) && Main.PlcProject.Main.Body == _pwStSorterBody
            && ReferenceEquals(bench.Project, Main.PlcProject) && bench.ViewOf(Main.PlcProject.Main)!.Body.Text == _pwStSorterBody);
        PlcWinCheck($"the status bar says it ('{bench.SavedText}')", bench.SavedText == T("plcwin.opened", "uit-a.fsplc.json"));
        PlcWinCheck("the I/O table shows what does not fit scene B: 1 new, 1 renamed (IoVariables.Diff of the I/O of the copy and of scene B)",
            (bench.IoChangesNow.NewCount, bench.IoChangesNow.GoneCount, bench.IoChangesNow.RenamedCount, bench.IoChangesNow.TypeChangedCount) == (1, 0, 1, 0)
            && IoVariables.Diff(Main.PlcProject.LoadedIo!, Main.PlcIoVariables()).Renamed.Count == 1
            && bench.IoRow("IO.iAtRam")?.GetText(PlcWorkbench.IoChangeColumn) == T("plcwin.io.was", "IO.iAtPusher"));
        PlcWinCheck("the bar above the editor says so", bench.IoBar.Visible && bench.IoBar.Text == T("plcwin.io.bar", T("plcwin.io.n.new", 1) + ", " + T("plcwin.io.n.renamed", 1)));
        PlcWinCheck("opening a program does not start the PLC", Main.PlcState == PlcRunState.Stop && Main.Link is null);
        PlcWinCheck("it is a change in the program of scene B: Opslaan and the automatic copies will see it", Editor.ProgramChangedSinceSave && Editor.ChangedSinceSave);

        // Unsaved changes in the program: the question comes first.
        PlcProject opened = Main.PlcProject;
        PlcWinCheck("opening a program asks first while the program has unsaved changes, and changes nothing yet",
            !bench.OpenProgram(_pwStCopy) && bench.Question is { Visible: true } && ReferenceEquals(Main.PlcProject, opened));
        bench.Question!.EmitSignal(ConfirmationDialog.SignalName.Canceled);
        bench.Question.Hide();
        PlcWinCheck("no leaves it", ReferenceEquals(Main.PlcProject, opened));
        bench.OpenProgram(_pwStCopy);
        bench.Question.EmitSignal(ConfirmationDialog.SignalName.Confirmed);
        bench.Question.Hide();
        PlcWinCheck("yes opens it again, as a new project", !ReferenceEquals(Main.PlcProject, opened) && Main.PlcProject.Main.Body == _pwStSorterBody);

        // A file that cannot be used changes nothing: not the program, not the window.
        PlcProject kept = Main.PlcProject;
        string broken = PlcWinStOs("kapot/kapot" + PlcProjectFile.Extension);
        Directory.CreateDirectory(Path.GetDirectoryName(broken)!);
        File.WriteAllText(broken, "{ half a file");
        PlcWinCheck("a program file that cannot be read says why, and the program stays",
            !bench.OpenProgram(broken, confirmed: true) && ReferenceEquals(Main.PlcProject, kept) && ReferenceEquals(bench.Project, kept)
            && bench.SavedText == T("plcwin.open.failed", "kapot.fsplc.json", T(PlcProjectFile.ReasonNotJson)));
        string sceneFile = PlcWinStOs("kapot/lijn.fsscene.json");
        File.WriteAllText(sceneFile, Main.Scene.ToJson());
        PlcWinCheck("a scene file is not a program, and says so",
            !bench.OpenProgram(sceneFile, confirmed: true) && ReferenceEquals(Main.PlcProject, kept) && bench.SavedText.Contains(T(PlcProjectFile.ReasonNotProgram), StringComparison.Ordinal));
        PlcWinCheck("a file that is not there changes nothing", !bench.OpenProgram(PlcWinStOs("kapot/niet-hier.fsplc.json"), confirmed: true) && ReferenceEquals(Main.PlcProject, kept));

        // Opening stops a running PLC. In scene A itself nothing is marked.
        Editor.SetDesignMode(true);
        Editor.LoadFrom(PlcStFolder + "/a/lijn" + SceneEditor.FileExtension);
        PlcWinCheck("scene A opened again with its own program", Main.PlcProject.Main.Body.EndsWith("(* na de kopie *)", StringComparison.Ordinal));
        PlcWinCheck("the program of scene A runs", bench.LoadAndStart(true) && Main.PlcState == PlcRunState.Run);
        PlcWinCheck("the copy opens in its own scene: no change in the I/O, the PLC stopped, nothing is marked",
            bench.OpenProgram(_pwStCopy, confirmed: true) && Main.PlcState == PlcRunState.Stop && bench.IoChangesNow.IsEmpty && !bench.IoBar.Visible
            && Main.PlcProject.Main.Body == _pwStSorterBody);

        // Opslaan writes the opened program as the program of the scene.
        string sceneA = PlcStFolder + "/a/lijn" + SceneEditor.FileExtension;
        PlcWinCheck("Opslaan writes the opened program as the program of the scene",
            Editor.SaveTo(sceneA) is null && PlcProjectFile.FromJson(File.ReadAllText(PlcSaveOs(PlcProjectFile.PathFor(sceneA)))).Main.Body == _pwStSorterBody
            && !Editor.ProgramChangedSinceSave);
        PlcWinGo(PlcWinStFirstPhase + 5, 3);
    }

    private void PlcWinStFinish()
    {
        string root = PlcSaveOs(PlcStFolder);
        if (Directory.Exists(root))
        {
            Directory.Delete(root, recursive: true);
        }

        _reported = true;
        GD.Print(_pwPass ? "SELFTEST RESULT: PASS" : "SELFTEST RESULT: FAIL");
        GetTree().Quit(_pwPass ? 0 : 1);
    }
}

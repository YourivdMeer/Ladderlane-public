using System;
using System.Linq;
using FactorySim.App.Ui.Plc;
using FactorySim.Core.Iec;
using FactorySim.Core.Plc;
using FactorySim.Core.Scenes;
using Godot;
using static FactorySim.App.Tr;

namespace FactorySim.App;

/// <summary>
/// Self-test "plcwin", plan 65 (step 8 of the design): the I/O of the scene and what a change of the scene does to the program.
/// The sorter runs. A photo-eye that is added is one new variable and the PLC stays in RUN (a cold start, bound to the new tags). The photo-eye
/// <em>At pusher</em> that is renamed is one rename of <c>IO.iAtPusher</c>: the PLC goes to STOP with a T001 message and the line in the status bar.
/// <em>Vervang in het programma</em> carries the new name into the program (undo takes it back). A deleted photo-eye is gone, with the
/// lines where the program uses it. <em>Laden en starten</em> clears the marks and the program sorts again.
/// </summary>
public partial class SelfTest
{
    /// <summary>The first phase of this part; the numbers below it belong to the other parts of the self-test.</summary>
    private const int PlcWinIoFirstPhase = 40;

    private const int PlcWinIoBoxes = 5;
    private EmbeddedPlcLink? _pwIoLink;
    private string _pwIoBodyBefore = string.Empty;
    private string? _pwIoNewVariable;
    private ulong _pwIoBoxesStart;

    private void RunPlcWinIoFrame()
    {
        switch (_pwPhase)
        {
            case PlcWinIoFirstPhase:
                PlcWinIoSetup();
                break;
            case PlcWinIoFirstPhase + 1:
                PlcWinIoAdd();
                break;
            case PlcWinIoFirstPhase + 2:
                PlcWinIoRename();
                break;
            case PlcWinIoFirstPhase + 3:
                PlcWinIoUndo();
                break;
            case PlcWinIoFirstPhase + 4:
                PlcWinIoGone();
                break;
            case PlcWinIoFirstPhase + 5:
                PlcWinIoGoneShot();
                break;
            case PlcWinIoFirstPhase + 6:
                PlcWinIoLoad();
                break;
            case PlcWinIoFirstPhase + 7:
                PlcWinIoSort();
                break;
            case PlcWinIoFirstPhase + 8:
                PlcWinIoDesignLoad();
                break;
            case PlcWinIoFirstPhase + 9:
                PlcWinIoDesignLoaded();
                break;
        }
    }

    private void PlcWinIoSetup()
    {
        // Another connection that the scene has is still dropped by a scene change, as before.
        var foreign = PlcCheck.Compile(new PlcProject(), Main.PlcIoSource().Symbols).Program!;
        Main.ConnectEmbeddedPlc(foreign);
        PlcWinCheck("a link that is not the session's is dropped by a change of the scene", Main.ApplyScene(Main.Scene) is null && Main.Link is null && Main.PlcState == PlcRunState.Stop);

        PlcWindow window = Main.OpenPlcWindow();
        PlcWorkbench bench = window.Workbench;
        PlcWinCheck("the table has the 11 variables of the MVP scene, inputs first",
            bench.IoTree.GetRoot().GetChildCount() == 11 && bench.IoRow("IO.iStart") is not null && bench.IoRow("IO.oRunLamp") is not null
            && bench.IoTree.GetRoot().GetChild(0).GetText(0) == "IO.iStart" && bench.IoTree.GetRoot().GetChild(10).GetText(0) == "IO.oRunLamp");
        TreeItem? eye = bench.IoRow("IO.iAtPusher");
        PlcWinCheck("a row says variable, type, direction, tag, part and signal",
            eye is not null && eye.GetText(1) == "BOOL" && eye.GetText(2) == T("plcwin.io.in") && eye.GetText(3) == "At pusher" && eye.GetText(4) == "At pusher"
            && bench.IoRow("IO.oConveyor")!.GetText(2) == T("plcwin.io.out"));
        PlcWinCheck("choosing IO in the tree shows the table instead of the POU tabs, choosing a POU brings the tabs back",
            ChooseIoItem(bench, true) && bench.IoTableVisible && !bench.PouTabs.Visible && ChooseIoItem(bench, false) && !bench.IoTableVisible && bench.PouTabs.Visible);

        PlcWinCheck("the sorter loads and runs", bench.LoadAndStart() && Main.PlcState == PlcRunState.Run && Main.Sim.IsRunning);
        _pwIoLink = Main.PlcSession.Link;
        PlcWinCheck("nothing is marked yet: no bar, no change", !bench.IoBar.Visible && bench.IoChangesNow.IsEmpty);
        PlcWinGo(PlcWinIoFirstPhase + 1, 4);
    }

    /// <summary>Selects <em>IO</em> (true) or the first POU (false) in the tree of the window, as a click does.</summary>
    private static bool ChooseIoItem(PlcWorkbench bench, bool io)
    {
        TreeItem root = bench.ProjectTree.GetRoot();
        TreeItem item = io ? root.GetChild(1).GetChild(0) : root.GetChild(0).GetChild(0);
        item.Select(0);
        bench.ProjectTree.EmitSignal(Tree.SignalName.ItemSelected);
        return true;
    }

    private void PlcWinIoAdd()
    {
        PlcWorkbench bench = PlcWin.Workbench;
        PlcWinCheck("the loaded program still runs after the first frames", Main.PlcState == PlcRunState.Run && !bench.IoBar.Visible);

        // In the design mode a photo-eye is added, away from the line: one new variable, and the PLC stays in RUN.
        Editor.SetDesignMode(true);
        string assetId = Main.Scene.Items.First(item => item.Id == "eye-low").Asset;
        SceneItem? added = Editor.Place(assetId, -2.0f, 3.0f);
        PlcWinCheck("a photo-eye is placed", added is not null && Main.Scene.Items.Count == 15);
        string newVariable = bench.IoChangesNow.Diff.Added.Count == 1 ? bench.IoChangesNow.Diff.Added[0].FullName : string.Empty;
        PlcWinCheck($"the table shows 1 new variable ('{newVariable}') and nothing else",
            (bench.IoChangesNow.NewCount, bench.IoChangesNow.GoneCount, bench.IoChangesNow.RenamedCount, bench.IoChangesNow.TypeChangedCount) == (1, 0, 0, 0)
            && bench.IoTree.GetRoot().GetChildCount() == 12 && bench.IoRow(newVariable)?.GetText(PlcWorkbench.IoChangeColumn) == T("plcwin.io.new"));
        PlcWinCheck("the bar says it: 'De scène is veranderd: 1 nieuw'",
            bench.IoBar.Visible && bench.IoBar.Text == T("plcwin.io.bar", T("plcwin.io.n.new", 1)));
        PlcWinCheck("the program still compiles: the PLC stays in RUN, bound again with a cold start, and the status bar has no fault",
            Main.PlcState == PlcRunState.Run && Main.PlcSceneFault.Length == 0 && Main.PlcSession.Link is { } link && !ReferenceEquals(link, _pwIoLink) && link.Program.Scans == 0
            && ReferenceEquals(Main.Link, link) && Main.PlcSession.Project.LoadedIo!.Count == 11);
        PlcWinGo(PlcWinIoFirstPhase + 2, 3);
    }

    private void PlcWinIoRename()
    {
        PlcWorkbench bench = PlcWin.Workbench;
        PouView view = bench.ViewOf(Main.PlcProject.Main)!;
        _pwIoBodyBefore = view.Body.Text;
        PlcWinCheck("the program uses IO.iAtPusher", StRename.Lines(_pwIoBodyBefore, "IO.iAtPusher").Count > 0);

        Editor.Select("eye-low");
        string? error = Editor.RenameSelected("At ram");
        PlcWinCheck("the photo-eye At pusher is renamed", error is null && Main.Scene.Find("eye-low")!.Name == "At ram");
        PlcWinCheck("the table shows a rename of IO.iAtPusher and still 1 new",
            (bench.IoChangesNow.NewCount, bench.IoChangesNow.GoneCount, bench.IoChangesNow.RenamedCount) == (1, 0, 1)
            && bench.IoRow("IO.iAtRam")?.GetText(PlcWorkbench.IoChangeColumn) == T("plcwin.io.was", "IO.iAtPusher") && bench.IoRow("IO.iAtPusher") is null);
        PlcWinCheck("the bar says '1 nieuw, 1 hernoemd'",
            bench.IoBar.Visible && bench.IoBar.Text == T("plcwin.io.bar", T("plcwin.io.n.new", 1) + ", " + T("plcwin.io.n.renamed", 1)));

        // The program no longer fits: STOP, the messages in the window, the line in the status bar.
        PlcWinCheck("the PLC went to STOP and the loop of the scene has no link",
            Main.PlcState == PlcRunState.Stop && Main.Link is null && Main.PlcSession.Link is null);
        PlcWinCheck($"the status bar of the main window says '{Main.PlcSceneFault}'", Main.PlcSceneFault == T("plcwin.fault.scene"));
        IecDiagnostic? missing = bench.Diagnostics.FirstOrDefault(d => d.Code == IecCodes.UnknownName && d.Text.Contains("iAtPusher", StringComparison.Ordinal));
        PlcWinCheck("the window shows a T001 message with the name, in the list and as a mark in the body",
            missing is not null && bench.BottomTabs.GetTabTitle(0) == T("plcwin.messages", bench.Diagnostics.Count)
            && view.Body.Marks.ContainsKey(missing.Origin.Line - 1));
        bench.RefreshLive();
        PlcWinCheck("in STOP the I/O table has no live values", bench.IoRow("IO.oConveyor")?.GetText(PlcWorkbench.IoLiveColumn) == string.Empty);
        PlcWinGo(PlcWinIoFirstPhase + 3, 3);         // a few frames: the window writes its status bar in _Process
    }

    private void PlcWinIoUndo()
    {
        PlcWorkbench bench = PlcWin.Workbench;
        PouView view = bench.ViewOf(Main.PlcProject.Main)!;
        PlcWinCheck("the status bar of the window says it, too, and so does the line of the main window",
            bench.PlcStateText == T("plcwin.fault.scene") && Main.ConflictText.Contains(T("plcwin.fault.scene"), StringComparison.Ordinal));
        PlcWinUnderlines(view.Body, "T001", "_plcwin_mark");          // plan 74: the body is still in view, with the marks of the message

        // Vervang in het programma, with the row of the renamed variable.
        bench.OpenIoTable();
        TreeItem row = bench.IoRow("IO.iAtRam")!;
        row.Select(0);
        bench.IoTree.EmitSignal(Tree.SignalName.ItemSelected);
        PlcWinCheck("a renamed row enables 'Vervang in het programma'; a new row does not",
            !bench.ReplaceButton.Disabled && !bench.ReplaceAllButton.Disabled);
        _pwIoNewVariable = bench.IoChangesNow.Diff.Added.Count == 1 ? bench.IoChangesNow.Diff.Added[0].FullName : null;
        bench.IoRow(_pwIoNewVariable ?? string.Empty)?.Select(0);
        bench.IoTree.EmitSignal(Tree.SignalName.ItemSelected);
        PlcWinCheck("a row that is new does not", bench.ReplaceButton.Disabled && !bench.ReplaceAllButton.Disabled);
        bench.IoRow("IO.iAtRam")!.Select(0);
        bench.IoTree.EmitSignal(Tree.SignalName.ItemSelected);

        bench.ReplaceButton.EmitSignal(BaseButton.SignalName.Pressed);
        string body = view.Body.Text;
        PlcWinCheck("the program now uses IO.iAtRam everywhere and IO.iAtPusher nowhere",
            StRename.Lines(body, "IO.iAtPusher").Count == 0 && StRename.Lines(body, "IO.iAtRam").Count == StRename.Lines(_pwIoBodyBefore, "IO.iAtPusher").Count);
        PlcWinCheck("the text of the editor is the text of the POU, and the program is changed",
            Main.PlcProject.Main.Body == body && Main.PlcProject.IsChanged && Main.PlcSession.IsChangedSinceLoad);
        PlcWinCheck("nothing else in the program changed",
            body.Replace("IO.iAtRam", "IO.iAtPusher", StringComparison.Ordinal) == _pwIoBodyBefore);
        PlcWinCheck("the program compiles again, the marks of the body are gone",
            !bench.Check(true).Any(d => d.Severity == IecSeverity.Error) && view.Body.Marks.Count == 0);
        PlcWinCheck("the button is off now: there is nothing left to replace", bench.ReplaceButton.Disabled && bench.ReplaceAllButton.Disabled);

        // Undo (in the editor) takes the replace back in one step.
        view.Body.Undo();
        PlcWinGo(PlcWinIoFirstPhase + 4, 3);         // the editor tells the POU about the undo later in the frame
    }

    private void PlcWinIoGone()
    {
        PlcWorkbench bench = PlcWin.Workbench;
        PouView view = bench.ViewOf(Main.PlcProject.Main)!;
        PlcWinCheck("undo in the editor gives the old text back, in the editor and in the POU",
            view.Body.Text == _pwIoBodyBefore && Main.PlcProject.Main.Body == _pwIoBodyBefore);
        view.Body.Redo();
        view.Body.EmitSignal(TextEdit.SignalName.TextChanged);
        PlcWinCheck("redo does the replace again", StRename.Lines(view.Body.Text, "IO.iAtPusher").Count == 0 && Main.PlcProject.Main.Body == view.Body.Text);

        // A part that is deleted is gone, with the lines where the program uses it.
        string highBefore = view.Body.Text;
        Editor.Select("eye-high");
        Editor.DeleteSelected();
        IoChangeSet changes = bench.IoChangesNow;
        PlcWinCheck("the table shows 1 new, 1 gone and 1 renamed, and the bar says it",
            (changes.NewCount, changes.GoneCount, changes.RenamedCount) == (1, 1, 1)
            && bench.IoBar.Text == T("plcwin.io.bar", T("plcwin.io.n.new", 1) + ", " + T("plcwin.io.n.gone", 1) + ", " + T("plcwin.io.n.renamed", 1)));
        int[] lines = StRename.Lines(highBefore, "IO.iHighBox").ToArray();
        TreeItem? goneRow = bench.IoTree.GetRoot().GetChildCount() > 0
            ? bench.IoTree.GetRoot().GetChild(bench.IoTree.GetRoot().GetChildCount() - 1) : null;
        PlcWinCheck($"the gone variable is the last row, with the lines of the program that use it ({string.Join(", ", lines)})",
            lines.Length > 0 && goneRow is not null && goneRow.GetText(0) == "IO.iHighBox"
            && goneRow.GetText(PlcWorkbench.IoChangeColumn) == T("plcwin.io.gone.used", string.Join(", ", lines)) && bench.IoRow("IO.iHighBox") is null);
        PlcWinCheck("the messages name the variable that is gone",
            bench.Diagnostics.Any(d => d.Code is IecCodes.UnknownName or IecCodes.UnknownNameNoSuggestion && d.Text.Contains("iHighBox", StringComparison.Ordinal)));

        PlcWinGo(PlcWinIoFirstPhase + 5, 4);         // a few frames, so the window has drawn the table for the screenshot
    }

    private void PlcWinIoGoneShot()
    {
        PlcWorkbench bench = PlcWin.Workbench;
        if (_screenshotPath is not null)
        {
            string path = System.IO.Path.ChangeExtension(_screenshotPath, null) + "_plcwin_io" + System.IO.Path.GetExtension(_screenshotPath);
            Error error = PlcWin.GetTexture().GetImage().SavePng(path);
            GD.Print($"SELFTEST screenshot {path}: {error}");
        }

        // Undo of the deletion puts the part back: the gone variable is not gone any more.
        PlcWinCheck("undo of the deletion gives the scene its part back", Editor.Undo() && Main.Scene.Find("eye-high") is not null);
        PlcWinCheck("the table shows 1 new and 1 renamed again",
            (bench.IoChangesNow.NewCount, bench.IoChangesNow.GoneCount, bench.IoChangesNow.RenamedCount) == (1, 0, 1) && bench.IoTree.GetRoot().GetChildCount() == 12);
        PlcWinGo(PlcWinIoFirstPhase + 6, 3);
    }

    private void PlcWinIoLoad()
    {
        PlcWorkbench bench = PlcWin.Workbench;
        if (_screenshotPath is not null)
        {
            // The same place as the screenshot before, now without the gone row: the line through it must not stay behind.
            string path = System.IO.Path.ChangeExtension(_screenshotPath, null) + "_plcwin_io_after" + System.IO.Path.GetExtension(_screenshotPath);
            Error error = PlcWin.GetTexture().GetImage().SavePng(path);
            GD.Print($"SELFTEST screenshot {path}: {error}");
        }

        PlcWinCheck("loading the program with the new name works (from designing, F5)", bench.LoadAndStart() && Main.PlcState == PlcRunState.Run && !Editor.DesignMode);
        PlcWinCheck("the fault of the scene change is gone from the status bar", Main.PlcSceneFault.Length == 0);
        _pwFrames = 0;
        PlcWinGo(PlcWinIoFirstPhase + 7, 5);
    }

    private void PlcWinIoSort()
    {
        PlcWorkbench bench = PlcWin.Workbench;
        if (_pwFrames == 0)
        {
            PlcWinCheck("after a load the marks are gone: no bar, no change, one row less to read",
                !bench.IoBar.Visible && bench.IoChangesNow.IsEmpty && bench.IoRow("IO.iAtRam")!.GetText(PlcWorkbench.IoChangeColumn).Length == 0);
            PlcWinCheck("the status bar of the window says RUN", bench.PlcStateText.StartsWith("PLC: RUN", StringComparison.Ordinal));
            bench.StartPanelButton.EmitSignal(BaseButton.SignalName.ButtonDown);
            _pwIoBoxesStart = Time.GetTicksMsec();
        }
        else if (_pwFrames == 2)
        {
            bench.StartPanelButton.EmitSignal(BaseButton.SignalName.ButtonUp);
        }

        _pwFrames++;
        int removed = EndRemover.Count + LaneRemover.Count;
        if (removed < PlcWinIoBoxes && Time.GetTicksMsec() - _pwIoBoxesStart < 240_000)
        {
            return;
        }

        PlcWinCheck($"it sorts again with the renamed photo-eye: {removed} boxes", removed >= PlcWinIoBoxes);
        PlcWinCheck("nothing fell, no high box at the end, no low box in the lane",
            Main.Stats.FallenCount == 0 && EndRemover.HighCount == 0 && LaneRemover.LowCount == 0);
        PlcWinGo(PlcWinIoFirstPhase + 8, 3);
    }

    /// <summary>The normal round: the PLC runs, the scene is changed in the design mode (the rebind keeps RUN), and F5 loads again from there.</summary>
    private void PlcWinIoDesignLoad()
    {
        PlcWorkbench bench = PlcWin.Workbench;
        PlcWinCheck("before the round the PLC runs on its own link", Main.PlcState == PlcRunState.Run && ReferenceEquals(Main.Link, Main.PlcSession.Link));
        Editor.SetDesignMode(true);
        string assetId = Main.Scene.Items.First(item => item.Id == "eye-low").Asset;
        PlcWinCheck("a second photo-eye is placed in the design mode", Editor.Place(assetId, -3.0f, 3.0f) is not null);
        EmbeddedPlcLink? rebound = Main.PlcSession.Link;
        PlcWinCheck("the rebind kept RUN, with a new link", Main.PlcState == PlcRunState.Run && rebound is not null && Main.Link == rebound && bench.IoChangesNow.NewCount == 1);

        PlcWinCheck("F5 from the design mode loads the program (Laden after a rebind)", bench.LoadAndStart() && !Editor.DesignMode);
        EmbeddedPlcLink? loaded = Main.PlcSession.Link;
        PlcWinCheck("the PLC is in RUN on the link of the load, and the link of the rebind is finished",
            Main.PlcState == PlcRunState.Run && loaded is not null && !ReferenceEquals(loaded, rebound) && ReferenceEquals(Main.Link, loaded)
            && rebound!.Status == FactorySim.Core.Plc.LinkStatus.Disconnected && loaded.Program.Scans == 0);
        PlcWinGo(PlcWinIoFirstPhase + 9, 3);                 // the window follows a load in its next frame
    }

    private void PlcWinIoDesignLoaded()
    {
        PlcWorkbench bench = PlcWin.Workbench;
        PlcWinCheck("the I/O of the load has the 13 variables of now, so nothing is marked",
            Main.PlcSession.Project.LoadedIo!.Count == 13 && bench.IoTree.GetRoot().GetChildCount() == 13 && !bench.IoBar.Visible && bench.IoChangesNow.IsEmpty);
        PlcWinGo(PlcWinSaveFirstPhase, 5);           // plan 68: the program in a file next to the scene; its last phase reports
    }
}

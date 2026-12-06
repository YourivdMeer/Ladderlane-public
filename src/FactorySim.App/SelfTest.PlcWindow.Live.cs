using System;
using System.Linq;
using FactorySim.App.Ui.Plc;
using FactorySim.Core;
using FactorySim.Core.Iec;
using FactorySim.Core.Plc;
using FactorySim.Core.Tags;
using Godot;
using static FactorySim.App.Tr;

namespace FactorySim.App;

/// <summary>
/// Self-test "plcwin", plan 66 (steps 5 and 6 of the design, forcing and FOUT): the live values while the sorter runs. The tab and its rows, a
/// value after the lines of the declaration; forcing the run lamp through the question (a bad value stays in the question with its message),
/// seen in the tag table of the main window and released again; <c>bRun := FALSE</c> written while the simulation is paused is only waiting, and
/// one Step later the belt tag is off; after the line drained, the cell of the counter is the number of high boxes in the lane; a division by
/// zero shows as FOUT with a message, a marked line and the values it had; the sorter is loaded again for the phases that follow.
/// </summary>
public partial class SelfTest
{
    /// <summary>The first phase of the live values; the phases of the other plans stay below it.</summary>
    private const int PlcWinLiveFirst = 100;

    private ulong _pwlStarted;
    private long _pwlScans;

    private void RunPlcWinLiveFrame()
    {
        switch (_pwPhase)
        {
            case PlcWinLiveFirst:
                PlcWinLiveTable();
                break;
            case PlcWinLiveFirst + 1:
                PlcWinLiveForced();
                break;
            case PlcWinLiveFirst + 2:
                PlcWinLiveWrite();
                break;
            case PlcWinLiveFirst + 3:
                PlcWinLiveStepped();
                break;
            case PlcWinLiveFirst + 4:
                PlcWinLiveDrain();
                break;
            case PlcWinLiveFirst + 5:
                PlcWinLiveFaultWait();
                break;
            case PlcWinLiveFirst + 6:
                PlcWinLiveFault();
                break;
            case PlcWinLiveFirst + 7:
                PlcWinLiveReloaded();
                break;
        }
    }

    private PlcWorkbench PlcBench => PlcWin.Workbench;

    private static LiveRow? PlcWinRow(PlcWorkbench bench, string name) => bench.LiveRowOf(name);

    private static string PlcWinCell(PlcWorkbench bench, string name, int column) => bench.LiveCell(name, column);

    /// <summary>Selects a line of the table and double-clicks it: the question opens for it.</summary>
    private static bool PlcWinLiveOpen(PlcWorkbench bench, string name)
    {
        bool selected = bench.SelectLive(name);
        bench.LiveTree.EmitSignal(Tree.SignalName.ItemActivated);
        return selected && bench.ValueDialog is { Visible: true };
    }

    private void PlcWinLiveTable()
    {
        PlcWorkbench bench = PlcBench;
        bench.RefreshLive();
        PouView view = bench.ViewOf(Main.PlcProject.Main)!;
        int tab = bench.LiveTabIndex;
        PlcWinCheck("the tab Live waarden is the second tab and has its title, next to Meldingen",
            tab == 1 && bench.BottomTabs.GetTabTitle(tab) == T("plcwin.live") && bench.BottomTabs.GetTabTitle(0) == T("plcwin.messages", 0));
        PlcWinCheck("a program that was just loaded without messages opens the tab", bench.BottomTabs.CurrentTab == tab);

        int io = bench.LiveRows.Count(r => r.IsIo);
        int locals = bench.LiveRows.Count(r => !r.IsIo);
        GD.Print($"SELFTEST plcwin live rows: {locals} variables of the program, {io} I/O variables");
        PlcWinCheck("the table has the 3 variables of the sorter and the 11 I/O variables of the scene", locals == 3 && io == 11);
        PlcWinCheck("the I/O rows name the tag, and the outputs show the value of the tag next to the value of the program",
            PlcWinRow(bench, "IO.oConveyor") is { Kind: LiveKind.Output, Tag: "Conveyor", TagValue: not null }
            && PlcWinRow(bench, "IO.iStart") is { Kind: LiveKind.Input, Tag: "Start button" }
            && PlcWinCell(bench, "IO.oConveyor", 3) == "Conveyor" && PlcWinCell(bench, "IO.oConveyor", 4).Length > 0);
        PlcWinCheck($"the I/O table shows the live value of each I/O variable in its own column ('{bench.IoRow("IO.oConveyor")?.GetText(PlcWorkbench.IoLiveColumn)}')",
            bench.IoRow("IO.oConveyor")?.GetText(PlcWorkbench.IoLiveColumn) is { Length: > 0 } conveyor && conveyor == bench.LiveValueText("IO.oConveyor")
            && bench.IoRow("IO.iStart")?.GetText(PlcWorkbench.IoLiveColumn) == bench.LiveValueText("IO.iStart"));
        PlcWinCheck("a name of the program has its value, type and no tag",
            PlcWinRow(bench, "nSorted") is { IsIo: false, Tag: null } && PlcWinCell(bench, "nSorted", 1) == "UDINT" && PlcWinCell(bench, "nSorted", 4).Length == 0);

        // The value after the lines of the declaration: one label per declared variable, and the text is the value.
        PlcWinCheck("the declaration has a label behind each of its 3 variables",
            view.Declaration.LiveLabels.Count == 3 && view.Declaration.LiveLabels.Values.All(l => l.Text.StartsWith("= ", StringComparison.Ordinal)));
        PlcWinCheck("the label of nStep is its value", view.Declaration.LiveLabels.Values.Any(l => l.Text == "= " + PlcWinRow(bench, "nStep")!.Value));
        PlcWinCheck("the labels are drawn by a layer over the editor that lets the mouse through",
            view.Declaration.LiveLayer is { MouseFilter: Control.MouseFilterEnum.Ignore } layer && ReferenceEquals(layer.GetParent(), view.Declaration) && layer.Labels.Count == 3);
        PlcWinCheck("a BOOL that is on is coloured as on", view.Declaration.LiveLabels.Values.Any(l => l.Tone == LiveTone.On) == PlcWinRow(bench, "bRun")!.IsOn);

        // A bad value stays in the question, with the message under it; nothing is forced.
        bool opened = PlcWinLiveOpen(bench, "IO.oRunLamp");
        PlcWinCheck("a double click on an I/O variable asks for a value to force", opened && !bench.LiveForceButton.Disabled && bench.LiveWriteButton.Disabled);
        bench.ValueEdit.Text = "abc";
        bench.ValueDialog!.EmitSignal(ConfirmationDialog.SignalName.Confirmed);
        PlcWinCheck("a text that is no BOOL keeps the question open and says so in words",
            bench.ValueDialog.Visible && bench.ValueErrorText.Contains("abc", StringComparison.Ordinal) && bench.ValueErrorText.Contains("BOOL", StringComparison.Ordinal)
            && !Main.Tags.Snapshot().Single(t => t.Name == TagNames.RunLamp).Forced);

        // A good one forces the tag: the lamp is off in the simulation while the program says on.
        bool bRun = Equals(Main.PlcSession.Link!.Program.Get("bRun"), true);
        bench.ValueEdit.Text = "FALSE";
        bench.ValueDialog.EmitSignal(ConfirmationDialog.SignalName.Confirmed);
        TagState lamp = Main.Tags.Snapshot().Single(t => t.Name == TagNames.RunLamp);
        PlcWinCheck("a good value closes the question and forces the tag off", !bench.ValueDialog.Visible && lamp is { Forced: true, ForcedValue: false });
        PlcWinCheck("the lamp of the simulation is off while the program has it on", bRun && !Main.Tags.GetActuator(TagNames.RunLamp));
        PlcWinCheck("the main window's force selector says the same", Main.Hud.ForceSelection(TagNames.RunLamp) == 1);
        bench.RefreshLive();
        LiveRow? row = PlcWinRow(bench, "IO.oRunLamp");
        PlcWinCheck($"the row shows the value of the program, the forced value of the tag and says (force) ('{PlcWinCell(bench, "IO.oRunLamp", 2)}' / '{PlcWinCell(bench, "IO.oRunLamp", 4)}')",
            row is { Value: "TRUE", TagValue: "FALSE", Forced: true } && PlcWinCell(bench, "IO.oRunLamp", 4).Contains("(force)", StringComparison.Ordinal)
            && !bench.LiveReleaseButton.Disabled);
        PlcWinGo(PlcWinLiveFirst + 1, 3);
    }

    private void PlcWinLiveForced()
    {
        PlcWorkbench bench = PlcBench;
        string cell = Main.Hud.IoCellText(TagNames.RunLamp, 5);
        PlcWinCheck($"the tag table of the main window shows (force) for the lamp ('{cell}')", cell.Contains("(force)", StringComparison.Ordinal));

        int drawn = PlcBench.ViewOf(Main.PlcProject.Main)!.Declaration.LiveLayer?.Drawn ?? -1;
        GD.Print($"SELFTEST plcwin live labels drawn on screen: {drawn} (headless={PlcWinHeadless})");
        PlcWinCheck("with a display the 3 labels of the declaration are drawn on screen", PlcWinHeadless || drawn == 3);
        if (_screenshotPath is not null)
        {
            string path = System.IO.Path.ChangeExtension(_screenshotPath, null) + "_plcwin_live" + System.IO.Path.GetExtension(_screenshotPath);
            Error error = PlcWin.GetTexture().GetImage().SavePng(path);
            GD.Print($"SELFTEST screenshot {path}: {error}");
        }

        // Release with the button.
        bench.SelectLive("IO.oRunLamp");
        bench.LiveReleaseButton.EmitSignal(BaseButton.SignalName.Pressed);
        PlcWinCheck("Loslaten releases the tag: no force in the store and none in the selector",
            !Main.Tags.Snapshot().Single(t => t.Name == TagNames.RunLamp).Forced && Main.Hud.ForceSelection(TagNames.RunLamp) == 0);
        PlcWinCheck("the row is not forced any more and the button is off", PlcWinRow(bench, "IO.oRunLamp") is { Forced: false } && bench.LiveReleaseButton.Disabled);

        // The belt must be on, and the step at transport, or "the belt stops in the next tick" proves nothing.
        _pwlStarted = Time.GetTicksMsec();
        PlcWinGo(PlcWinLiveFirst + 2, 1);
    }

    private void PlcWinLiveWrite()
    {
        PlcWorkbench bench = PlcBench;
        EmbeddedPlcLink link = Main.PlcSession.Link!;
        bool ready = Main.Tags.GetActuator(TagNames.Conveyor) && Equals(link.Program.Get("bRun"), true) && Convert.ToInt64(link.Program.Get("nStep")) == 0;
        if (!ready && Time.GetTicksMsec() - _pwlStarted < 60_000)
        {
            return;
        }

        PlcWinCheck("the belt is on and bRun is TRUE before the write", ready);
        Main.Sim.Pause();
        _pwlScans = link.Program.Scans;
        bench.RefreshLive();

        // The double click on bRun asks for a value to write (not to force); a bad one says why, a good one waits for the scan.
        bool opened = PlcWinLiveOpen(bench, "bRun");
        PlcWinCheck("a double click on a variable of the program asks for a value to write", opened && !bench.LiveWriteButton.Disabled && bench.LiveForceButton.Disabled);
        bench.ValueEdit.Text = "maybe";
        bench.ValueDialog!.EmitSignal(ConfirmationDialog.SignalName.Confirmed);
        PlcWinCheck("a text that is no BOOL keeps the question open", bench.ValueDialog.Visible && bench.ValueErrorText.Length > 0 && link.Program.Pending.Count == 0);
        bench.ValueEdit.Text = "FALSE";
        bench.ValueDialog.EmitSignal(ConfirmationDialog.SignalName.Confirmed);
        PlcWinCheck("FALSE closes the question", !bench.ValueDialog.Visible);

        // Nothing has been scanned yet: the write is waiting.
        LiveRow? row = PlcWinRow(bench, "bRun");
        PlcWinCheck($"the write waits: the program has {link.Program.Pending.Count} waiting, bRun is still TRUE, the belt still on, no scan ran",
            link.Program.Pending.Count == 1 && Equals(link.Program.Get("bRun"), true) && Main.Tags.GetActuator(TagNames.Conveyor) && link.Program.Scans == _pwlScans);
        PlcWinCheck($"the table shows TRUE → FALSE for bRun ('{PlcWinCell(bench, "bRun", 2)}')",
            row is { Pending: "FALSE", Value: "TRUE" } && PlcWinCell(bench, "bRun", 2).Contains("→", StringComparison.Ordinal) && PlcWinCell(bench, "bRun", 2).Contains("FALSE", StringComparison.Ordinal));

        Main.Sim.Step();
        PlcWinGo(PlcWinLiveFirst + 3, 6);
    }

    private void PlcWinLiveStepped()
    {
        PlcWorkbench bench = PlcBench;
        EmbeddedPlcLink link = Main.PlcSession.Link!;
        bench.RefreshLive();
        PlcWinCheck($"one Step is one scan ({_pwlScans} → {link.Program.Scans})", link.Program.Scans == _pwlScans + 1 && Main.Sim.State == SimState.Paused);
        PlcWinCheck("the scan took the write: bRun is FALSE, nothing is waiting", Equals(link.Program.Get("bRun"), false) && link.Program.Pending.Count == 0);
        PlcWinCheck("the belt tag is off in that tick: the conveyor stands still", !Main.Tags.GetActuator(TagNames.Conveyor));
        PlcWinCheck("the table says FALSE and no arrow", PlcWinCell(bench, "bRun", 2) == "FALSE" && PlcWinRow(bench, "bRun") is { Pending: null });

        // Let the line drain: a box that was pushed counts in the lane a little later than the counter.
        Main.Sim.Run();
        _pwlStarted = Time.GetTicksMsec();
        PlcWinGo(PlcWinWatchFirst, 1);          // plan 67: the labels in the body; its last phase goes on to PlcWinLiveFirst + 4
    }

    private void PlcWinLiveDrain()
    {
        PlcWorkbench bench = PlcBench;
        EmbeddedPlcLink link = Main.PlcSession.Link!;
        long sorted = Convert.ToInt64(link.Program.Get("nSorted"));
        if (sorted != LaneRemover.HighCount && Time.GetTicksMsec() - _pwlStarted < 60_000)
        {
            return;
        }

        bench.RefreshLive();
        string cell = PlcWinCell(bench, "nSorted", 2);
        PlcWinCheck($"the counter in the table ({cell}) is the number of high boxes in the lane ({LaneRemover.HighCount})",
            sorted == LaneRemover.HighCount && LaneRemover.HighCount > 0 && cell == LaneRemover.HighCount.ToString(System.Globalization.CultureInfo.InvariantCulture));
        PouView view = bench.ViewOf(Main.PlcProject.Main)!;
        PlcWinCheck("the label in the declaration says the same", view.Declaration.LiveLabels.Values.Any(l => l.Text == "= " + cell));

        // A declaration that was typed over since the load has no labels: the lines are those of the other text.
        string declaration = view.Declaration.Text;
        PlcWinType(view.Declaration, "(* a note *)\n" + declaration);
        bench.RefreshLive();
        PlcWinCheck("a declaration that changed since the load has no labels", view.Declaration.LiveLabels.Count == 0);
        PlcWinType(view.Declaration, declaration);
        bench.RefreshLive();
        PlcWinCheck("typed back, the labels come back", view.Declaration.LiveLabels.Count == 3);

        // A division by zero: FOUT, with the message, the line and what the values were.
        PlcWinType(view.Declaration, "VAR\n    nZero : INT;\n    nR : INT;\nEND_VAR");
        PlcWinType(view.Body, "nR := 10;\nnR := nR / nZero;");
        bool loaded = bench.LoadAndStart();
        PlcWinCheck("the program with a division is loaded and runs", loaded && Main.PlcState == PlcRunState.Run);
        _pwlStarted = Time.GetTicksMsec();
        PlcWinGo(PlcWinLiveFirst + 5, 2);
    }

    private void PlcWinLiveFaultWait()
    {
        if (Main.PlcState != PlcRunState.Fault && Time.GetTicksMsec() - _pwlStarted < 20_000)
        {
            return;
        }

        PlcWinCheck("the PLC went to FOUT", Main.PlcState == PlcRunState.Fault);
        PlcWinGo(PlcWinLiveFirst + 6, 4);          // a few frames: the status bar and the table follow
    }

    private void PlcWinLiveFault()
    {
        PlcWorkbench bench = PlcBench;
        PouView view = bench.ViewOf(Main.PlcProject.Main)!;
        bench.RefreshLive();
        IecDiagnostic? fault = bench.Diagnostics.FirstOrDefault(d => d.Code == IecCodes.DivisionByZero);
        PlcWinCheck("the status bar says FOUT with the message of the program",
            fault is not null && bench.PlcStateText == T("plcwin.state.fault", fault.Text));
        PlcWinCheck("the list Meldingen has the message of the division, in the body of PLC_PRG on line 2",
            fault is not null && fault.Origin.Pou == "PLC_PRG" && fault.Origin.Part == IecPart.Body && fault.Origin.Line == 2
            && bench.BottomTabs.GetTabTitle(0) == T("plcwin.messages", bench.Diagnostics.Count));
        PlcWinCheck("the line is marked in the body", view.Body.Marks.ContainsKey(1) && view.Body.Marks[1].Severity == IecSeverity.Error);
        int index = fault is null ? -1 : bench.Diagnostics.ToList().IndexOf(fault);
        view.Body.SetCaretLine(0);
        PlcWinCheck("a click on the message goes to line 2", bench.OpenMessage(index) && view.Body.GetCaretLine() == 1);
        view.Body.EndFlash(1);
        PlcWinUnderlines(view.Body, "FOUT", null);          // plan 74: the picture below shows it
        if (_screenshotPath is not null)
        {
            string path = System.IO.Path.ChangeExtension(_screenshotPath, null) + "_plcwin_fault" + System.IO.Path.GetExtension(_screenshotPath);
            Error error = PlcWin.GetTexture().GetImage().SavePng(path);
            GD.Print($"SELFTEST screenshot {path}: {error}");
        }

        PlcWinCheck("the table still shows what the values were when it stopped, and the labels stay",
            PlcWinCell(bench, "nR", 2) == "10" && view.Declaration.LiveLabels.Count == 2);

        // A stopped program does not scan, so a write would wait for ever: the question does not open and the hint says why.
        bench.SelectLive("nZero");
        bool openedInFault = bench.BeginLiveEdit();
        PlcWinCheck("in FOUT a value cannot be written: no question, the write button is off, the hint says why",
            !openedInFault && bench.LiveWriteButton.Disabled && bench.LiveHintText == T("plcwin.live.faulted") && Main.PlcSession.Link!.Program.Pending.Count == 0);
        bench.SelectLive("IO.oRunLamp");
        PlcWinCheck("forcing a tag is still possible in FOUT", !bench.LiveForceButton.Disabled);

        // After typing the line is no longer certain: the message stays, the mark goes.
        PlcWinType(view.Body, "(* note *)\n" + view.Body.Text);
        bench.Check();
        PlcWinCheck("typed over since the load: the message stays in the list but the line is not marked",
            bench.Diagnostics.Any(d => d.Code == IecCodes.DivisionByZero) && view.Body.Marks.Count == 0);
        PlcWinType(view.Body, "nR := 10;\nnR := nR / nZero;");
        bench.Check();
        PlcWinCheck("typed back, the mark comes back", view.Body.Marks.ContainsKey(1));

        // Load the sorter again: FOUT is over, the message is gone, and the phases that follow find the sorter in RUN.
        (string declaration, string body) = PlcWinSorter();
        PlcWinType(view.Declaration, declaration);
        PlcWinType(view.Body, body);
        bool loaded = bench.LoadAndStart();
        _pwFirstLink = Main.PlcSession.Link;
        PlcWinCheck("the sorter loads again and runs", loaded && Main.PlcState == PlcRunState.Run);
        PlcWinGo(PlcWinLiveFirst + 7, 4);
    }

    private void PlcWinLiveReloaded()
    {
        PlcWorkbench bench = PlcBench;
        bench.RefreshLive();
        PouView view = bench.ViewOf(Main.PlcProject.Main)!;
        PlcWinCheck("FOUT is gone: no message of the division, no marks, the table is the sorter's again",
            bench.Diagnostics.All(d => d.Code != IecCodes.DivisionByZero) && view.Body.Marks.Count == 0 && bench.LiveRowOf("nSorted") is not null && bench.LiveRowOf("nR") is null);
        PlcWinCheck("plan 74: with no marks the layer of the underlines has stopped drawing and has nothing on screen",
            view.Body.MarkLayer is { } markLayer && !markLayer.IsProcessing() && markLayer.Underlines.Count == 0 && (PlcWinHeadless || markLayer.Drawn == 0));

        // After STOP there is nothing live to see.
        Main.StopPlc();
        bench.RefreshLive();
        PlcWinCheck("after STOP the table is empty and says why, and the labels are gone",
            bench.LiveRows.Count == 0 && bench.LiveHintText == T("plcwin.live.empty") && view.Declaration.LiveLabels.Count == 0 && view.Body.LiveLabels.Count == 0 && bench.LiveValueText("bRun") is null);

        PlcWinLiveDone();
    }

    /// <summary>Back to the loop of plan 64 with the sorter loaded and running; the window closes, the PLC runs on.</summary>
    private void PlcWinLiveDone()
    {
        PlcWindow window = PlcWin;
        PlcWorkbench bench = window.Workbench;
        PouView view = bench.ViewOf(Main.PlcProject.Main)!;
        bool loaded = bench.LoadAndStart();
        _pwFirstLink = Main.PlcSession.Link;
        PlcWinCheck("the sorter is loaded again for the phases that follow", loaded && Main.PlcState == PlcRunState.Run && view.Body.Text.Contains("nSorted", StringComparison.Ordinal));

        // Closing the window does not touch the PLC.
        Main.ClosePlcWindow();
        _pwScansClosed = Main.PlcSession.Link!.Statistics.Exchanges;
        PlcWinGo(14, 30);
    }
}

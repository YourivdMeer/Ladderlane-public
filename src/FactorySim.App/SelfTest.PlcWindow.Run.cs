using System;
using System.Linq;
using FactorySim.App.Ui.Plc;
using FactorySim.Core;
using FactorySim.Core.Plc;
using Godot;
using static FactorySim.App.Tr;

namespace FactorySim.App;

/// <summary>
/// Self-test "plcwin", plan 64 (steps 4 and 7 of the design): the loop. The program of the sorter is typed into the window; <em>Laden en
/// starten</em> (from designing, with another connection open: the question comes first) runs it; Start from the panel in the window;
/// 20 boxes sorted without a fall; the window closes and the PLC runs on; a change is only <em>gewijzigd</em> until it is loaded,
/// and loading resets and runs the new version; Stoppen switches the outputs off and leaves the simulation as it is.
/// </summary>
public partial class SelfTest
{
    private const int PlcWinBoxes = 20;
    private ulong _pwPhaseAt;
    private int _pwFrames;
    private long _pwScansClosed;
    private EmbeddedPlcLink? _pwFirstLink;

    private const string PlcWinMarkerDeclaration = "VAR\n    nMarker : INT := 42;\nEND_VAR";

    private static (string Declaration, string Body) PlcWinSorter()
    {
        string text = System.IO.File.ReadAllText(System.IO.Path.Combine(ProjectSettings.GlobalizePath("res://"), "plc", "voorbeelden", "nl", "sorteren.st"));
        int start = text.IndexOf("\nVAR", StringComparison.Ordinal) + 1;
        int end = text.IndexOf("END_VAR", StringComparison.Ordinal) + "END_VAR".Length;
        return (text[start..end], text[end..].Trim('\r', '\n'));
    }

    private void PlcWinRunSetup()
    {
        Editor.SetDesignMode(true);
        PlcWinCheck("MVP scene opened for the loop", Editor.LoadFrom("res://scenes/mvp_sorting.fsscene.json") is null);
        PlcWindow window = Main.OpenPlcWindow();
        PlcWorkbench bench = window.Workbench;
        PouView view = bench.ViewOf(Main.PlcProject.Main)!;
        (string declaration, string body) = PlcWinSorter();
        PlcWinType(view.Declaration, declaration);
        PlcWinType(view.Body, body);
        PlcWinCheck("the sorter has no messages", bench.Check(true).Count == 0);
        PlcWinCheck("before loading: STOP, nothing runs, the simulation is not running and not changed",
            Main.PlcState == PlcRunState.Stop && !Main.Sim.IsRunning && !Main.PlcSession.IsChangedSinceLoad && Main.Link is null);

        // Another connection is open: the question comes first, and nothing changes while it is open.
        var foreign = FactorySim.Core.Plc.PlcCheck.Compile(new PlcProject(), Main.PlcIoSource().Symbols).Program!;
        Main.ConnectEmbeddedPlc(foreign);
        IPlcLink? other = Main.Link;
        PlcWinCheck("a link that is not the session's is another connection", Main.OtherLinkName is not null);
        bench.LoadButton.EmitSignal(BaseButton.SignalName.Pressed);
        PlcWinCheck("loading with another connection open asks first, and changes nothing",
            bench.LinkDialog is { Visible: true } && ReferenceEquals(Main.Link, other) && Editor.DesignMode && Main.PlcState == PlcRunState.Stop);
        bench.LinkDialog!.EmitSignal(ConfirmationDialog.SignalName.Confirmed);
        bench.LinkDialog.Hide();
        PlcWinCheck("after yes the program is loaded, from designing to simulating, with the simulation running",
            !Editor.DesignMode && Main.PlcState == PlcRunState.Run && Main.Sim.IsRunning && ReferenceEquals(Main.Link, Main.PlcSession.Link)
            && !ReferenceEquals(Main.Link, other));
        _pwFirstLink = Main.PlcSession.Link;
        PlcWinCheck("a cold start: no scan has run yet and nothing is marked changed",
            _pwFirstLink!.Program.Scans == 0 && !Main.PlcSession.IsChangedSinceLoad);
        Main.Sim.SetTimeScale(4);
        _pwFrames = 0;
        PlcWinGo(12, 3);
    }

    private void PlcWinRunStart()
    {
        PlcWindow window = PlcWin;
        PlcWorkbench bench = window.Workbench;
        PlcWinCheck("the status bar says RUN and the Stoppen button is enabled",
            bench.PlcStateText.StartsWith("PLC: RUN", StringComparison.Ordinal) && !bench.StopButton.Disabled);
        PlcWinCheck("the panel of the scene shows in the window: Start, Stop and the run lamp", bench.FixedPanelShown);
        bench.StartPanelButton.EmitSignal(BaseButton.SignalName.ButtonDown);
        _pwFrames = 0;
        PlcWinGo(13, 20);
    }

    private void PlcWinRunSort()
    {
        PlcWorkbench bench = PlcWin.Workbench;
        if (_pwFrames == 0)
        {
            bench.StartPanelButton.EmitSignal(BaseButton.SignalName.ButtonUp);
            _pwPhaseAt = Time.GetTicksMsec();
        }

        _pwFrames++;
        int removed = EndRemover.Count + LaneRemover.Count;
        if (removed < PlcWinBoxes && Time.GetTicksMsec() - _pwPhaseAt < 240_000)
        {
            return;
        }

        PlcWinCheck($"Start from the panel in the window: {removed} boxes sorted", removed >= PlcWinBoxes);
        PlcWinCheck("nothing fell, no high box at the end, no low box in the lane",
            Main.Stats.FallenCount == 0 && EndRemover.HighCount == 0 && LaneRemover.LowCount == 0);
        PlcWinCheck("the PLC is in RUN and has scanned (the simulation at ×4)",
            Main.PlcState == PlcRunState.Run && Main.PlcSession.Link!.Statistics.Exchanges > 100);

        // The live values (plan 66) come next, with the window open; its last phase closes the window and goes on with phase 14.
        PlcWinGo(PlcWinLiveFirst, 2);
    }

    private void PlcWinRunClosed()
    {
        long now = Main.PlcSession.Link!.Statistics.Exchanges;
        PlcWinCheck($"with the window closed the PLC runs on ({_pwScansClosed} → {now} scans)", now > _pwScansClosed && Main.PlcState == PlcRunState.Run);
        PlcWindow window = Main.OpenPlcWindow();
        PouView view = window.Workbench.ViewOf(Main.PlcProject.Main)!;

        // A change while it runs: the old version runs on, the status says so.
        PlcWinType(view.Declaration, PlcWinMarkerDeclaration + "\n" + view.Declaration.Text);
        PlcWinType(view.Body, view.Body.Text + "\nnMarker := nMarker + 1;");
        PlcWinCheck("typing while it runs: still RUN, the loaded program is the old one, the session says changed",
            Main.PlcState == PlcRunState.Run && ReferenceEquals(Main.PlcSession.Link, _pwFirstLink) && Main.PlcSession.IsChangedSinceLoad);
        PlcWinGo(15, 3);
    }

    private void PlcWinRunChanged()
    {
        PlcWorkbench bench = PlcWin.Workbench;
        PlcWinCheck("the status bar says 'gewijzigd, nog niet geladen'", bench.ChangedText == T("plcwin.status.changed"));

        // F5 in the window: reset, load the new version with a cold start, run.
        Main.OpenPlcWindow();
        PlcWinSend(PlcWin, new InputEventKey { PhysicalKeycode = Key.F5, Keycode = Key.F5, Pressed = true });
        EmbeddedPlcLink? link = Main.PlcSession.Link;
        PlcWinCheck("F5 loads the new version: another link, in RUN, the simulation reset and running",
            link is not null && !ReferenceEquals(link, _pwFirstLink) && Main.PlcState == PlcRunState.Run && Main.Sim.IsRunning
            && Main.Sim.SimTime == 0 && Main.CountBoxes().InScene == 0);
        PlcWinCheck("the values are on their start values: nMarker 42, nSorted 0, no scan yet",
            link is not null && (long)link.Program.Get("nMarker")! == 42 && Convert.ToInt64(link.Program.Get("nSorted")) == 0 && link.Program.Scans == 0);
        PlcWinCheck("nothing is changed any more", !Main.PlcSession.IsChangedSinceLoad);
        _pwFrames = 0;
        PlcWinGo(16, 30);
    }

    private void PlcWinRunNew()
    {
        PlcWorkbench bench = PlcWin.Workbench;
        EmbeddedPlcLink? link = Main.PlcSession.Link;
        long marker = link is null ? 0 : (long)link.Program.Get("nMarker")!;
        PlcWinCheck($"the new version runs: nMarker counts scans ({marker})", marker > 42 && marker == 42 + link!.Program.Scans);
        PlcWinCheck("the changed text is gone from the status bar", bench.ChangedText.Length == 0);

        // Stoppen (Shift+F5): STOP, the outputs off, the simulation as it was.
        bool running = Main.Sim.IsRunning;
        PlcWinSend(PlcWin, new InputEventKey { PhysicalKeycode = Key.F5, Keycode = Key.F5, ShiftPressed = true, Pressed = true });
        PlcWinCheck("Shift+F5: STOP, no link, the simulation still runs",
            Main.PlcState == PlcRunState.Stop && Main.Link is null && Main.Sim.IsRunning == running && Main.Sim.IsRunning);
        PlcWinCheck("every output is off (no conveyor, no pusher, no emitter, no run lamp)",
            !Main.Tags.GetActuator(TagNames.Conveyor) && !Main.Tags.GetActuator(TagNames.Pusher) && !Main.Tags.GetActuator(TagNames.Emitter) && !Main.Tags.GetActuator(TagNames.RunLamp));
        _pwFrames = 0;
        // Shift+F5 while the scene has another connection (the session's link is stale) must leave that connection alone.
        var foreignAgain = FactorySim.Core.Plc.PlcCheck.Compile(new PlcProject(), Main.PlcIoSource().Symbols).Program!;
        Main.ConnectEmbeddedPlc(foreignAgain);
        IPlcLink? foreignLink = Main.Link;
        PlcWinSend(PlcWin, new InputEventKey { PhysicalKeycode = Key.F5, Keycode = Key.F5, ShiftPressed = true, Pressed = true });
        PlcWinCheck("Shift+F5 does not touch a connection that is not the session's", ReferenceEquals(Main.Link, foreignLink));
        Main.DisconnectPlc();
        PlcWinGo(17, 20);
    }

    private void PlcWinRunStopped()
    {
        PlcWorkbench bench = PlcWin.Workbench;
        PlcWinCheck("the outputs stay off while stopped, and the status bar says STOP",
            !Main.Tags.GetActuator(TagNames.Conveyor) && bench.PlcStateText == T("plcwin.state.stop") && bench.StopButton.Disabled);

        // The simulation buttons of the window are the calls of the main window.
        bench.PauseButton.EmitSignal(BaseButton.SignalName.Pressed);
        PlcWinCheck("Pauze in the window pauses the simulation of the main window", Main.Sim.State == SimState.Paused);
        bench.RunButton.EmitSignal(BaseButton.SignalName.Pressed);
        PlcWinCheck("Run in the window runs it", Main.Sim.State == SimState.Running);
        bench.PauseButton.EmitSignal(BaseButton.SignalName.Pressed);
        Main.Sim.TakeStep();
        PlcWinSend(PlcWin, new InputEventKey { PhysicalKeycode = Key.F10, Keycode = Key.F10, Pressed = true });
        PlcWinCheck("F10 in the window is a Step while paused", Main.Sim.TakeStep());
        bench.ResetButton.EmitSignal(BaseButton.SignalName.Pressed);
        PlcWinCheck("Reset in the window resets the simulation", Main.Sim.State == SimState.Stopped && Main.Sim.SimTime == 0);

        PlcWinGo(PlcWinIoFirstPhase, 5);             // plan 65: the I/O and the changes of the scene end the test
    }
}

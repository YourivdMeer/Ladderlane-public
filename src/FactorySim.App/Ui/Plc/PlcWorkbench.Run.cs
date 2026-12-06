using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using FactorySim.Core.Localization;
using FactorySim.Core;
using FactorySim.Core.Iec;
using FactorySim.Core.Plc;
using FactorySim.Core.Scenes;
using FactorySim.Core.Tags;
using Godot;
using static FactorySim.App.Tr;

namespace FactorySim.App.Ui.Plc;

/// <summary>
/// Plan 64: the loop in the programming window. <em>Laden en starten</em> (F5), <em>Stoppen</em> (Shift+F5), the simulation buttons
/// (Run, Pauze, Stap on F10, Reset), the operator panel of the scene and the status bar with the state of the PLC and of the simulation.
/// Everything goes through <see cref="IPlcHost"/>, the same calls as the toolbar of the main window.
/// </summary>
public partial class PlcWorkbench
{
    private readonly Label _plcState = new() { Name = "PlcStateLabel" };
    private readonly Label _simState = new() { Name = "SimStateLabel" };
    private readonly Label _changed = new() { Name = "ChangedLabel" };
    private readonly HBoxContainer _fixedBox = new() { Name = "PlcFixedPanel" };
    private readonly VBoxContainer _panelStrip = new() { Name = "PlcPanelStrip" };
    private readonly PanelView _panelView = new() { Name = "PlcPanelView" };
    private readonly ColorRect _runLamp = new() { Name = "PlcRunLamp", CustomMinimumSize = new Vector2(18, 18), SizeFlagsVertical = SizeFlags.ShrinkCenter };
    private ConfirmationDialog? _linkDialog;
    private PanelState? _shownPanel;

    /// <summary>The main window, set by <see cref="Main"/> before the window opens.</summary>
    public IPlcHost? Host { get; set; }

    /// <summary>The button <em>Laden en starten</em> (F5).</summary>
    public Button LoadButton { get; private set; } = null!;

    /// <summary>The button <em>Stoppen</em> (Shift+F5).</summary>
    public Button StopButton { get; private set; } = null!;

    public Button RunButton { get; private set; } = null!;

    public Button PauseButton { get; private set; } = null!;

    public Button StepButton { get; private set; } = null!;

    public Button ResetButton { get; private set; } = null!;

    /// <summary>The buttons Start and Stop of the fixed panel, for the self-test; the strip with the elements of the scene is <see cref="PanelStrip"/>.</summary>
    public Button StartPanelButton { get; private set; } = null!;

    public Button StopPanelButton { get; private set; } = null!;

    /// <summary>The second view of the operator panel of the scene (plan 42), on the same state as the one in the main window.</summary>
    public PanelView PanelStrip => _panelView;

    /// <summary>True while Start, Stop and the run lamp show in this window.</summary>
    public bool FixedPanelShown => _fixedBox.Visible;

    /// <summary>The state of the PLC in the status bar, for the self-test.</summary>
    public string PlcStateText => _plcState.Text;

    /// <summary>The state of the simulation in the status bar, for the self-test.</summary>
    public string SimStateText => _simState.Text;

    /// <summary>The text <em>gewijzigd, nog niet geladen</em>, or empty.</summary>
    public string ChangedText => _changed.Text;

    /// <summary>The question about another connection, while it is open, for the self-test.</summary>
    public ConfirmationDialog? LinkDialog => _linkDialog;

    private void BuildRunTools(HBoxContainer toolbar)
    {
        LoadButton = Shell.MakeButton(T("plcwin.load"), () => LoadAndStart(), T("plcwin.load.tip"));
        LoadButton.Name = "LoadButton";
        toolbar.AddChild(LoadButton);
        StopButton = Shell.MakeButton(T("plcwin.stop"), StopPlc, T("plcwin.stop.tip"));
        StopButton.Name = "StopButton";
        toolbar.AddChild(StopButton);
        toolbar.AddChild(new VSeparator());

        RunButton = Shell.MakeButton("▶ Run", () => Host?.Sim.Run(), T("toolbar.run.tooltip"));
        RunButton.Name = "RunButton";
        toolbar.AddChild(RunButton);
        PauseButton = Shell.MakeButton("⏸ " + T("plcwin.pause"), () => Host?.Sim.Pause(), T("toolbar.pause.tooltip"));
        PauseButton.Name = "PauseButton";
        toolbar.AddChild(PauseButton);
        StepButton = Shell.MakeButton(T("toolbar.step"), () => Host?.Sim.Step(), T("plcwin.step.tip"));
        StepButton.Name = "StepButton";
        toolbar.AddChild(StepButton);
        ResetButton = Shell.MakeButton("⟲ Reset", () => Host?.Sim.Reset(), T("toolbar.reset.tooltip"));
        ResetButton.Name = "ResetButton";
        toolbar.AddChild(ResetButton);

        // The fixed panel of the scene (Start, Stop, run lamp) next to the buttons; the elements of the scene go in a strip below.
        toolbar.AddChild(new VSeparator());
        _fixedBox.AddThemeConstantOverride("separation", 6);
        StartPanelButton = Shell.MakeButton("Start", null, T("toolbar.start.tooltip"));
        StartPanelButton.Name = "StartPanelButton";
        StartPanelButton.ButtonDown += () => Host?.HoldStart(true);
        StartPanelButton.ButtonUp += () => Host?.HoldStart(false);
        _fixedBox.AddChild(StartPanelButton);
        StopPanelButton = Shell.MakeButton("Stop", null, T("toolbar.stop.tooltip"));
        StopPanelButton.Name = "StopPanelButton";
        StopPanelButton.ButtonDown += () => Host?.HoldStop(true);
        StopPanelButton.ButtonUp += () => Host?.HoldStop(false);
        _fixedBox.AddChild(StopPanelButton);
        _runLamp.TooltipText = T("toolbar.runlamp.tooltip");
        _runLamp.Color = new Color(0.20f, 0.22f, 0.25f);
        _fixedBox.AddChild(_runLamp);
        _fixedBox.Visible = false;
        toolbar.AddChild(_fixedBox);

        _panelStrip.AddChild(_panelView);
        _panelStrip.Visible = false;
    }

    private void BuildRunStatus(HBoxContainer status)
    {
        status.AddChild(new VSeparator());
        status.AddChild(_plcState);
        status.AddChild(new VSeparator());
        status.AddChild(_simState);
        _changed.Modulate = Shell.Warn;
        status.AddChild(_changed);
    }

    /// <summary>Compiles, and without errors loads the program with a cold start and starts it: F5 and the button.</summary>
    public bool LoadAndStart(bool confirmed = false)
    {
        if (Host is null || _project is null)
        {
            return false;
        }

        IReadOnlyList<IecDiagnostic> messages = Check(true);
        if (messages.Any(d => d.Severity == IecSeverity.Error))
        {
            return false;
        }

        if (!confirmed && Host.OtherLinkName is { } other)
        {
            AskAboutLink(other);
            return false;
        }

        PlcLoadResult result = Host.LoadAndStart();
        if (!result.Loaded)
        {
            Check(true);         // shows the messages that stopped the load
            return false;
        }

        return true;
    }

    /// <summary>The PLC goes to STOP (Shift+F5 and the button). The simulation stays as it is.</summary>
    public void StopPlc() => Host?.StopPlc();

    private void AskAboutLink(string name)
    {
        if (_linkDialog is null)
        {
            _linkDialog = new ConfirmationDialog
            {
                Name = "LinkDialog",
                Title = T("plcwin.link.title"),
                OkButtonText = T("plcwin.link.ok"),
                CancelButtonText = T("common.cancel"),
            };
            _linkDialog.Confirmed += () => LoadAndStart(confirmed: true);
            AddChild(_linkDialog);
        }

        _linkDialog.DialogText = T("plcwin.link.text", name);
        _linkDialog.PopupCentered();
    }

    private bool HandleRunKey(InputEventKey key)
    {
        switch (key.Keycode)
        {
            case Key.F5 when key.ShiftPressed:
                StopPlc();
                return true;
            case Key.F5:
                LoadAndStart();
                return true;
            case Key.F10:
                Host?.Sim.Step();
                return true;
            default:
                return false;
        }
    }

    public override void _Process(double delta)
    {
        if (Host is not { } host || !IsVisibleInTree())
        {
            return;
        }

        SimController sim = host.Sim;
        bool design = host.InDesignMode;
        RunButton.Disabled = design || sim.IsRunning;
        PauseButton.Disabled = design || !sim.IsRunning;
        StepButton.Disabled = design || sim.State != SimState.Paused;
        ResetButton.Disabled = design;

        PlcRunState state = host.Session.StateOf(host.Link);
        StopButton.Disabled = state == PlcRunState.Stop;
        _plcState.Text = PlcStatusText(host, state);
        _plcState.Modulate = state switch { PlcRunState.Run => Shell.Good, PlcRunState.Fault => new Color(1f, 0.40f, 0.40f), _ => Shell.Muted };
        string simName = T(sim.State switch { SimState.Running => "sim.running", SimState.Paused => "sim.paused", _ => "sim.stopped" });
        _simState.Text = T("plcwin.status.sim", simName, sim.SimTime.ToString("0.0", Strings.Current.Culture));
        _simState.Modulate = sim.IsRunning ? Shell.Good : Shell.Muted;
        _changed.Text = host.Session.IsChangedSinceLoad ? T("plcwin.status.changed") : string.Empty;
        RefreshIoWhenLoaded();                       // plan 65: a successful load makes the marks of the table go away

        // The panel of the scene: a new view whenever the scene made a new state.
        (ScenePanel panel, PanelState panelState) = host.Panel;
        if (!ReferenceEquals(_shownPanel, panelState))
        {
            _shownPanel = panelState;
            _panelView.Rebuild(panel, panelState);
        }

        _fixedBox.Visible = host.FixedPanelVisible;
        _panelStrip.Visible = _panelView.RowCount > 0;
        IReadOnlyList<TagState> tags = host.Tags();
        _panelView.Refresh(tags);
        if (_fixedBox.Visible)
        {
            foreach (TagState tag in tags)
            {
                if (tag.Name == TagNames.RunLamp)
                {
                    _runLamp.Color = tag.EffectiveValue ? Shell.Good : new Color(0.20f, 0.22f, 0.25f);
                }
            }
        }
    }

    private static string PlcStatusText(IPlcHost host, PlcRunState state)
    {
        EmbeddedPlcLink? link = host.Session.Link;
        switch (state)
        {
            case PlcRunState.Run when link is not null:
                LinkStatistics stats = link.Statistics;
                return T("plcwin.state.run", stats.Exchanges.ToString("N0", Strings.Current.Culture), stats.LastExchangeMs.ToString("0.00", Strings.Current.Culture));
            case PlcRunState.Fault when link?.Program.Fault is { } fault:
                return T("plcwin.state.fault", fault.Text);
            default:
                return host.SceneFault.Length > 0 && host.Link is null ? host.SceneFault : T("plcwin.state.stop");     // plan 65: stopped by a change of the scene
        }
    }
}

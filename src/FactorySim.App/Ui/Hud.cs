using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FactorySim.Core;
using FactorySim.Core.Scenes;
using FactorySim.Core.Plc;
using FactorySim.Core.Plc.TestPlc;
using FactorySim.Core.Tags;
using FactorySim.Core.Localization;
using FactorySim.Core.Settings;
using Godot;

namespace FactorySim.App.Ui;

/// <summary>
/// Simulation controls in the toolbar (run/pause/reset, operator buttons, PLC connection) and
/// the bottom panel with two views of the tags: the tag table grouped per part, with live
/// values and force, and the I/O list that shows what every PLC input and output is wired to.
/// </summary>
public partial class Hud : Node
{
    private static readonly Color OffColor = Shell.Muted;
    private static readonly Color DarkLamp = new(0.15f, 0.25f, 0.17f);

    private const int ColName = 0;
    private const int ColValue = 4;
    private const int ColForce = 5;
    private const int IoColValue = 5;

    private readonly Shell _shell;
    private readonly SimController _sim;
    private TagMap _map;
    private TagStore _tags;
    private IReadOnlyList<IoPoint> _points = Array.Empty<IoPoint>();

    private readonly Dictionary<string, TreeItem> _tagRows = new();
    private readonly Dictionary<string, TreeItem> _ioRows = new();
    private readonly Dictionary<string, int> _forces = new();

    /// <summary>Forced number per Int tag, as the store clipped it.</summary>
    private readonly Dictionary<string, int> _forcedNumbers = new();

    private Tree _tagTree = null!;
    private Tree _ioTree = null!;
    private bool _ioEditable;
    private Button _tagsTab = null!;
    private Button _ioTab = null!;
    private Button _traceTab = null!;
    private TraceView _trace = null!;
    private Button _statsTab = null!;
    private StatsView _statsView = null!;
    private Button _collapse = null!;
    private OptionButton _filter = null!;
    private LineEdit _search = null!;
    private Label _exportStatus = null!;
    private Button _itemFilterButton = null!;
    private string? _itemFilter;
    private Label _stateLabel = null!;
    private ColorRect _runLamp = null!;
    private Button _startButton = null!;
    private HBoxContainer _fixedBox = null!;
    private Button _detachButton = null!;
    private PanelWindow? _panelWindow;
    private PanelWindowState? _panelPlace;
    private bool _wantDetached;
    private int _fixedIndex;
    private Button _stopButton = null!;
    private Button _plcButton = null!;
    private PopupPanel _plcPopup = null!;
    private VBoxContainer _plcColumn = null!;
    private Label _linkLabel = null!;
    private LineEdit _hostEdit = null!;
    private SpinBox _portSpin = null!;
    private SpinBox _unitSpin = null!;
    private Button _connectButton = null!;
    private ConfirmationDialog _remoteHostDialog = null!;
    private AcceptDialog _helpDialog = null!;

    /// <summary>The window Help ▾ → Sneltoetsen opens, for the self-test (plan 70: it must fit a window of 800 px high).</summary>
    public AcceptDialog HelpDialog => _helpDialog;

    /// <summary>The window Over (plan 28).</summary>
    public AboutDialog About { get; private set; } = null!;

    /// <summary>Plan 30: the welcome window; the button T("help.welcome") opens it.</summary>
    public WelcomeDialog WelcomeWindow { get; private set; } = null!;

    /// <summary>Plan 30: the button T("help.welcome") in the window of "?" that opens the welcome window again (the toolbar is full).</summary>
    public Button WelcomeButton { get; private set; } = null!;

    /// <summary>The folders the window Over shows; set by Main.</summary>
    public System.Func<IReadOnlyList<AboutDialog.Folder>>? AboutFolders { get; set; }
    private Label _scaleLabel = null!;
    private Button _stepButton = null!;

    public Hud(Shell shell, TagMap map, TagStore tags, SimController sim)
    {
        _shell = shell;
        _map = map;
        _tags = tags;
        _sim = sim;
    }

    /// <summary>Returns the active PLC link, or null.</summary>
    public required Func<IPlcLink?> GetLink { get; init; }

    /// <summary>Name of the scene, for the comment at the top of the exported GVL.</summary>
    public Func<string> SceneName { get; init; } = () => "scene";

    /// <summary>The recording that the tab Trace shows.</summary>
    public TagRecorder Recorder { get; init; } = new();

    /// <summary>The tab Trace, for the self-test.</summary>
    public TraceView Trace => _trace;

    /// <summary>The figures that the tab Cijfers shows.</summary>
    public ProductionStats Stats { get; init; } = new();

    /// <summary>Actuator tags of the driven parts, whose on-time the tab Cijfers shows.</summary>
    public Func<IReadOnlyCollection<string>> DrivenTags { get; init; } = () => Array.Empty<string>();

    /// <summary>The tab Cijfers, for the self-test.</summary>
    public StatsView StatsView => _statsView;

    public required Action<ModbusLinkOptions> ConnectPlc { get; init; }

    public required Action DisconnectPlc { get; init; }

    /// <summary>Starts the built-in test PLC and connects to it (plan 29).</summary>
    public required Action StartTestPlc { get; init; }

    /// <summary>True while the link goes to the built-in test PLC.</summary>
    public required Func<bool> IsTestPlc { get; init; }

    /// <summary>Plan 70: opens the programming window of the built-in PLC, or brings it forward (the PLC is not started by that).</summary>
    public Action OpenPlcProgram { get; init; } = () => { };

    /// <summary>Plan 70: the button <em>PLC-programma</em> (an icon with a tooltip), for the self-test.</summary>
    public Button PlcProgramButton { get; private set; } = null!;

    /// <summary>Plan 70: the third row of the PLC window, <em>Eigen programma (ingebouwde PLC)</em>, for the self-test.</summary>
    public Button PlcProgramRow { get; private set; } = null!;

    /// <summary>The text of the PLC button now, for the self-test.</summary>
    public string PlcButtonText => _plcButton.Text;

    /// <summary>The line in the PLC window under the buttons, for the self-test.</summary>
    public string LinkStatusText => _linkLabel.Text;

    /// <summary>Plan 70: true when the PLC window is at least as high as its content (it has three rows now).</summary>
    public bool PlcPopupFits => PlcPopupHeight() >= (int)Mathf.Ceil(_plcColumn.GetCombinedMinimumSize().Y);

    /// <summary>Plan 35: the menu Help ▾ (Aan de slag, sneltoetsen, Over), for the self-test.</summary>
    public MenuButton HelpMenu { get; private set; } = null!;

    public const int HelpWelcome = 0, HelpShortcuts = 1, HelpAbout = 2;

    /// <summary>The button T("plc.testplc"), for the self-test.</summary>
    public Button TestPlcButton { get; private set; } = null!;

    /// <summary>Raised when a row of a scene item is clicked in one of the tag views, with the item id.</summary>
    public event Action<string>? PartClicked;

    /// <summary>Plan 42: the controls of the operator panel of the scene; clicks go here.</summary>
    public PanelState PanelState { get; private set; } = new(new ScenePanel());

    /// <summary>Plan 42: the view of the operator panel (in the strip under the toolbar), for the self-test.</summary>
    public PanelView PanelView { get; private set; } = null!;

    /// <summary>Plan 42: true while Start, Stop and the run lamp show in the toolbar.</summary>
    public bool FixedButtonsVisible => _startButton.Visible && _stopButton.Visible && _runLamp.Visible;

    /// <summary>True while the operator holds the Start button.</summary>
    public bool StartPressed { get; private set; }

    /// <summary>True while the operator holds the Stop button.</summary>
    public bool StopPressed { get; private set; }

    /// <summary>Plan 64: the Start button of another window (the programming window) is held down or let go.</summary>
    public void HoldStart(bool pressed) => StartPressed = pressed;

    /// <summary>Plan 64: the Stop button of another window is held down or let go.</summary>
    public void HoldStop(bool pressed) => StopPressed = pressed;

    /// <summary>Counters and frame rate, set by the scene every frame.</summary>
    public string Info
    {
        set => _shell.StatusRight.Text = value;
    }

    /// <summary>Tag names in the tag table as it is shown now, after filter and search.</summary>
    public IReadOnlyCollection<string> VisibleTags => _tagRows.Keys;

    /// <summary>Names of the groups in the tag table, in order.</summary>
    public IReadOnlyList<string> Groups { get; private set; } = Array.Empty<string>();

    /// <summary>Rows of the I/O list: (inputs, outputs).</summary>
    public (int Inputs, int Outputs) IoRowCounts { get; private set; }

    /// <summary>Plan 43: true while designing. The cells <i>Adres</i> and <i>PLC-variabele</i> of the I/O list can then be typed in.</summary>
    public bool IoEditable
    {
        get => _ioEditable;
        set
        {
            if (_ioEditable == value)
            {
                return;
            }

            _ioEditable = value;
            RefreshIo();
        }
    }

    /// <summary>A new address was typed in the I/O list: (tag, text). Raised after the event, so the list may be built again.</summary>
    public event Action<string, string>? IoAddressEdited;

    /// <summary>A new variable name was typed in the I/O list: (tag, text).</summary>
    public event Action<string, string>? IoVariableEdited;

    /// <summary>The text of a cell of the I/O list for a tag (column 0 is the address, 2 the PLC variable); empty when the tag is not listed. For the self-test.</summary>
    public string IoCellText(string tag, int column) => _ioRows.TryGetValue(tag, out TreeItem? row) ? row.GetText(column) : string.Empty;

    /// <summary>Whether a cell of the I/O list can be typed in. For the self-test.</summary>
    public bool IoCellEditable(string tag, int column) => _ioRows.TryGetValue(tag, out TreeItem? row) && row.IsEditable(column);

    /// <summary>The colour of a cell of the I/O list; the accent colour for an own address. For the self-test.</summary>
    public Color IoCellColor(string tag, int column) => _ioRows.TryGetValue(tag, out TreeItem? row) ? row.GetCustomColor(column) : default;

    /// <summary>Builds the tables again from the tags, e.g. to put a refused cell back.</summary>
    public void RefreshIo()
    {
        if (IsNodeReady())
        {
            RebuildTrees();
        }
    }

    public override void _Ready()
    {
        // The controls must keep working while the simulation is paused.
        ProcessMode = ProcessModeEnum.Always;

        PanelView = new PanelView();
        _shell.PanelStripContent.AddChild(PanelView);
        UpdatePanelStrip();
        BuildSimulationTools();
        BuildConnectionTools();
        BuildBottomPanel();
        RebuildTrees();

        _sim.StateChanged += _ => UpdateStateLabel();
        _sim.TimeScaleChanged += _ => UpdateStateLabel();
        UpdateStateLabel();
    }

    public override void _Process(double delta)
    {
        UpdateLinkStatus();
        UpdateApiStatus();
        UpdateClock();
        IReadOnlyList<TagState> snapshot = _tags.Snapshot();
        PanelView.Refresh(snapshot);
        foreach (TagState tag in snapshot)
        {
            bool analog = tag.Kind == TagKind.Int;
            bool on = analog ? tag.EffectiveNumber != 0 : tag.EffectiveValue;
            string text = (analog ? AnalogText.Format(tag.EffectiveNumber, tag.Scale, tag.Unit) : on ? T("tag.on") : T("tag.off"))
                + (tag.Forced ? "  (force)" : string.Empty);
            Color colour = tag.Forced ? Shell.Warn : on ? Shell.Good : OffColor;
            if (_tagRows.TryGetValue(tag.Name, out TreeItem? row))
            {
                row.SetText(ColValue, text);
                row.SetCustomColor(ColValue, colour);
            }

            if (_ioRows.TryGetValue(tag.Name, out TreeItem? ioRow))
            {
                ioRow.SetText(IoColValue, text);
                ioRow.SetCustomColor(IoColValue, colour);
            }

            if (tag.Name == TagNames.RunLamp)
            {
                _runLamp.Color = tag.EffectiveValue ? Shell.Good : DarkLamp;
            }
        }
    }

    /// <summary>Shows the tags of another scene: rebuilds both tag views.</summary>
    /// <summary>Plan 42: shows Start, Stop and the run lamp only in a scene that has the three fixed tags.</summary>
    public void SetFixedPanel(bool fixedTags)
    {
        _startButton.Visible = fixedTags;
        _stopButton.Visible = fixedTags;
        _runLamp.Visible = fixedTags;
        if (!fixedTags)
        {
            StartPressed = false;
            StopPressed = false;
        }

        UpdatePanelWindow();
    }

    /// <summary>Plan 42: the button ⧉ (detach the panel, or put it back), for the self-test.</summary>
    public Button DetachButton => _detachButton;

    /// <summary>Plan 42: true while the panel is in a window of its own.</summary>
    public bool PanelDetached => _panelWindow is not null;

    /// <summary>Plan 42: the window of the detached panel, or null.</summary>
    public PanelWindow? PanelWindowNode => _panelWindow;

    private bool PanelHasContent => _startButton.Visible || PanelView.RowCount > 0;

    /// <summary>Plan 42: the panel is shown in the toolbar and the strip, or in its own window.</summary>
    public void TogglePanelWindow()
    {
        if (_panelWindow is null)
        {
            DetachPanel();
        }
        else
        {
            AttachPanel();
        }
    }

    /// <summary>Plan 42: moves the fixed buttons and the rows into a window of their own, at a saved place when there is one.</summary>
    public void DetachPanel()
    {
        if (_panelWindow is not null || !PanelHasContent)
        {
            return;
        }

        var window = new PanelWindow { Title = PanelWindowTitle() };
        AddChild(window);
        _panelWindow = window;
        _fixedIndex = _fixedBox.GetIndex();
        _fixedBox.Reparent(window.FixedHost, false);
        PanelView.Reparent(window.ViewHost, false);
        window.CloseRequested += AttachPanel;
        if (_panelPlace is { } place && DisplayServer.GetName() != "headless")
        {
            var screens = new List<PixelRect>();
            for (int i = 0; i < DisplayServer.GetScreenCount(); i++)
            {
                Vector2I at = DisplayServer.ScreenGetPosition(i);
                Vector2I size = DisplayServer.ScreenGetSize(i);
                screens.Add(new PixelRect(at.X, at.Y, size.X, size.Y));
            }

            int current = DisplayServer.WindowGetCurrentScreen();
            Vector2I mainAt = DisplayServer.ScreenGetPosition(current);
            Vector2I mainSize = DisplayServer.ScreenGetSize(current);
            PixelRect fit = WindowPlacement.Fit(new PixelRect(place.X, place.Y, place.Width, place.Height), screens,
                new PixelRect(mainAt.X, mainAt.Y, mainSize.X, mainSize.Y));
            window.Popup(new Rect2I(fit.X, fit.Y, fit.Width, fit.Height));
        }
        else
        {
            window.PopupCentered();
        }

        _shell.PanelStrip.Visible = false;
        _detachButton.TooltipText = T("panel.attach");
    }

    /// <summary>Plan 42: puts the panel back in the toolbar and the strip, and remembers where the window was.</summary>
    public void AttachPanel()
    {
        if (_panelWindow is null)
        {
            return;
        }

        PanelWindow window = _panelWindow;
        _panelPlace = window.Capture(detached: false);
        _panelWindow = null;
        Node home = _shell.ToolbarSim;
        _fixedBox.Reparent(home, false);
        home.MoveChild(_fixedBox, Math.Min(_fixedIndex, home.GetChildCount() - 1));
        PanelView.Reparent(_shell.PanelStripContent, false);
        window.QueueFree();
        _detachButton.TooltipText = T("panel.detach");
        UpdatePanelStrip();
    }

    /// <summary>Plan 42: the place of the panel window for the settings; null when it never was detached.</summary>
    public PanelWindowState? CapturePanelWindow() => _panelWindow is { } window ? window.Capture(detached: true) : _panelPlace;

    /// <summary>Plan 42: takes the saved panel window; it opens as soon as the scene has something to show.</summary>
    public void RestorePanelWindow(PanelWindowState? state)
    {
        _panelPlace = state;
        _wantDetached = state is { Detached: true };
        UpdatePanelWindow();
    }

    private string PanelWindowTitle() => T("panel.window.title", SceneName());

    private void UpdatePanelWindow()
    {
        if (_detachButton is null)
        {
            return;
        }

        bool content = PanelHasContent;
        _detachButton.Visible = content;
        if (!content && _panelWindow is not null)
        {
            AttachPanel();
        }
        else if (content && _wantDetached && _panelWindow is null)
        {
            _wantDetached = false;
            DetachPanel();
        }

        if (_panelWindow is not null)
        {
            _panelWindow.Title = PanelWindowTitle();
        }
    }

    /// <summary>Plan 42: shows the operator panel of a scene in the strip under the toolbar (not for a scene without elements).</summary>
    public void SetPanel(ScenePanel panel)
    {
        PanelState = new PanelState(panel);
        PanelView.Rebuild(panel, PanelState);
        UpdatePanelStrip();
        UpdatePanelWindow();
    }

    /// <summary>Plan 42: a reset puts the controls of the panel back: buttons released, switches off, knobs on their start value.</summary>
    public void ResetPanel() => PanelState.Reset();

    private void UpdatePanelStrip() => _shell.PanelStrip.Visible = PanelView.RowCount > 0 && _panelWindow is null;

    public void SetTags(TagMap map, TagStore tags, IReadOnlyList<IoPoint> points)
    {
        _map = map;
        _tags = tags;
        _points = points;
        _forces.Clear();
        _forcedNumbers.Clear();
        _itemFilter = null;
        if (IsNodeReady())
        {
            RebuildTrees();
        }

        UpdateTestPlcButton();
    }

    /// <summary>Plan 34: the test PLC only sorts the MVP scene; in any other scene its button is off, with the reason.</summary>
    private void UpdateTestPlcButton()
    {
        if (TestPlcButton is null)
        {
            return;
        }

        TestPlcFit fit = TestPlcFit.Check(_map.Entries);
        TestPlcButton.Disabled = !fit.Fits;
        TestPlcButton.TooltipText = fit.Fits
            ? T("plc.testplc.tooltip")
            : fit.Reason;
    }

    /// <summary>The part whose tags are all that the tables show; null shows everything.</summary>
    public string? ItemFilterId => _itemFilter;

    /// <summary>
    /// Shows only the tags of one part in the tag table and the I/O list, or all of them again for null. A
    /// button next to the filter says which part it is and takes the filter away.
    /// </summary>
    public void ShowOnly(string? itemId)
    {
        _itemFilter = itemId is not null && _points.Any(point => point.ItemId == itemId) ? itemId : null;
        if (IsNodeReady())
        {
            RebuildTrees();
        }
    }

    /// <summary>Sets filter and search text of the tag table.</summary>
    public void SetFilter(TagFilter filter, string search)
    {
        _filter.Selected = (int)filter;
        _search.Text = search;
        RebuildTrees();
    }

    /// <summary>Switches the bottom panel between the tag table and the I/O list.</summary>
    public void ShowIoList(bool io) => ShowTab(io ? 1 : 0);

    /// <summary>Shows the tab Trace in the bottom panel.</summary>
    public void ShowTrace() => ShowTab(2);

    /// <summary>Shows the tab Cijfers in the bottom panel.</summary>
    public void ShowStats() => ShowTab(3);

    /// <summary>The PLC fields of the connection window: host, port and unit ID. Setting them does not connect.</summary>
    public (string Host, int Port, int UnitId) PlcFields
    {
        get => (_hostEdit.Text.Trim(), (int)_portSpin.Value, (int)_unitSpin.Value);
        set
        {
            _hostEdit.Text = value.Host;
            _portSpin.Value = value.Port;
            _unitSpin.Value = value.UnitId;
        }
    }

    /// <summary>The tab shown in the bottom panel: 0 = Tags, 1 = I/O-lijst, 2 = Trace, 3 = Cijfers.</summary>
    public int BottomTab
    {
        get => _ioTab.ButtonPressed ? 1 : _traceTab.ButtonPressed ? 2 : _statsTab.ButtonPressed ? 3 : 0;
        set
        {
            bool collapsed = BottomCollapsed;
            ShowTab(Math.Clamp(value, 0, 3));
            BottomCollapsed = collapsed;
        }
    }

    /// <summary>Whether the bottom panel is folded in; keeps the arrow on the button in step.</summary>
    public bool BottomCollapsed
    {
        get => _shell.BottomCollapsed;
        set
        {
            _shell.BottomCollapsed = value;
            _collapse.Text = value ? "▸" : "▾";
        }
    }

    /// <summary>0 = Tags, 1 = I/O-lijst, 2 = Trace, 3 = Cijfers.</summary>
    private void ShowTab(int tab)
    {
        _tagsTab.SetPressedNoSignal(tab == 0);
        _ioTab.SetPressedNoSignal(tab == 1);
        _traceTab.SetPressedNoSignal(tab == 2);
        _statsTab.SetPressedNoSignal(tab == 3);
        _tagTree.Visible = tab == 0;
        _ioTree.Visible = tab == 1;
        _trace.Visible = tab == 2;
        _statsView.Visible = tab == 3;
        _shell.BottomCollapsed = false;
        _collapse.Text = "▾";
    }

    /// <summary>Keyboard shortcut: force a tag on, or release it if it is already forced.</summary>
    public void ToggleForce(string tagName)
    {
        if (_map.Entries.All(entry => entry.Name != tagName) || IsAnalog(tagName))
        {
            return;
        }

        SetForce(tagName, _forces.GetValueOrDefault(tagName) == 0 ? 2 : 0);
    }

    /// <summary>What the force selector of a tag says now: 0 not forced, 1 forced off, 2 forced on (an Int tag: 1 when forced); for the self-test.</summary>
    public int ForceSelection(string tagName) => _forces.GetValueOrDefault(tagName);

    /// <summary>Forces a bool tag: 0 releases it, 1 forces it off, 2 forces it on. For an Int tag 1 and 2 force 0 and 1.</summary>
    public void SetForce(string tagName, int selection)
    {
        if (IsAnalog(tagName))
        {
            SetForceNumber(tagName, selection == 0 ? null : selection - 1);
            return;
        }

        if (selection == 0)
        {
            _forces.Remove(tagName);
            _tags.Release(tagName);
        }
        else
        {
            _forces[tagName] = selection;
            _tags.Force(tagName, selection == 2);
        }

        if (_tagRows.TryGetValue(tagName, out TreeItem? row))
        {
            row.SetRange(ColForce, selection);
        }

        if ((TagFilter)_filter.Selected == TagFilter.Forced)
        {
            RebuildTrees();
        }
    }

    /// <summary>Forces an Int tag to a number (clipped to its range), or releases it for null.</summary>
    public void SetForceNumber(string tagName, int? number)
    {
        if (!IsAnalog(tagName))
        {
            return;
        }

        if (number is null)
        {
            _forces.Remove(tagName);
            _forcedNumbers.Remove(tagName);
            _tags.Release(tagName);
        }
        else
        {
            _tags.Force(tagName, number.Value);
            _forces[tagName] = 1;
            _forcedNumbers[tagName] = _tags.Snapshot().Single(tag => tag.Name == tagName).ForcedNumber;
        }

        if (_tagRows.TryGetValue(tagName, out TreeItem? row))
        {
            row.SetText(ColForce, ForceText(tagName));
        }

        if ((TagFilter)_filter.Selected == TagFilter.Forced)
        {
            RebuildTrees();
        }
    }

    /// <summary>Releases every force and resets the force selectors.</summary>
    public void ClearForces()
    {
        _tags.ReleaseAll();
        _forces.Clear();
        _forcedNumbers.Clear();
        foreach ((string name, TreeItem row) in _tagRows)
        {
            if (IsAnalog(name))
            {
                row.SetText(ColForce, string.Empty);
            }
            else
            {
                row.SetRange(ColForce, 0);
            }
        }

        if (IsNodeReady() && (TagFilter)_filter.Selected == TagFilter.Forced)
        {
            RebuildTrees();
        }
    }

    // --------------------------------------------------------------- toolbar

    private void BuildSimulationTools()
    {
        HBoxContainer bar = _shell.ToolbarSim;
        bar.AddChild(new VSeparator());
        bar.AddChild(Shell.MakeButton("▶ Run", _sim.Run, T("toolbar.run.tooltip")));
        bar.AddChild(Shell.MakeButton("⏸ Pause", _sim.Pause, T("toolbar.pause.tooltip")));
        bar.AddChild(Shell.MakeButton("⟲ Reset", _sim.Reset, T("toolbar.reset.tooltip")));
        _stateLabel = new Label();      // plan 35: as wide as T("sim.paused"), see FixWidth
        bar.AddChild(_stateLabel);
        FixWidth(_stateLabel, T("sim.running"), T("sim.paused"), T("sim.stopped"));
        bar.AddChild(Shell.MakeButton("«", _sim.Slower, T("toolbar.slower.tooltip")));
        _scaleLabel = new Label { CustomMinimumSize = new Vector2(44.0f, 0.0f), HorizontalAlignment = HorizontalAlignment.Center };
        bar.AddChild(_scaleLabel);
        bar.AddChild(Shell.MakeButton("»", _sim.Faster, T("toolbar.faster.tooltip")));
        _stepButton = Shell.MakeButton(T("toolbar.step"), _sim.Step, T("toolbar.step.tooltip"));
        bar.AddChild(_stepButton);
        bar.AddChild(new VSeparator());

        Button start = Shell.MakeButton("Start", null, T("toolbar.start.tooltip"));
        start.ButtonDown += () => StartPressed = true;
        start.ButtonUp += () => StartPressed = false;
        _fixedBox = new HBoxContainer();
        _fixedBox.AddThemeConstantOverride("separation", 6);
        _fixedBox.AddChild(start);
        _startButton = start;

        Button stop = Shell.MakeButton("Stop", null, T("toolbar.stop.tooltip"));
        stop.ButtonDown += () => StopPressed = true;
        stop.ButtonUp += () => StopPressed = false;
        _fixedBox.AddChild(stop);
        _stopButton = stop;

        _runLamp = new ColorRect
        {
            CustomMinimumSize = new Vector2(18.0f, 18.0f),
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
            TooltipText = T("toolbar.runlamp.tooltip"),
            Color = DarkLamp,
        };
        _fixedBox.AddChild(_runLamp);
        bar.AddChild(_fixedBox);
        _detachButton = Shell.MakeButton("⧉", TogglePanelWindow, T("panel.detach"));
        _detachButton.Visible = false;
        // In the corner of the 3D view, not in the toolbar: there is no room left for it at 1280 px (plan 35).
        _shell.ViewButtons.AddChild(_detachButton);
        bar.AddChild(new VSeparator());

        // Mutes every siren in the scene; they keep flashing.
        Button mute = Shell.MakeButton(T("toolbar.mute"), null, T("toolbar.mute.tooltip"));
        mute.ToggleMode = true;
        mute.Toggled += pressed => FactorySim.App.Parts.Siren.Muted = pressed;
        bar.AddChild(mute);
    }

    private void BuildConnectionTools()
    {
        _plcButton = Shell.MakeButton(T("plc.disconnected"), TogglePlcPopup, T("plc.button.tooltip"));
        _shell.ToolbarRight.AddChild(_plcButton);
        FixWidth(_plcButton, T("plc.disconnected"), T("plc.connected"), T("plc.testplc.state"), T("plc.noconnection"), T("plc.embedded.state"));

        // Plan 70: one icon with the tooltip PLC-programma. The toolbar has no room for it at 1280 px (Dutch texts), so it sits in the
        // corner of the 3D view, next to the button that detaches the panel (design decision 8, the fallback).
        PlcProgramButton = Shell.MakeButton(ProgramIcon, () => OpenPlcProgram(), T("plc.program.tooltip"));
        PlcProgramButton.Name = "PlcProgramButton";
        _shell.ViewButtons.AddChild(PlcProgramButton);

        // Plan 35: one menu instead of the buttons "?" and "Over", so the toolbar fits from 1280 px.
        HelpMenu = new MenuButton { Text = "Help ▾", Flat = false, FocusMode = Control.FocusModeEnum.None, TooltipText = T("help.menu.tooltip") };
        PopupMenu help = HelpMenu.GetPopup();
        help.AddItem(T("help.welcome"), HelpWelcome);
        help.AddItem(T("help.shortcuts"), HelpShortcuts);
        help.AddItem(T("help.about"), HelpAbout);
        help.IdPressed += OnHelpItem;
        BuildLanguageMenu(help);
        _shell.ToolbarRight.AddChild(HelpMenu);

        _plcPopup = new PopupPanel();
        var column = new VBoxContainer { CustomMinimumSize = new Vector2(420.0f, 0.0f) };
        column.AddChild(Shell.Heading(T("plc.heading")));
        var row = new HBoxContainer();
        _hostEdit = new LineEdit { Text = "127.0.0.1", CustomMinimumSize = new Vector2(130.0f, 0.0f), TooltipText = "Host" };
        row.AddChild(_hostEdit);
        _portSpin = new SpinBox { MinValue = 1, MaxValue = 65535, Value = 502, TooltipText = T("plc.port.tooltip") };
        row.AddChild(_portSpin);
        row.AddChild(new Label { Text = "Unit" });
        _unitSpin = new SpinBox { MinValue = 0, MaxValue = 255, Value = 255, TooltipText = T("plc.unit.tooltip") };
        row.AddChild(_unitSpin);
        _connectButton = Shell.MakeButton(T("plc.connect"), OnConnectPressed);
        row.AddChild(_connectButton);
        column.AddChild(row);
        var testRow = new HBoxContainer();
        TestPlcButton = Shell.MakeButton(T("plc.testplc"), StartTestPlc,
            T("plc.testplc.tooltip"));
        testRow.AddChild(TestPlcButton);
        UpdateTestPlcButton();
        testRow.AddChild(new Label { Text = T("plc.testplc.note"), Modulate = OffColor });
        column.AddChild(testRow);
        var programRow = new HBoxContainer();
        PlcProgramRow = Shell.MakeButton(T("plc.program.row"), () =>
        {
            _plcPopup.Hide();
            OpenPlcProgram();
        }, T("plc.program.row.tooltip"));
        programRow.AddChild(PlcProgramRow);
        programRow.AddChild(new Label { Text = T("plc.program.note"), Modulate = OffColor });
        column.AddChild(programRow);
        _linkLabel = new Label
        {
            Modulate = OffColor,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            CustomMinimumSize = new Vector2(400.0f, 44.0f),
        };
        column.AddChild(_linkLabel);
        BuildApiTools(column);
        _plcColumn = column;
        _plcPopup.AddChild(column);
        AddChild(_plcPopup);

        _remoteHostDialog = new ConfirmationDialog
        {
            Title = T("plc.remote.title"),
            DialogText = T("plc.remote.text"),
            OkButtonText = T("plc.remote.ok"),
            CancelButtonText = T("common.cancel"),
        };
        _remoteHostDialog.Confirmed += ConnectWithCurrentSettings;
        AddChild(_remoteHostDialog);

        _helpDialog = new AcceptDialog
        {
            Title = T("help.shortcuts"),
            OkButtonText = T("common.close"),
        };
        // Plan 70: the text grew with the programming window, so it scrolls instead of making the window taller than a window of 800 px.
        var shortcutsText = new Label { Text = T("help.shortcuts.text") };
        var shortcutsScroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        shortcutsScroll.AddChild(shortcutsText);
        shortcutsScroll.CustomMinimumSize = new Vector2(Mathf.Ceil(shortcutsText.GetCombinedMinimumSize().X) + 28.0f, 480.0f);
        _helpDialog.AddChild(shortcutsScroll);
        AddChild(_helpDialog);
        WelcomeButton = _helpDialog.AddButton(T("help.welcome"), right: false, "welcome");
        WelcomeButton.Name = "WelcomeButton";
        WelcomeButton.TooltipText = T("help.welcome.tooltip");
        _helpDialog.CustomAction += action =>
        {
            if (action == "welcome")
            {
                _helpDialog.Hide();
                WelcomeWindow.PopupCentered();
            }
        };

        About = new AboutDialog(() => AboutFolders?.Invoke() ?? System.Array.Empty<AboutDialog.Folder>());
        AddChild(About);

        WelcomeWindow = new WelcomeDialog();
        AddChild(WelcomeWindow);
    }

    private void TogglePlcPopup()
    {
        if (_plcPopup.Visible)
        {
            _plcPopup.Hide();
            return;
        }

        Vector2 corner = _plcButton.GetGlobalRect().End;
        _plcPopup.Popup(new Rect2I((int)corner.X - 440, (int)corner.Y + 6, 440, PlcPopupHeight()));
    }

    /// <summary>The height of the PLC window: 270 px, or more when the rows need it.</summary>
    private int PlcPopupHeight() => Math.Max(270, (int)Mathf.Ceil(_plcColumn.GetCombinedMinimumSize().Y) + 24);

    private const string ProgramIcon = "⌨";

    private void OnConnectPressed()
    {
        if (GetLink() is not null)
        {
            DisconnectPlc();
            return;
        }

        if (ModbusLinkOptions.IsLoopback(_hostEdit.Text))
        {
            ConnectWithCurrentSettings();
        }
        else
        {
            _remoteHostDialog.PopupCentered();
        }
    }

    private void ConnectWithCurrentSettings()
    {
        ConnectPlc(new ModbusLinkOptions
        {
            Host = _hostEdit.Text.Trim(),
            Port = (int)_portSpin.Value,
            UnitId = (byte)_unitSpin.Value,
        });
    }

    /// <summary>Plan 36: the languages found in lang/; the app sets it.</summary>
    public Func<IReadOnlyList<LanguageFile>> Languages { get; init; } = () => Array.Empty<LanguageFile>();

    /// <summary>Plan 36: the language the next start uses.</summary>
    public Func<string> ChosenLanguage { get; init; } = () => Strings.Current.Active;

    /// <summary>Plan 36: remembers a language and returns the message to show.</summary>
    public Func<string, string> ChooseLanguage { get; init; } = _ => string.Empty;

    /// <summary>Plan 36: the submenu Taal of Help ▾, for the self-test.</summary>
    public PopupMenu LanguageMenu { get; private set; } = null!;

    private AcceptDialog _languageDialog = null!;

    private void BuildLanguageMenu(PopupMenu help)
    {
        LanguageMenu = new PopupMenu { Name = "LanguageMenu" };
        IReadOnlyList<LanguageFile> languages = Languages();
        for (int i = 0; i < languages.Count; i++)
        {
            LanguageMenu.AddRadioCheckItem(languages[i].Name, i);
            LanguageMenu.SetItemMetadata(i, languages[i].Code);
        }

        LanguageMenu.AboutToPopup += MarkChosenLanguage;
        LanguageMenu.IdPressed += id => PickLanguage((string)LanguageMenu.GetItemMetadata(LanguageMenu.GetItemIndex((int)id)));
        help.AddSubmenuNodeItem(T("language.menu"), LanguageMenu);
        MarkChosenLanguage();

        _languageDialog = new AcceptDialog { Title = T("language.title"), OkButtonText = T("common.close") };
        AddChild(_languageDialog);
    }

    private void MarkChosenLanguage()
    {
        string chosen = ChosenLanguage();
        for (int i = 0; i < LanguageMenu.ItemCount; i++)
        {
            LanguageMenu.SetItemChecked(i, (string)LanguageMenu.GetItemMetadata(i) == chosen);
        }
    }

    /// <summary>Plan 36: picks a language (the self-test calls it); it applies after a restart.</summary>
    public string PickLanguage(string code)
    {
        string message = ChooseLanguage(code);
        MarkChosenLanguage();
        _languageDialog.DialogText = message;
        _languageDialog.PopupCentered();
        return message;
    }

    /// <summary>What an item of Help ▾ does; the self-test calls it with the id.</summary>
    public void OnHelpItem(long id)
    {
        switch (id)
        {
            case HelpWelcome:
                WelcomeWindow.PopupCentered();
                break;
            case HelpShortcuts:
                _helpDialog.PopupCentered();
                break;
            case HelpAbout:
                About.PopupCentered();
                break;
        }
    }

    /// <summary>
    /// Plan 35: a control whose text changes gets the width of its widest text, so the toolbar does not grow
    /// (and push the side panels out) when, say, T("plc.noconnection") appears.
    /// </summary>
    private static void FixWidth(Control control, params string[] texts)
    {
        string before = control is Button b ? b.Text : ((Label)control).Text;
        float widest = control.CustomMinimumSize.X;
        foreach (string text in texts)
        {
            SetText(control, text);
            widest = Mathf.Max(widest, control.GetCombinedMinimumSize().X);
        }

        SetText(control, before);
        control.CustomMinimumSize = new Vector2(Mathf.Ceil(widest), control.CustomMinimumSize.Y);
    }

    private static void SetText(Control control, string text)
    {
        if (control is Button button)
        {
            button.Text = text;
        }
        else
        {
            ((Label)control).Text = text;
        }
    }

    private void UpdateLinkStatus()
    {
        IPlcLink? link = GetLink();
        _connectButton.Text = link is null ? T("plc.connect") : T("plc.disconnect");
        if (link is null)
        {
            _plcButton.Text = T("plc.disconnected");
            _plcButton.Modulate = Colors.White;
            _linkLabel.Text = T("plc.state.disconnected");
            _linkLabel.Modulate = OffColor;
            return;
        }

        LinkStatistics stats = link.Statistics;
        if (link is EmbeddedPlcLink own)
        {
            // Plan 70: the own program, no exchange with a port: the scans and the time of a scan.
            bool fault = own.Program.IsFaulted;
            _plcButton.Text = T("plc.embedded.state");
            _plcButton.Modulate = fault ? Shell.Warn : Shell.Good;
            _linkLabel.Text = T("plc.state.embedded", fault ? "FOUT" : own.Status == LinkStatus.Connected ? "RUN" : "STOP", stats.Exchanges, stats.AverageExchangeMs);
            _linkLabel.Modulate = fault ? Shell.Warn : Shell.Good;
            return;
        }

        bool test = IsTestPlc();
        if (link.Status == LinkStatus.Connected)
        {
            _plcButton.Text = test ? T("plc.testplc.state") : T("plc.connected");
            _plcButton.Modulate = Shell.Good;
            _linkLabel.Text = (test ? T("plc.state.testplc") : T("plc.state.connected"))
                + T("plc.state.stats", stats.AverageExchangeMs, stats.MaxExchangeMs)
                + T("plc.state.counts", stats.Exchanges, stats.Errors, stats.Reconnects);
            _linkLabel.Modulate = Shell.Good;
        }
        else
        {
            _plcButton.Text = T("plc.noconnection");
            _plcButton.Modulate = Shell.Warn;
            _linkLabel.Text = T("plc.state.retrying", stats.Errors, stats.LastError);
            _linkLabel.Modulate = Shell.Warn;
        }
    }

    private void UpdateStateLabel()
    {
        _stateLabel.Text = _sim.State switch
        {
            SimState.Running => T("sim.running"),
            SimState.Paused => T("sim.paused"),
            _ => T("sim.stopped"),
        };
        _stateLabel.Modulate = _sim.IsRunning ? Shell.Good : OffColor;
        _shell.StatusLeft.Text = T("status.simulation", _stateLabel.Text);
        _shell.StatusLeft.Modulate = _stateLabel.Modulate;
        _scaleLabel.Text = SimController.ScaleLabel(_sim.TimeScale);
        _scaleLabel.Modulate = _sim.TimeScale == 1.0 ? Colors.White : Shell.Warn;
        _stepButton.Disabled = _sim.State != SimState.Paused;
    }

    private void UpdateClock()
    {
        _shell.StatusClock.Text = "t = " + _sim.SimTime.ToString("0.0", Strings.Current.Culture) + " s";
        if (_sim.TimeScale == 1.0)
        {
            _shell.StatusScale.Text = string.Empty;
            return;
        }

        string? warning = _sim.TimeScaleWarning(GetLink()?.Status == LinkStatus.Connected);
        _shell.StatusScale.Text = SimController.ScaleLabel(_sim.TimeScale) + (warning is null ? string.Empty : "  ·  " + warning);
    }

    // ---------------------------------------------------------- bottom panel

    private void BuildBottomPanel()
    {
        HBoxContainer header = _shell.BottomHeader;
        _collapse = Shell.MakeButton("▾", null, T("panel.collapse.tooltip"));
        _collapse.Pressed += () =>
        {
            _shell.BottomCollapsed = !_shell.BottomCollapsed;
            _collapse.Text = _shell.BottomCollapsed ? "▸" : "▾";
        };
        header.AddChild(_collapse);

        _tagsTab = Shell.MakeButton("Tags", () => ShowIoList(false), T("tab.tags.tooltip"));
        _ioTab = Shell.MakeButton(T("tab.io"), () => ShowIoList(true), T("tab.io.tooltip"));
        _tagsTab.ToggleMode = true;
        _traceTab = Shell.MakeButton("Trace", ShowTrace, T("tab.trace.tooltip"));
        _ioTab.ToggleMode = true;
        _traceTab.ToggleMode = true;
        _statsTab = Shell.MakeButton(T("tab.stats"), ShowStats, T("tab.stats.tooltip"));
        _statsTab.ToggleMode = true;
        _tagsTab.ButtonPressed = true;
        header.AddChild(_tagsTab);
        header.AddChild(_ioTab);
        header.AddChild(_traceTab);
        header.AddChild(_statsTab);
        header.AddChild(new VSeparator());

        _filter = new OptionButton { FocusMode = Control.FocusModeEnum.None, TooltipText = T("tags.filter.tooltip") };
        foreach (string name in new[] { T("tags.filter.all"), T("tags.filter.sensors"), T("tags.filter.actuators"), T("tags.filter.forced"), T("tags.filter.analog") })
        {
            _filter.AddItem(name);
        }

        _filter.ItemSelected += _ => RebuildTrees();
        header.AddChild(_filter);

        _search = new LineEdit
        {
            PlaceholderText = T("tags.search.placeholder"),
            CustomMinimumSize = new Vector2(330.0f, 0.0f),
            ClearButtonEnabled = true,
        };
        _search.TextChanged += _ => RebuildTrees();
        header.AddChild(_search);

        _itemFilterButton = Shell.MakeButton(string.Empty, () => ShowOnly(null), T("tags.showall.tooltip"));
        _itemFilterButton.Visible = false;
        header.AddChild(_itemFilterButton);

        // Plan 35: the path of an export is long; it clips with "…" and the tooltip has it whole.
        _exportStatus = new Label
        {
            Modulate = OffColor,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            HorizontalAlignment = HorizontalAlignment.Right,
            ClipText = true,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
            MouseFilter = Control.MouseFilterEnum.Pass,
        };
        header.AddChild(_exportStatus);
        header.AddChild(Shell.MakeButton(T("tags.export.csv"), ExportCsv, T("tags.export.csv.tooltip")));
        header.AddChild(Shell.MakeButton(T("tags.export.gvl"), () => ExportGvl(), T("tags.export.gvl.tooltip")));

        _tagTree = MakeTree(new[] { "Tag", T("col.direction"), "Modbus", T("col.plcvar"), T("col.value"), "Force" },
            new[] { 260, 90, 140, 260, 130, 80 });
        _tagTree.ItemEdited += OnForceEdited;
        _tagTree.ItemSelected += () => OnRowSelected(_tagTree);
        _shell.BottomBody.AddChild(_tagTree);

        _ioTree = MakeTree(new[] { T("col.address"), "Modbus", T("col.plcvar"), T("col.connected"), T("col.signal"), T("col.value") },
            new[] { 150, 150, 260, 280, 150, 130 });
        _ioTree.ItemSelected += () => OnRowSelected(_ioTree);
        _ioTree.ItemEdited += OnIoEdited;
        _ioTree.Visible = false;
        _shell.BottomBody.AddChild(_ioTree);

        _trace = new TraceView(Recorder) { Visible = false };
        _shell.BottomBody.AddChild(_trace);

        _statsView = new StatsView(Stats, DrivenTags) { Visible = false };
        _shell.BottomBody.AddChild(_statsView);
    }

    private void SetExportStatus(string text)
    {
        _exportStatus.Text = text;
        _exportStatus.TooltipText = text;
    }

    private static Tree MakeTree(string[] titles, int[] widths)
    {
        var tree = new Tree
        {
            Columns = titles.Length,
            ColumnTitlesVisible = true,
            HideRoot = true,
            FocusMode = Control.FocusModeEnum.None,
            SelectMode = Tree.SelectModeEnum.Row,
        };
        for (int column = 0; column < titles.Length; column++)
        {
            tree.SetColumnTitle(column, titles[column]);
            tree.SetColumnTitleAlignment(column, HorizontalAlignment.Left);
            tree.SetColumnCustomMinimumWidth(column, widths[column]);
            tree.SetColumnExpand(column, column == 0 || column == 3);
        }

        return tree;
    }

    private void RebuildTrees()
    {
        var filter = (TagFilter)Math.Max(0, _filter.Selected);
        string search = _search.Text;
        IoPoint[] shown = IoList.ForItem(_points, _itemFilter)
            .Where(point => IoList.Matches(point, filter, search, _forces.ContainsKey(point.Tag.Name)))
            .ToArray();
        string? filteredPart = _itemFilter is null ? null : _points.FirstOrDefault(point => point.ItemId == _itemFilter)?.Part;
        _itemFilterButton.Visible = filteredPart is not null;
        _itemFilterButton.Text = filteredPart is null ? string.Empty : T("tags.onlypart", filteredPart);

        // Tag table: one group per part, in scene order.
        _tagTree.Clear();
        _tagRows.Clear();
        TreeItem root = _tagTree.CreateItem();
        var groups = new List<string>();
        foreach (IGrouping<string, IoPoint> group in shown.GroupBy(point => point.ItemId ?? string.Empty))
        {
            IoPoint first = group.First();
            groups.Add(first.Part);
            TreeItem head = _tagTree.CreateItem(root);
            head.SetText(ColName, first.Part);
            head.SetText(2, group.Count() == 1 ? T("tags.one") : T("tags.many", group.Count()));
            head.SetCustomColor(2, OffColor);
            head.SetText(3, first.AssetName ?? T("tags.simgroup"));
            head.SetCustomColor(3, OffColor);
            head.SetMetadata(ColName, first.ItemId ?? string.Empty);
            head.SetSelectable(ColForce, false);
            foreach (IoPoint point in group)
            {
                TreeItem row = _tagTree.CreateItem(head);
                row.SetText(ColName, point.Tag.Name);
                row.SetTooltipText(ColName, point.Tag.Description ?? point.Tag.Name);
                row.SetText(1, point.Tag.Direction == TagDirection.Sensor ? "→ PLC" : "← PLC");
                row.SetText(2, IoList.ModbusText(point.Tag));
                if (point.Tag.OwnAddress == true)
                {
                    row.SetCustomColor(2, Shell.Accent);                 // plan 43: an address the user chose
                    row.SetTooltipText(2, T("props.ports.own.tooltip"));
                }

                row.SetText(3, point.Tag.Variable ?? string.Empty);
                if (point.Tag.OwnVariable == true)
                {
                    row.SetCustomColor(3, Shell.Accent);
                    row.SetTooltipText(3, T("props.ports.own.tooltip"));
                }

                if (point.Tag.IsAnalog)
                {
                    // A number field: a number forces the tag, an empty field releases it.
                    row.SetCellMode(ColForce, TreeItem.TreeCellMode.String);
                    row.SetText(ColForce, ForceText(point.Tag.Name));
                    row.SetTooltipText(ColForce, T("tags.force.tooltip"));
                }
                else
                {
                    row.SetCellMode(ColForce, TreeItem.TreeCellMode.Range);
                    row.SetText(ColForce, "–,0,1");
                    row.SetRangeConfig(ColForce, 0.0, 2.0, 1.0);
                    row.SetRange(ColForce, _forces.GetValueOrDefault(point.Tag.Name));
                }

                row.SetEditable(ColForce, true);
                row.SetMetadata(ColName, point.ItemId ?? string.Empty);
                row.SetMetadata(ColForce, point.Tag.Name);
                _tagRows[point.Tag.Name] = row;
            }
        }

        Groups = groups;
        _trace.SetCandidates(shown.Select(point => point.Tag.Name),
            _points.Where(point => point.Tag.IsAnalog).Select(point => point.Tag.Name));

        // I/O list: PLC inputs, then PLC outputs, by address.
        _ioTree.Clear();
        _ioRows.Clear();
        TreeItem ioRoot = _ioTree.CreateItem();
        IoPoint[] inputs = IoList.PlcInputs(shown).ToArray();
        IoPoint[] outputs = IoList.PlcOutputs(shown).ToArray();
        AddIoGroup(ioRoot, T("io.inputs"), T("io.inputs.note"), inputs);
        AddIoGroup(ioRoot, T("io.outputs"), T("io.outputs.note"), outputs);
        IoRowCounts = (inputs.Length, outputs.Length);
    }

    private void AddIoGroup(TreeItem root, string title, string what, IoPoint[] points)
    {
        TreeItem head = _ioTree.CreateItem(root);
        head.SetText(0, title);
        head.SetText(1, points.Length == 1 ? T("io.point.one") : T("io.point.many", points.Length));
        head.SetCustomColor(1, OffColor);
        head.SetText(3, what);
        head.SetCustomColor(3, OffColor);
        head.SetMetadata(0, string.Empty);
        foreach (IoPoint point in points)
        {
            TreeItem row = _ioTree.CreateItem(head);
            row.SetText(0, point.Tag.IecAddress ?? string.Empty);
            row.SetText(1, IoList.ModbusText(point.Tag));
            row.SetText(2, point.Tag.Variable ?? string.Empty);
            row.SetMetadata(1, point.Tag.Name);
            if (_ioEditable)
            {
                // Plan 43: type an address or a name in the cell; empty makes it automatic again.
                row.SetEditable(0, true);
                row.SetEditable(2, true);
                row.SetTooltipText(2, point.Tag.OwnVariable == true ? T("props.ports.own.tooltip") : T("io.variable.tooltip"));
                row.SetTooltipText(0, point.Tag.OwnAddress == true ? T("props.ports.own.tooltip") : T("io.address.tooltip"));
            }

            if (point.Tag.OwnAddress == true)
            {
                row.SetCustomColor(0, Shell.Accent);
            }

            if (point.Tag.OwnVariable == true)
            {
                row.SetCustomColor(2, Shell.Accent);
            }

            row.SetText(3, point.AssetName is null ? point.Part : $"{point.Part}  ({point.AssetName})");
            row.SetText(4, point.Signal.Length > 0
                ? point.Signal
                : point.Tag.IsAnalog ? T("io.signal.number") : point.Tag.Direction == TagDirection.Sensor ? T("io.signal.signal") : T("io.signal.onoff"));
            row.SetMetadata(0, point.ItemId ?? string.Empty);
            _ioRows[point.Tag.Name] = row;
        }
    }

    /// <summary>A cell of the I/O list was typed in (plan 43). The change is raised after this event, because it builds the list again.</summary>
    private void OnIoEdited()
    {
        TreeItem? row = _ioTree.GetEdited();
        if (row is null)
        {
            return;
        }

        int column = _ioTree.GetEditedColumn();
        string tag = row.GetMetadata(1).AsString();
        string text = row.GetText(column).Trim();
        if (tag.Length == 0 || column is not (0 or 2))
        {
            return;
        }

        Callable.From(() =>
        {
            if (column == 0)
            {
                IoAddressEdited?.Invoke(tag, text);
            }
            else
            {
                IoVariableEdited?.Invoke(tag, text);
            }
        }).CallDeferred();
    }

    private void OnForceEdited()
    {
        TreeItem? row = _tagTree.GetEdited();
        if (row is null || _tagTree.GetEditedColumn() != ColForce)
        {
            return;
        }

        string tagName = row.GetMetadata(ColForce).AsString();
        if (IsAnalog(tagName))
        {
            string text = row.GetText(ColForce).Trim();
            if (text.Length == 0 || text == "–" || text == "-")
            {
                SetForceNumber(tagName, null);
            }
            else if (int.TryParse(text, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int number))
            {
                SetForceNumber(tagName, number);
            }
            else
            {
                row.SetText(ColForce, ForceText(tagName));
            }

            return;
        }

        SetForce(tagName, (int)row.GetRange(ColForce));
    }

    private bool IsAnalog(string tagName) => _map.Entries.Any(entry => entry.Name == tagName && entry.IsAnalog);

    /// <summary>Text of the force field of an Int tag: the forced number, or empty.</summary>
    private string ForceText(string tagName) =>
        _forcedNumbers.TryGetValue(tagName, out int number) ? number.ToString(System.Globalization.CultureInfo.InvariantCulture) : string.Empty;

    private void OnRowSelected(Tree tree)
    {
        string itemId = tree.GetSelected()?.GetMetadata(0).AsString() ?? string.Empty;
        if (itemId.Length > 0)
        {
            PartClicked?.Invoke(itemId);
        }
    }

    /// <summary>Writes the I/O list as a GVL in Structured Text to user://IO.gvl.st. Returns the path, or null when it failed.</summary>
    public string? ExportGvl()
    {
        string path = ProjectSettings.GlobalizePath("user://IO.gvl.st");
        try
        {
            File.WriteAllText(path, GvlExport.ToSt(_points, SceneName()));
            SetExportStatus(path);
            return path;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            SetExportStatus(T("export.failed", e.Message));
            return null;
        }
    }

    private void ExportCsv()
    {
        string tagMap = ProjectSettings.GlobalizePath("user://tagmap.csv");
        string ioList = ProjectSettings.GlobalizePath("user://iolist.csv");
        try
        {
            File.WriteAllText(tagMap, _map.ToCsv());
            File.WriteAllText(ioList, IoList.ToCsv(_points));
            SetExportStatus(T("export.csv.done", tagMap));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            SetExportStatus(T("export.failed", e.Message));
        }
    }
}

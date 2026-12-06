using System;
using System.Collections.Generic;
using System.Linq;
using FactorySim.Core.Iec;
using FactorySim.Core.Plc;
using Godot;
using static FactorySim.App.Tr;

namespace FactorySim.App.Ui.Plc;

/// <summary>
/// Plans 61 and 62: everything inside the programming window. A toolbar on top, on the left the tree <em>Project</em>,
/// in the middle the POUs as tabs (declaration above, body below), room for messages and live values at the bottom
/// (empty until they exist) and a status bar. Kept apart from the window so a self-test can also put it in the main
/// window when a second window cannot be made.
/// </summary>
public partial class PlcWorkbench : Control
{
    private const int ProjectMenuEmbedded = 1;

    /// <summary>Seconds without typing before the program is checked (keuze 6 of the design).</summary>
    public const double CheckDelay = 0.5;

    private readonly Dictionary<PlcPou, PouView> _views = new();
    private readonly MenuButton _projectMenu;
    private readonly Tree _tree;
    private readonly TabContainer _pouTabs = new() { Name = "PouTabs", SizeFlagsVertical = SizeFlags.ExpandFill };
    private readonly Label _cursor = new() { Name = "CursorLabel" };
    private TreeItem? _programs;
    private TreeItem? _io;
    private PlcProject? _project;
    private readonly Label _checked = new() { Name = "CheckedLabel" };
    private readonly Tree _messages = new() { Name = "MessagesTree", Columns = 4, HideRoot = true, SizeFlagsVertical = SizeFlags.ExpandFill, ColumnTitlesVisible = true };
    private readonly Godot.Timer _checkTimer = new() { Name = "CheckTimer", OneShot = true, WaitTime = CheckDelay };
    private IReadOnlyList<IecDiagnostic> _diagnostics = Array.Empty<IecDiagnostic>();
    private IReadOnlyList<ExternalSymbol>? _ioSymbols;
    private IReadOnlyList<IecDiagnostic> _ioDiagnostics = Array.Empty<IecDiagnostic>();

    public PlcWorkbench()
    {
        Name = "PlcWorkbench";
        SetAnchorsPreset(LayoutPreset.FullRect);
        var background = new PanelContainer();
        background.SetAnchorsPreset(LayoutPreset.FullRect);
        Content.SizeFlagsVertical = SizeFlags.ExpandFill;
        background.AddChild(Content);
        AddChild(background);

        // Toolbar.
        var toolbar = new HBoxContainer { Name = "PlcToolbar" };
        _projectMenu = new MenuButton { Name = "ProjectMenu", Text = T("plcwin.menu.project") + " ▾", Flat = false };
        PopupMenu popup = _projectMenu.GetPopup();
        BuildSaveMenu(popup);
        popup.AddCheckItem(T("plcwin.menu.embedded"), ProjectMenuEmbedded);
        popup.IdPressed += id =>
        {
            if (id == ProjectMenuEmbedded)
            {
                EmbeddedChosen?.Invoke(!popup.IsItemChecked(popup.GetItemIndex(ProjectMenuEmbedded)));
            }
        };
        toolbar.AddChild(_projectMenu);
        CheckButton = Shell.MakeButton(T("plcwin.check"), () => Check(), T("plcwin.check.tip"));
        CheckButton.Name = "CheckButton";
        toolbar.AddChild(CheckButton);
        BuildRunTools(toolbar);
        Content.AddChild(toolbar);
        Content.AddChild(_panelStrip);

        // Tree, POU tabs and the place for messages and live values.
        var split = new HSplitContainer { Name = "PlcSplit", SizeFlagsVertical = SizeFlags.ExpandFill };
        _tree = new Tree { Name = "ProjectTree", HideRoot = true, CustomMinimumSize = new Vector2(190, 0), SelectMode = Tree.SelectModeEnum.Single };
        _tree.ItemSelected += OnTreeSelected;
        split.AddChild(_tree);

        var right = new VSplitContainer { Name = "PlcRight", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        BuildCenter(right);                  // plan 65: the bar with the I/O changes, the POU tabs, and the I/O table
        BottomTabs = new TabContainer { Name = "BottomTabs", CustomMinimumSize = new Vector2(0, 150) };
        _messages.SetColumnTitle(0, string.Empty);
        _messages.SetColumnTitle(1, T("plcwin.col.pou"));
        _messages.SetColumnTitle(2, T("plcwin.col.line"));
        _messages.SetColumnTitle(3, T("plcwin.col.text"));
        _messages.SetColumnExpand(0, false);
        _messages.SetColumnCustomMinimumWidth(0, 28);
        _messages.SetColumnExpand(1, false);
        _messages.SetColumnCustomMinimumWidth(1, 110);
        _messages.SetColumnExpand(2, false);
        _messages.SetColumnCustomMinimumWidth(2, 90);
        _messages.ItemSelected += () =>
        {
            if (_messages.GetSelected() is { } selected && selected.GetMetadata(0).VariantType == Variant.Type.Int)
            {
                OpenMessage(selected.GetMetadata(0).AsInt32());
                _messages.CallDeferred(Tree.MethodName.DeselectAll);   // so a second click on the same row selects again
            }
        };
        BottomTabs.AddChild(_messages);
        ShowMessages();
        BuildLive();
        right.AddChild(BottomTabs);
        AddChild(_checkTimer);
        _checkTimer.Timeout += () => Check();
        split.AddChild(right);
        Content.AddChild(split);

        // Status bar.
        var status = new HBoxContainer { Name = "PlcStatusBar" };
        _cursor.Modulate = Shell.Muted;
        status.AddChild(_cursor);
        _checked.Modulate = Shell.Muted;
        _checked.ClipText = true;                       // plan 65: the longest text gives way when the window is narrow, so the window does not grow
        _checked.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _checked.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        status.AddChild(new VSeparator());
        status.AddChild(_checked);
        BuildRunStatus(status);
        BuildSaveStatus(status);
        Content.AddChild(status);
        ShowCursor(1, 1);
    }

    /// <summary>The layout of the window; below the toolbar and above the status bar come the tree and the tabs.</summary>
    public VBoxContainer Content { get; } = new() { Name = "PlcContent" };

    /// <summary>The button <em>Controleren</em> (F7).</summary>
    public Button CheckButton { get; }

    /// <summary>The I/O variables of the scene as symbols, and the messages about variables that cannot be used; set by <see cref="Main"/>.</summary>
    public Func<(IReadOnlyList<ExternalSymbol> Symbols, IReadOnlyList<IecDiagnostic> Diagnostics)>? IoSource { get; set; }

    /// <summary>The messages of the last check.</summary>
    public IReadOnlyList<IecDiagnostic> Diagnostics => _diagnostics;

    /// <summary>The list of messages, for the self-test.</summary>
    public Tree MessagesTree => _messages;

    /// <summary>The text of the status bar about the last check.</summary>
    public string CheckedText => _checked.Text;

    /// <summary>The place for the tabs <em>Meldingen</em> and <em>Live waarden</em>.</summary>
    public TabContainer BottomTabs { get; }

    /// <summary>The program that is shown, or null.</summary>
    public PlcProject? Project => _project;

    /// <summary>The tab of a POU, for the self-test.</summary>
    public PouView? ViewOf(PlcPou pou) => _views.GetValueOrDefault(pou);

    /// <summary>The text of the status bar that shows the cursor.</summary>
    public string CursorText => _cursor.Text;

    /// <summary>The tree <em>Project</em>.</summary>
    public Tree ProjectTree => _tree;

    /// <summary>The tabs of the POUs.</summary>
    public TabContainer PouTabs => _pouTabs;

    /// <summary>The choice of the menu: true for a floating window in the main window.</summary>
    public event Action<bool>? EmbeddedChosen;

    /// <summary>Shows the choice <em>Venster in het hoofdvenster</em> in the menu.</summary>
    public void SetEmbedded(bool embedded)
    {
        PopupMenu popup = _projectMenu.GetPopup();
        popup.SetItemChecked(popup.GetItemIndex(ProjectMenuEmbedded), embedded);
    }

    /// <summary>Shows this program: the tree and one tab per POU.</summary>
    public void Bind(PlcProject project)
    {
        _project = project;
        _ioSymbols = null;
        _diagnostics = Array.Empty<IecDiagnostic>();
        ShowMessages();
        foreach (PouView view in _views.Values)
        {
            _pouTabs.RemoveChild(view);
            view.QueueFree();
        }

        _views.Clear();
        _tree.Clear();
        TreeItem root = _tree.CreateItem();
        _programs = _tree.CreateItem(root);
        _programs.SetText(0, T("plcwin.tree.programs"));
        _programs.Collapsed = false;
        _programs.SetSelectable(0, false);
        foreach (PlcPou pou in project.Pous)
        {
            TreeItem item = _tree.CreateItem(_programs);
            item.SetText(0, pou.Name);
            item.SetMetadata(0, pou.Name);

            var view = new PouView(pou, () => IoSymbols());
            view.Edited += ScheduleCheck;
            view.CaretMoved += editor => ShowCursor(editor.GetCaretLine() + 1, editor.GetCaretColumn() + 1);
            _views[pou] = view;
            _pouTabs.AddChild(view);
            _pouTabs.SetTabTitle(_pouTabs.GetTabCount() - 1, TabTitle(pou));
        }

        _io = _tree.CreateItem(root);
        _io.SetText(0, T("plcwin.tree.io"));
        _io.Collapsed = false;
        _io.SetSelectable(0, false);
        TreeItem ioItem = _tree.CreateItem(_io);
        ioItem.SetText(0, "IO");
        ioItem.SetMetadata(0, "IO");
        ShowCursor(1, 1);
        BindIo();
    }

    /// <summary>The title of a tab: name, kind and language, for example <c>PLC_PRG · programma · ST</c>.</summary>
    public static string TabTitle(PlcPou pou) =>
        $"{pou.Name} · {T("plcwin.kind.program")} · {T("plcwin.lang.st")}";

    private void OnTreeSelected()
    {
        if (_project is null || _tree.GetSelected() is not { } item || item.GetMetadata(0).AsString() is not { Length: > 0 } name)
        {
            return;
        }

        bool ioChosen = ReferenceEquals(item.GetParent(), _io);        // plan 65: IO opens the table, a POU the tabs
        ShowIoTable(ioChosen);
        if (ioChosen)
        {
            return;
        }

        for (int i = 0; i < _project.Pous.Count; i++)
        {
            if (_project.Pous[i].Name == name)
            {
                _pouTabs.CurrentTab = i;
            }
        }
    }

    /// <summary>F7 checks the program, F5 loads and starts it, Shift+F5 stops it and F10 is a Step; in this window only.</summary>
    public override void _Input(InputEvent @event)
    {
        if (@event is InputEventKey { Pressed: true, Echo: false, Keycode: Key.F7 })
        {
            Check();
            GetViewport().SetInputAsHandled();
        }
        else if (@event is InputEventKey { Pressed: true, Echo: false } saveKey && HandleSaveKey(saveKey))
        {
            GetViewport().SetInputAsHandled();
        }
        else if (@event is InputEventKey { Pressed: true, Echo: false } key && HandleRunKey(key))
        {
            GetViewport().SetInputAsHandled();
        }
    }

    /// <summary>Checks again after half a second without typing.</summary>
    public void ScheduleCheck()
    {
        _checkTimer.Start(CheckDelay);
    }

    /// <summary>The I/O variables of the scene as symbols; built once and again at every <see cref="Check"/> from the button or F7.</summary>
    private IReadOnlyList<ExternalSymbol> IoSymbols()
    {
        if (_ioSymbols is null)
        {
            RefreshIo();
        }

        return _ioSymbols!;
    }

    private void RefreshIo()
    {
        if (IoSource is null)
        {
            _ioSymbols = Array.Empty<ExternalSymbol>();
            _ioDiagnostics = Array.Empty<IecDiagnostic>();
            return;
        }

        (_ioSymbols, _ioDiagnostics) = IoSource();
    }

    /// <summary>
    /// <em>Controleren</em>: compiles the program with the compiler of C1 and shows the messages: marks in the editors, the list at the
    /// bottom and a line in the status bar. Nothing is loaded or started. Returns the messages.
    /// </summary>
    public IReadOnlyList<IecDiagnostic> Check(bool refreshIo = false)
    {
        if (_project is null)
        {
            return Array.Empty<IecDiagnostic>();
        }

        _checkTimer.Stop();
        if (refreshIo || _ioSymbols is null)
        {
            RefreshIo();
        }

        var all = new List<IecDiagnostic>(_ioDiagnostics);
        all.AddRange(PlcCheck.Run(_project, _ioSymbols!));
        all.AddRange(FaultMessages());
        _diagnostics = all;
        foreach (PouView view in _views.Values)
        {
            view.Declaration.ClearMarks();
            view.Body.ClearMarks();
        }

        foreach (IecDiagnostic diagnostic in all.Where(d => PlcCheck.HasPlace(d) && !IsStaleFault(d)))
        {
            PouView? view = _views.Values.FirstOrDefault(v => v.Pou.Name == diagnostic.Origin.Pou);
            view?.Editor(diagnostic.Origin.Part).Mark(
                diagnostic.Origin.Line - 1, diagnostic.Origin.Column - 1, diagnostic.Origin.Length, diagnostic.Severity, diagnostic.Text);
        }

        ShowMessages();
        return all.Where(d => !IsFault(d)).ToList();     // what the program says; a fault of an earlier run must not stop loading it again
    }

    private void ShowMessages()
    {
        _messages.Clear();
        TreeItem root = _messages.CreateItem();
        for (int i = 0; i < _diagnostics.Count; i++)
        {
            IecDiagnostic d = _diagnostics[i];
            TreeItem item = _messages.CreateItem(root);
            item.SetMetadata(0, i);
            item.SetText(0, d.Severity == IecSeverity.Error ? "●" : d.Severity == IecSeverity.Warning ? "▲" : "i");
            item.SetCustomColor(0, d.Severity == IecSeverity.Error ? new Color(1f, 0.40f, 0.40f) : d.Severity == IecSeverity.Warning ? Shell.Warn : Shell.Accent);
            item.SetTooltipText(0, T(d.Severity == IecSeverity.Error ? "plcwin.sev.error" : d.Severity == IecSeverity.Warning ? "plcwin.sev.warning" : "plcwin.sev.info"));
            bool place = PlcCheck.HasPlace(d);
            item.SetText(1, place ? d.Origin.Pou! : T("plcwin.msg.io"));
            item.SetText(2, place ? $"{T(d.Origin.Part == IecPart.Declaration ? "plcwin.part.declaration" : "plcwin.part.body")} {d.Origin.Line}:{d.Origin.Column}" : string.Empty);
            item.SetText(3, d.Text);
            item.SetTooltipText(3, d.Text);
        }

        int index = BottomTabs.GetTabIdxFromControl(_messages);
        if (index >= 0)
        {
            BottomTabs.SetTabTitle(index, T("plcwin.messages", _diagnostics.Count));
        }

        int errors = _diagnostics.Count(d => d.Severity == IecSeverity.Error);
        int warnings = _diagnostics.Count(d => d.Severity == IecSeverity.Warning);
        _checked.Text = _diagnostics.Count == 0 ? T("plcwin.status.ok") : T("plcwin.status.counts", errors, warnings, _diagnostics.Count - errors - warnings);
    }

    /// <summary>
    /// What a click on a message does: opens the POU, puts the cursor on the line and column in the declaration or the body, and lets the
    /// line light up. A message without a place in a POU (about the I/O variables of the scene) does nothing. Returns true when it jumped.
    /// </summary>
    public bool OpenMessage(int index)
    {
        if (index < 0 || index >= _diagnostics.Count || !PlcCheck.HasPlace(_diagnostics[index]))
        {
            return false;
        }

        IecOrigin origin = _diagnostics[index].Origin;
        ShowIoTable(false, deselect: true);          // plan 65: the jump goes to the POU, also when the I/O table was open
        for (int i = 0; i < _pouTabs.GetTabCount(); i++)
        {
            if (_pouTabs.GetTabControl(i) is PouView view && view.Pou.Name == origin.Pou)
            {
                _pouTabs.CurrentTab = i;
                view.Editor(origin.Part).GoTo(origin.Line - 1, origin.Column - 1);
                return true;
            }
        }

        return false;
    }

    private void ShowCursor(int line, int column) => _cursor.Text = T("plcwin.status.cursor", line, column);
}

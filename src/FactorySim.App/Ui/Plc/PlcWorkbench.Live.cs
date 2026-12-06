using System;
using System.Collections.Generic;
using System.Linq;
using FactorySim.Core.Iec;
using FactorySim.Core.Plc;
using FactorySim.Core.Tags;
using Godot;
using static FactorySim.App.Tr;

namespace FactorySim.App.Ui.Plc;

/// <summary>
/// Plan 66: the tab <em>Live waarden</em>. All variables of the program and of the I/O with name, type and value, ten times a second while a
/// program is loaded; a value after every line of the declaration; writing a value (it applies at the start of the next scan) and forcing
/// the tag of an I/O variable; and the message and the marked line when the program stopped itself (FOUT). Nothing here looks at the scene:
/// the rows come from <see cref="LiveValues"/>, the force goes through <see cref="IPlcLiveHost"/>.
/// </summary>
public partial class PlcWorkbench
{
    /// <summary>Seconds between two updates of the table.</summary>
    public const double LiveInterval = 0.1;

    private const int ColName = 0;
    private const int ColType = 1;
    private const int ColValue = 2;
    private const int ColTag = 3;
    private const int ColTagValue = 4;

    private static readonly Color BadColour = new(1f, 0.40f, 0.40f);

    private readonly VBoxContainer _liveBox = new() { Name = "LiveBox" };
    private readonly Tree _live = new() { Name = "LiveTree", Columns = 5, HideRoot = true, ColumnTitlesVisible = true, SizeFlagsVertical = SizeFlags.ExpandFill, SelectMode = Tree.SelectModeEnum.Single };
    private readonly Label _liveHint = new() { Name = "LiveHint" };
    private readonly Godot.Timer _liveTimer = new() { Name = "LiveTimer", WaitTime = LiveInterval, Autostart = true };
    private readonly Dictionary<int, TreeItem> _liveItems = new();
    private Button _liveWrite = null!;
    private Button _liveForce = null!;
    private Button _liveRelease = null!;
    private ConfirmationDialog? _valueDialog;
    private Label _valueText = null!;
    private Label _valueError = null!;
    private LineEdit _valueEdit = null!;
    private EmbeddedPlcLink? _liveLink;
    private IReadOnlyList<LiveRow> _liveRows = Array.Empty<LiveRow>();
    private IecDiagnostic? _shownFault;
    private LiveRow? _valueRow;
    private bool _valueForce;
    private string _liveNote = string.Empty;

    /// <summary>Raised after every update of the table, also when it was cleared. The table of the I/O variables takes its live value from <see cref="LiveValueText"/>.</summary>
    public event Action? LiveRefreshed;

    /// <summary>The table, for the self-test.</summary>
    public Tree LiveTree => _live;

    /// <summary>The lines of the table now.</summary>
    public IReadOnlyList<LiveRow> LiveRows => _liveRows;

    public Button LiveWriteButton => _liveWrite;

    public Button LiveForceButton => _liveForce;

    public Button LiveReleaseButton => _liveRelease;

    /// <summary>The small question for a value, or null before it was ever asked.</summary>
    public ConfirmationDialog? ValueDialog => _valueDialog;

    public LineEdit ValueEdit => _valueEdit;

    /// <summary>The text under the field of the question, with what is wrong with the value.</summary>
    public string ValueErrorText => _valueError.Text;

    /// <summary>The text beside the buttons: why there is nothing to see, or a note about the selected line.</summary>
    public string LiveHintText => _liveHint.Text;

    /// <summary>The index of the tab <em>Live waarden</em>.</summary>
    public int LiveTabIndex => BottomTabs.GetTabIdxFromControl(_liveBox);

    /// <summary>The line of a variable by its name (<c>bRun</c>, <c>IO.iStart</c>; not case-sensitive), or null.</summary>
    public LiveRow? LiveRowOf(string name) => _liveRows.FirstOrDefault(r => r.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// The live value of a variable in IEC notation, or null while there is no program or no such variable. This is the one call the table of the
    /// I/O variables needs for its column with the live value; <see cref="LiveRefreshed"/> says when to ask again.
    /// </summary>
    public string? LiveValueText(string name) => LiveRowOf(name)?.Value;

    /// <summary>The text of a cell of the table, for the self-test.</summary>
    public string LiveCell(string name, int column) =>
        LiveRowOf(name) is { } row && _liveItems.TryGetValue(row.Slot, out TreeItem? item) ? item.GetText(column) : string.Empty;

    /// <summary>Selects the line of a variable in the table.</summary>
    public bool SelectLive(string name)
    {
        if (LiveRowOf(name) is not { } row || !_liveItems.TryGetValue(row.Slot, out TreeItem? item))
        {
            return false;
        }

        item.Select(ColName);
        UpdateLiveButtons();
        return true;
    }

    private void BuildLive()
    {
        var tools = new HBoxContainer { Name = "LiveTools" };
        _liveWrite = Shell.MakeButton(T("plcwin.live.write"), () => BeginLiveEdit(false), T("plcwin.live.write.tip"));
        _liveWrite.Name = "LiveWriteButton";
        _liveForce = Shell.MakeButton(T("plcwin.live.force"), () => BeginLiveEdit(true), T("plcwin.live.force.tip"));
        _liveForce.Name = "LiveForceButton";
        _liveRelease = Shell.MakeButton(T("plcwin.live.release"), ReleaseSelectedLive, T("plcwin.live.release.tip"));
        _liveRelease.Name = "LiveReleaseButton";
        tools.AddChild(_liveWrite);
        tools.AddChild(_liveForce);
        tools.AddChild(_liveRelease);
        _liveHint.Modulate = Shell.Muted;
        _liveHint.Text = T("plcwin.live.empty");
        _liveHint.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _liveHint.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        tools.AddChild(_liveHint);
        _liveBox.AddChild(tools);

        string[] titles = { "plcwin.live.col.name", "plcwin.live.col.type", "plcwin.live.col.value", "plcwin.live.col.tag", "plcwin.live.col.tagvalue" };
        for (int column = 0; column < titles.Length; column++)
        {
            _live.SetColumnTitle(column, T(titles[column]));
        }

        _live.SetColumnExpand(ColType, false);
        _live.SetColumnCustomMinimumWidth(ColName, 150);
        _live.SetColumnCustomMinimumWidth(ColType, 70);
        _live.SetColumnCustomMinimumWidth(ColValue, 150);
        _live.SetColumnCustomMinimumWidth(ColTag, 110);
        _live.SetColumnCustomMinimumWidth(ColTagValue, 150);
        _live.ItemSelected += () =>
        {
            _liveNote = string.Empty;
            UpdateLiveButtons();
        };
        _live.NothingSelected += UpdateLiveButtons;
        _live.ItemActivated += () => BeginLiveEdit(null);          // a double click
        _liveBox.AddChild(_live);

        BottomTabs.AddChild(_liveBox);
        BottomTabs.SetTabTitle(LiveTabIndex, T("plcwin.live"));
        // The message of a program in FOUT is long; it must not make the whole window wider than it is, so it is cut with dots and the tooltip says all.
        _plcState.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        _plcState.CustomMinimumSize = new Vector2(160, 0);
        _plcState.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _plcState.MouseFilter = MouseFilterEnum.Stop;
        BottomTabs.CustomMinimumSize = new Vector2(0, 210);        // room for the table, not only for a few messages
        BottomTabs.SizeFlagsVertical = SizeFlags.ExpandFill;
        BottomTabs.SizeFlagsStretchRatio = 0.6f;
        AddChild(_liveTimer);
        _liveTimer.Timeout += () =>
        {
            if (IsVisibleInTree())
            {
                RefreshLive();
            }
        };
        UpdateLiveButtons();
    }

    // ---------------------------------------------------------------- the table

    /// <summary>
    /// Brings the table, the labels in the declaration and the message of a stopped program up to date; ten times a second by itself, and at
    /// once when a self-test asks. Without a program in RUN or FOUT the table is empty: after STOP there is nothing live to see.
    /// </summary>
    public void RefreshLive()
    {
        EmbeddedPlcLink? link = null;
        if (Host is { } host && host.Session.StateOf(host.Link) != PlcRunState.Stop)
        {
            link = host.Session.Link;
        }

        UpdateFault();
        _plcState.TooltipText = _plcState.Text;
        if (link is null)
        {
            ClearLive();
            LiveRefreshed?.Invoke();
            return;
        }

        LiveRow[] rows = LiveValues.Build(link, Host!.Tags()).ToArray();
        bool fresh = !ReferenceEquals(link, _liveLink);
        _liveRows = rows;
        if (fresh)
        {
            RebuildLive(link, rows);
            _liveLink = link;
            if (_diagnostics.Count == 0 && BottomTabs.CurrentTab != LiveTabIndex)
            {
                BottomTabs.CurrentTab = LiveTabIndex;        // a program that runs: look at what it does
            }
        }

        UpdateLiveCells(rows);
        UpdateDeclarationLabels(link);
        UpdateBodyLabels(link);
        _liveHint.Text = _liveNote;
        UpdateLiveButtons();
        LiveRefreshed?.Invoke();
    }

    private void ClearLive()
    {
        if (_liveLink is not null || _liveItems.Count > 0)
        {
            _live.Clear();
            _liveItems.Clear();
        }

        _liveLink = null;
        _liveRows = Array.Empty<LiveRow>();
        _liveNote = string.Empty;
        _liveHint.Text = T("plcwin.live.empty");
        foreach (PouView view in _views.Values)
        {
            view.Declaration.SetLiveLabels(null);
            view.Body.SetLiveLabels(null);
        }

        UpdateLiveButtons();
    }

    private void RebuildLive(EmbeddedPlcLink link, IReadOnlyList<LiveRow> rows)
    {
        int? selected = SelectedLiveRow()?.Slot;
        _live.Clear();
        _liveItems.Clear();
        TreeItem root = _live.CreateItem();
        TreeItem? locals = null;
        TreeItem? io = null;
        foreach (LiveRow row in rows)
        {
            TreeItem parent;
            if (row.IsIo)
            {
                parent = io ??= LiveGroup(root, "IO");
            }
            else
            {
                parent = locals ??= LiveGroup(root, link.Program.Name);
            }

            TreeItem item = _live.CreateItem(parent);
            item.SetMetadata(ColName, row.Slot);
            _liveItems[row.Slot] = item;
        }

        if (selected is { } slot && _liveItems.TryGetValue(slot, out TreeItem? again))
        {
            again.Select(ColName);
        }
    }

    private TreeItem LiveGroup(TreeItem root, string name)
    {
        TreeItem group = _live.CreateItem(root);
        group.SetText(ColName, name);
        group.SetCustomColor(ColName, Shell.Muted);
        for (int column = 0; column < _live.Columns; column++)
        {
            group.SetSelectable(column, false);
        }

        return group;
    }

    private void UpdateLiveCells(IReadOnlyList<LiveRow> rows)
    {
        foreach (LiveRow row in rows)
        {
            if (!_liveItems.TryGetValue(row.Slot, out TreeItem? item))
            {
                continue;
            }

            SetCell(item, ColName, row.Name);
            SetCell(item, ColType, row.Type.Name);
            SetCell(item, ColValue, row.Pending is null ? row.Value : $"{row.Value}  → {row.Pending}");
            item.SetCustomColor(ColValue, row.Pending is not null ? Shell.Warn : row.Type.Kind == IecTypeKind.Bool ? (row.IsOn ? Shell.Good : Shell.Muted) : StPalette.Text);
            item.SetTooltipText(ColValue, row.Pending is null ? string.Empty : T("plcwin.live.pending.tip"));
            SetCell(item, ColTag, row.Tag ?? string.Empty);
            SetCell(item, ColTagValue, TagText(row));
            item.SetCustomColor(ColTagValue, row.Forced || row.Clipped ? Shell.Warn : Shell.Muted);
        }
    }

    private static void SetCell(TreeItem item, int column, string text)
    {
        if (item.GetText(column) != text)
        {
            item.SetText(column, text);
        }
    }

    /// <summary>The value of the tag, with <em>(force)</em> while it is forced and <em>afgekapt op 100</em> when the tag cut the value of the program.</summary>
    private static string TagText(LiveRow row)
    {
        if (row.TagValue is null)
        {
            return string.Empty;
        }

        string text = row.Forced ? T("plcwin.live.tag.forced", row.TagValue) : row.TagValue;
        return row.Clipped ? $"{text} ({T("plcwin.live.clipped", row.ClippedTo)})" : text;
    }

    /// <summary>
    /// The value after every line of the declaration. Only while the declaration is the one that was loaded: the lines come from the loaded
    /// program, so a declaration that was changed since would show a value behind the wrong line.
    /// </summary>
    private void UpdateDeclarationLabels(EmbeddedPlcLink link)
    {
        PlcProject? loaded = Host?.Session.Loaded;
        foreach (PouView view in _views.Values)
        {
            bool same = view.Pou.Name == link.Program.Name
                && loaded?.Pous.FirstOrDefault(p => p.Name == view.Pou.Name) is { } was && was.Declaration == view.Pou.Declaration;
            view.Declaration.SetLiveLabels(same ? LiveValues.DeclarationLabels(link.Program) : null);
        }
    }

    // ---------------------------------------------------------------- FOUT

    /// <summary>The message of a program that stopped itself (a division by zero, the watchdog), while it is in FOUT.</summary>
    private IReadOnlyList<IecDiagnostic> FaultMessages() =>
        Host is { } host && host.Session.StateOf(host.Link) == PlcRunState.Fault && host.Session.Link?.Program.Fault is { } fault
            ? new[] { fault }
            : Array.Empty<IecDiagnostic>();

    /// <summary>
    /// The place of a fault comes from the program that was loaded. With another text in the editor since, a mark on that line could be on the
    /// wrong one, so the message stays in the list but the line is not marked.
    /// </summary>
    private bool IsStaleFault(IecDiagnostic diagnostic) =>
        Host is { } host && host.Session.IsChangedSinceLoad && IsFault(diagnostic);

    /// <summary>True for the message of the program that stopped itself; it is in the list <em>Meldingen</em> but is no result of a check.</summary>
    private bool IsFault(IecDiagnostic diagnostic) => FaultMessages().Contains(diagnostic);

    /// <summary>A program that stops during a scan is noticed here, not in a check: the check runs again and takes the message along.</summary>
    private void UpdateFault()
    {
        IecDiagnostic? now = FaultMessages().FirstOrDefault();
        if (!ReferenceEquals(now, _shownFault))
        {
            _shownFault = now;
            Check();
        }
    }

    // ---------------------------------------------------------------- writing and forcing

    private LiveRow? SelectedLiveRow() =>
        _live.GetSelected() is { } item && item.GetMetadata(ColName).VariantType == Variant.Type.Int
            ? _liveRows.FirstOrDefault(r => r.Slot == item.GetMetadata(ColName).AsInt32())
            : null;

    private void UpdateLiveButtons()
    {
        LiveRow? row = SelectedLiveRow();
        _liveWrite.Disabled = row is null || row.IsIo || _liveLink?.Program.CanWrite(row.Slot) != true || _liveLink.Program.IsFaulted;
        _liveForce.Disabled = row is not { IsIo: true, Tag: not null } || Host is not IPlcLiveHost;
        _liveRelease.Disabled = row is not { IsIo: true, Forced: true } || Host is not IPlcLiveHost;
    }

    /// <summary>
    /// A double click, or one of the buttons: asks for a value for the selected variable. A variable of the program is written (it applies at the
    /// start of the next scan); an I/O variable is forced through its tag. <paramref name="force"/> null takes the one that fits the line.
    /// </summary>
    public bool BeginLiveEdit(bool? force = null)
    {
        if (SelectedLiveRow() is not { } row || _liveLink is null)
        {
            return false;
        }

        bool asForce = force ?? row.IsIo;
        if (asForce != row.IsIo || (asForce && (row.Tag is null || Host is not IPlcLiveHost)))
        {
            return false;
        }

        if (!asForce && !_liveLink.Program.CanWrite(row.Slot))
        {
            _liveNote = T("plcwin.live.constant", row.Name);
            _liveHint.Text = _liveNote;
            return false;
        }

        if (!asForce && _liveLink.Program.IsFaulted)
        {
            _liveNote = T("plcwin.live.faulted");        // a stopped program does not scan: the write would wait for ever
            _liveHint.Text = _liveNote;
            return false;
        }

        EnsureValueDialog();
        _valueRow = row;
        _valueForce = asForce;
        _valueDialog!.Title = T(asForce ? "plcwin.live.dialog.force" : "plcwin.live.dialog.write");
        _valueDialog.OkButtonText = T(asForce ? "plcwin.live.dialog.force" : "plcwin.live.dialog.write");
        _valueText.Text = (asForce
                ? T("plcwin.live.dialog.force.text", row.Name, row.Type.Name, row.Tag)
                : T("plcwin.live.dialog.write.text", row.Name, row.Type.Name))
            + "\n" + T("plcwin.live.dialog.example", IecLiteral.Example(row.Type));
        _valueError.Text = string.Empty;
        _valueEdit.Text = asForce ? row.TagValue ?? row.Value : row.Value;
        _valueDialog.PopupCentered(new Vector2I(440, 0));
        _valueEdit.GrabFocus();
        _valueEdit.SelectAll();
        return true;
    }

    private void EnsureValueDialog()
    {
        if (_valueDialog is not null)
        {
            return;
        }

        _valueDialog = new ConfirmationDialog { Name = "ValueDialog", CancelButtonText = T("common.cancel"), DialogHideOnOk = false };
        var box = new VBoxContainer();
        _valueText = new Label { Name = "ValueText", AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(400, 0) };
        _valueEdit = new LineEdit { Name = "ValueEdit" };
        _valueError = new Label { Name = "ValueError", Modulate = BadColour, AutowrapMode = TextServer.AutowrapMode.WordSmart };
        box.AddChild(_valueText);
        box.AddChild(_valueEdit);
        box.AddChild(_valueError);
        _valueDialog.AddChild(box);
        _valueDialog.RegisterTextEnter(_valueEdit);
        _valueDialog.Confirmed += ConfirmValueDialog;
        AddChild(_valueDialog);
    }

    /// <summary>The value was confirmed: a bad value stays in the question, with the message under it; a good one is written or forced and the question closes.</summary>
    private void ConfirmValueDialog()
    {
        if (_valueRow is not { } row)
        {
            return;
        }

        if (!ReferenceEquals(_liveLink, Host?.Session.Link))
        {
            _valueDialog!.Hide();           // another program was loaded meanwhile; its slots are not these
            return;
        }

        IecDiagnostic? error = ApplyLive(row, _valueEdit.Text, _valueForce);
        if (error is not null)
        {
            _valueError.Text = IecMessages.Text(error);
            _valueEdit.GrabFocus();
            return;
        }

        _valueDialog!.Hide();
        RefreshLive();
    }

    /// <summary>
    /// Reads the text as a value of the type of the line and writes it (a variable of the program) or forces the tag (an I/O variable). Returns the
    /// message when the text is no value of that type, and then does nothing.
    /// </summary>
    public IecDiagnostic? ApplyLive(LiveRow row, string text, bool force)
    {
        IecLiteralResult parsed = IecLiteral.Parse(row.Type, text);
        if (!parsed.Ok)
        {
            return parsed.Error;
        }

        if (force)
        {
            if (Host is IPlcLiveHost live && row.Tag is { } tag)
            {
                live.ForceTag(tag, parsed.Value switch { bool on => on ? 1 : 0, long number => number, _ => 0 });
            }
        }
        else
        {
            _liveLink?.Program.Write(row.Slot, parsed.Value!);
        }

        return null;
    }

    /// <summary>Writes a value into a variable of the program by name, as the question does. Returns the message when the text is no good, or null.</summary>
    public IecDiagnostic? WriteLive(string name, string text) =>
        LiveRowOf(name) is { IsIo: false } row && _liveLink?.Program.CanWrite(row.Slot) == true ? ApplyLive(row, text, false) : null;

    /// <summary>Forces the tag of an I/O variable by name, as the question does. Returns the message when the text is no good, or null.</summary>
    public IecDiagnostic? ForceLive(string name, string text) =>
        LiveRowOf(name) is { IsIo: true, Tag: not null } row ? ApplyLive(row, text, true) : null;

    /// <summary>Releases the force of the tag of an I/O variable by name.</summary>
    public void ReleaseLive(string name)
    {
        if (LiveRowOf(name) is { IsIo: true, Tag: { } tag } && Host is IPlcLiveHost live)
        {
            live.ReleaseTag(tag);
            RefreshLive();
        }
    }

    private void ReleaseSelectedLive()
    {
        if (SelectedLiveRow() is { IsIo: true } row)
        {
            ReleaseLive(row.Name);
        }
    }
}

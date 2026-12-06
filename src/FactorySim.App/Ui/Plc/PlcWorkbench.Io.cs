using System;
using System.Collections.Generic;
using System.Linq;
using FactorySim.Core.Iec;
using FactorySim.Core.Plc;
using FactorySim.Core.Scenes;
using Godot;
using static FactorySim.App.Tr;

namespace FactorySim.App.Ui.Plc;

/// <summary>
/// Plan 65: the I/O of the scene in the programming window. <em>IO</em> in the tree opens a table with the variables of the scene (name,
/// type, direction, tag, part and signal); the bar above the editor says what the scene changed since the program was last loaded; a
/// renamed variable is replaced in the program with one click. The table follows every <see cref="IPlcHost.SceneChanged"/>.
/// <para>
/// Plan 66 adds a column with the live value: the columns are the constants below, <see cref="IoRow"/> finds the row of a variable.
/// </para>
/// </summary>
public partial class PlcWorkbench
{
    private const int IoColVariable = 0;
    private const int IoColType = 1;
    private const int IoColDirection = 2;
    private const int IoColTag = 3;
    private const int IoColPart = 4;
    private const int IoColSignal = 5;
    private const int IoColLive = 6;
    private const int IoColChange = 7;
    private const int IoColumns = 8;

    /// <summary>The column of the I/O table that says what changed in the scene (new, gone, renamed, other type); for the self-test.</summary>
    public const int IoChangeColumn = IoColChange;

    /// <summary>The column of the I/O table with the live value of the variable while a program runs (plan 66); for the self-test.</summary>
    public const int IoLiveColumn = IoColLive;

    private readonly Tree _ioTree = new()
    {
        Name = "IoTree",
        Columns = IoColumns,
        HideRoot = true,
        ColumnTitlesVisible = true,
        SelectMode = Tree.SelectModeEnum.Single,
        SizeFlagsVertical = Control.SizeFlags.ExpandFill,
    };

    private readonly VBoxContainer _ioView = new() { Name = "IoView", SizeFlagsVertical = Control.SizeFlags.ExpandFill, Visible = false };
    private readonly Dictionary<string, TreeItem> _ioRows = new(StringComparer.OrdinalIgnoreCase);
    private Button _ioBar = null!;
    private Button _replaceButton = null!;
    private Button _replaceAllButton = null!;
    private IoChangeSet _ioChangesNow = IoChangeSet.Empty;
    private IReadOnlyList<IoVariable> _ioNow = Array.Empty<IoVariable>();
    private IReadOnlyList<IoVariable>? _ioLoadedShown;
    private IPlcHost? _ioHost;

    /// <summary>The table of the I/O variables.</summary>
    public Tree IoTree => _ioTree;

    /// <summary>The bar above the editor: what the scene changed. Shown only while something is marked.</summary>
    public Button IoBar => _ioBar;

    /// <summary>The button <em>Vervang in het programma</em> for the selected row of the table.</summary>
    public Button ReplaceButton => _replaceButton;

    /// <summary>The button that replaces every renamed variable.</summary>
    public Button ReplaceAllButton => _replaceAllButton;

    /// <summary>What the scene changed since the last load, as the table shows it.</summary>
    public IoChangeSet IoChangesNow => _ioChangesNow;

    /// <summary>True while the table shows instead of the POU tabs.</summary>
    public bool IoTableVisible => _ioView.Visible;

    /// <summary>The row of a variable that exists now (found by its full name, <c>IO.iStart</c>), or null.</summary>
    public TreeItem? IoRow(string fullName) => _ioRows.GetValueOrDefault(fullName);

    /// <summary>
    /// The centre of the window: the bar with the changes, the POU tabs and the table, of which one shows. Called by the constructor in the place
    /// where the POU tabs used to go straight into the split.
    /// </summary>
    private void BuildCenter(Container parent)
    {
        var center = new VBoxContainer { Name = "PlcCenter", SizeFlagsVertical = SizeFlags.ExpandFill };

        _ioBar = Shell.MakeButton(string.Empty, () => OpenIoTable(), T("plcwin.io.bar.tip"));
        _ioBar.Name = "IoChangeBar";
        _ioBar.Alignment = HorizontalAlignment.Left;
        _ioBar.Visible = false;
        var tint = new StyleBoxFlat { BgColor = new Color(Shell.Warn, 0.16f), ContentMarginLeft = 10, ContentMarginRight = 10, ContentMarginTop = 4, ContentMarginBottom = 4 };
        var tintHover = new StyleBoxFlat { BgColor = new Color(Shell.Warn, 0.28f), ContentMarginLeft = 10, ContentMarginRight = 10, ContentMarginTop = 4, ContentMarginBottom = 4 };
        foreach (string state in new[] { "normal", "pressed", "focus" })
        {
            _ioBar.AddThemeStyleboxOverride(state, tint);
        }

        _ioBar.AddThemeStyleboxOverride("hover", tintHover);
        foreach (string colour in new[] { "font_color", "font_hover_color", "font_pressed_color" })
        {
            _ioBar.AddThemeColorOverride(colour, Shell.Warn);
        }

        center.AddChild(_ioBar);
        center.AddChild(_pouTabs);

        // The table, with its two buttons above it.
        var tools = new HBoxContainer { Name = "IoTools" };
        tools.AddChild(Shell.Heading(T("plcwin.tree.io")));
        tools.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
        _replaceButton = Shell.MakeButton(T("plcwin.io.replace"), ReplaceSelected, T("plcwin.io.replace.tip"));
        _replaceButton.Name = "ReplaceButton";
        tools.AddChild(_replaceButton);
        _replaceAllButton = Shell.MakeButton(T("plcwin.io.replace.all"), () => ReplaceAllRenamed(), T("plcwin.io.replace.all.tip"));
        _replaceAllButton.Name = "ReplaceAllButton";
        tools.AddChild(_replaceAllButton);
        _ioView.AddChild(tools);

        string[] titles =
        {
            "plcwin.io.col.variable", "plcwin.io.col.type", "plcwin.io.col.dir", "plcwin.io.col.tag",
            "plcwin.io.col.part", "plcwin.io.col.signal", "plcwin.io.col.live", "plcwin.io.col.change",
        };
        for (int column = 0; column < IoColumns; column++)
        {
            _ioTree.SetColumnTitle(column, T(titles[column]));
            _ioTree.SetColumnExpand(column, column == IoColChange);
            _ioTree.SetColumnCustomMinimumWidth(column, column switch { IoColVariable => 140, IoColChange => 150, IoColType => 52, IoColDirection => 58, IoColLive => 70, _ => 90 });
        }

        _ioTree.ItemSelected += UpdateReplaceButtons;
        _ioTree.NothingSelected += UpdateReplaceButtons;
        LiveRefreshed += RefreshIoLive;                // plan 66: the live value of each variable, ten times a second
        _ioTree.ItemActivated += ReplaceSelected;             // a double click does what the button does
        _ioView.AddChild(_ioTree);
        center.AddChild(_ioView);
        parent.AddChild(center);

        // While typing changes the program, the places where an old name is still used change with it.
        _checkTimer.Timeout += () =>
        {
            if (!_ioChangesNow.IsEmpty)
            {
                RefreshIoTable();
            }
        };
        UpdateReplaceButtons();
    }

    public override void _EnterTree() => ListenToHost();

    public override void _ExitTree()
    {
        if (_ioHost is not null)
        {
            _ioHost.SceneChanged -= OnHostSceneChanged;
            _ioHost = null;
        }
    }

    /// <summary>Starts listening to the scene changes of the host; once, for the host the window has.</summary>
    private void ListenToHost()
    {
        if (Host is null || ReferenceEquals(Host, _ioHost))
        {
            return;
        }

        if (_ioHost is not null)
        {
            _ioHost.SceneChanged -= OnHostSceneChanged;
        }

        _ioHost = Host;
        _ioHost.SceneChanged += OnHostSceneChanged;
    }

    /// <summary>The scene was applied: the I/O may have new names, so the table, the bar, the symbols and the messages follow.</summary>
    private void OnHostSceneChanged()
    {
        RefreshIoTable();
        Check(refreshIo: true);
    }

    /// <summary>A new program is shown: the I/O of the last load belongs to it, so the table starts again.</summary>
    private void BindIo()
    {
        ListenToHost();
        ShowIoTable(false);
        RefreshIoTable();
    }

    /// <summary>Shows the table (true) or the POU tabs (false). With <paramref name="deselect"/> the tree forgets its selection, so choosing <em>IO</em> again works.</summary>
    public void ShowIoTable(bool show, bool deselect = false)
    {
        _ioView.Visible = show;
        _pouTabs.Visible = !show;
        if (!show && deselect)
        {
            _tree.DeselectAll();
        }
    }

    /// <summary>The click on the bar, or <em>IO</em> in the tree: the table opens.</summary>
    public void OpenIoTable()
    {
        if (_io is { } group && group.GetChildCount() > 0)
        {
            group.GetChild(0).Select(0);
        }

        ShowIoTable(true);
    }

    /// <summary>
    /// Builds the table and the bar again from the I/O of the scene now and the I/O of the last load. The rows of the variables that exist now
    /// come first, then those that are gone (struck through).
    /// </summary>
    public void RefreshIoTable()
    {
        ListenToHost();
        string? selected = _ioTree.GetSelected()?.GetMetadata(0).AsString();
        _ioTree.Clear();
        _ioRows.Clear();
        TreeItem root = _ioTree.CreateItem();
        _ioNow = Host?.IoVariablesNow ?? Array.Empty<IoVariable>();
        _ioLoadedShown = _project?.LoadedIo;
        _ioChangesNow = _project is null ? IoChangeSet.Empty : IoChanges.Build(_project, _ioLoadedShown, _ioNow);

        foreach (IoVariable variable in _ioNow)
        {
            AddIoRow(root, variable);
        }

        foreach (IoGone gone in _ioChangesNow.Gone)
        {
            AddGoneRow(root, gone);
        }

        if (selected is { Length: > 0 } && _ioRows.TryGetValue(selected, out TreeItem? again))
        {
            again.Select(IoColVariable);
        }

        ShowIoBar();
        UpdateReplaceButtons();
    }

    /// <summary>Refreshes the table when a load changed the I/O the program was loaded against; called every frame by the window.</summary>
    private void RefreshIoWhenLoaded()
    {
        if (!ReferenceEquals(_ioLoadedShown, _project?.LoadedIo))
        {
            RefreshIoTable();
        }
    }

    private void AddIoRow(TreeItem root, IoVariable variable)
    {
        IoMarks marks = _ioChangesNow.MarksOf(variable);
        TreeItem row = _ioTree.CreateItem(root);
        row.SetMetadata(0, variable.FullName);
        row.SetText(IoColVariable, variable.FullName);
        row.SetText(IoColType, variable.Type);
        row.SetText(IoColDirection, T(variable.IsInput ? "plcwin.io.in" : "plcwin.io.out"));
        row.SetText(IoColTag, variable.TagName);
        row.SetText(IoColPart, variable.Point.Part);
        row.SetText(IoColSignal, variable.Signal);
        row.SetText(IoColLive, LiveValueText(variable.FullName) ?? string.Empty);
        if (variable.Error is not null)
        {
            row.SetTooltipText(IoColVariable, variable.Error);
        }

        var change = new List<string>();
        if (marks.IsNew)
        {
            change.Add(T("plcwin.io.new"));
        }

        if (marks.RenamedFrom is { } was)
        {
            change.Add(T("plcwin.io.was", was.FullName));
            IReadOnlyList<IoUse> uses = _ioChangesNow.UsesOfRenamed(variable);
            row.SetTooltipText(IoColChange, uses.Count > 0
                ? T("plcwin.io.replace.row", was.FullName, variable.FullName) + " (" + UsesText(uses) + ")"
                : T("plcwin.io.replace.row", was.FullName, variable.FullName));
        }

        if (marks.TypeFrom is { } before)
        {
            change.Add(T("plcwin.io.type.was", before.Type));
        }

        row.SetText(IoColChange, string.Join(" · ", change));
        if (!marks.IsNone)
        {
            Color colour = marks.IsNew ? Shell.Good : Shell.Warn;
            row.SetCustomColor(IoColVariable, colour);
            row.SetCustomColor(IoColChange, colour);
        }

        _ioRows[variable.FullName] = row;
    }

    /// <summary>
    /// Plan 66: the column with the live value follows the table of <em>Live waarden</em>; empty without a program in RUN or FOUT. A variable
    /// that is gone has no value.
    /// </summary>
    private void RefreshIoLive()
    {
        foreach ((string name, TreeItem row) in _ioRows)
        {
            string value = LiveValueText(name) ?? string.Empty;
            if (row.GetText(IoColLive) != value)
            {
                row.SetText(IoColLive, value);
            }
        }
    }

    private void AddGoneRow(TreeItem root, IoGone gone)
    {
        IoVariable variable = gone.Variable;
        TreeItem row = _ioTree.CreateItem(root);
        row.SetMetadata(0, string.Empty);
        row.SetCellMode(IoColVariable, TreeItem.TreeCellMode.Custom);      // a custom draw callback only runs in this mode
        row.SetText(IoColVariable, variable.FullName);
        row.SetText(IoColType, variable.Type);
        row.SetText(IoColDirection, T(variable.IsInput ? "plcwin.io.in" : "plcwin.io.out"));
        row.SetText(IoColTag, variable.TagName);
        row.SetText(IoColPart, variable.Point.Part);
        row.SetText(IoColSignal, variable.Signal);
        row.SetText(IoColChange, gone.Uses.Count > 0 ? T("plcwin.io.gone.used", UsesText(gone.Uses)) : T("plcwin.io.gone.unused"));
        row.SetTooltipText(IoColChange, row.GetText(IoColChange));
        for (int column = 0; column < IoColumns; column++)
        {
            row.SetCustomColor(column, Shell.Muted);
        }

        row.SetCustomColor(IoColChange, gone.Uses.Count > 0 ? new Color(1f, 0.55f, 0.50f) : Shell.Muted);
        row.SetCustomDrawCallback(IoColVariable, Callable.From<TreeItem, Rect2>(DrawStrikeThrough));
    }

    /// <summary>Draws a line through the name of a variable that is gone; called by the tree while it draws that cell.</summary>
    private void DrawStrikeThrough(TreeItem item, Rect2 rect)
    {
        Font font = _ioTree.GetThemeFont("font");
        int size = _ioTree.GetThemeFontSize("font_size");
        float width = font.GetStringSize(item.GetText(IoColVariable), HorizontalAlignment.Left, -1, size).X;
        float y = rect.Position.Y + rect.Size.Y * 0.5f;
        float left = rect.Position.X + 4;
        RenderingServer.CanvasItemAddLine(_ioTree.GetCustomDrawingCanvasItem(), new Vector2(left, y), new Vector2(left + width, y), Shell.Muted, 1.2f);
    }

    /// <summary>The lines where the program uses a name, as the table says them: <c>12, 30</c>, with the POU in front when there is more than one.</summary>
    private string UsesText(IReadOnlyList<IoUse> uses)
    {
        bool several = _project is { Pous.Count: > 1 };
        IEnumerable<string> groups = uses.GroupBy(use => use.Pou).Select(group =>
        {
            string lines = string.Join(", ", group.Select(use => use.Part == IecPart.Declaration ? T("plcwin.io.used.decl", use.Line) : use.Line.ToString()));
            return several ? group.Key + ": " + lines : lines;
        });
        return string.Join("; ", groups);
    }

    /// <summary>The bar above the editor: <em>De scène is veranderd: 1 nieuw, 1 weg, 1 hernoemd</em>, only while something is marked.</summary>
    private void ShowIoBar()
    {
        IoChangeSet changes = _ioChangesNow;
        var parts = new List<string>();
        if (changes.NewCount > 0)
        {
            parts.Add(T("plcwin.io.n.new", changes.NewCount));
        }

        if (changes.GoneCount > 0)
        {
            parts.Add(T("plcwin.io.n.gone", changes.GoneCount));
        }

        if (changes.RenamedCount > 0)
        {
            parts.Add(T("plcwin.io.n.renamed", changes.RenamedCount));
        }

        if (changes.TypeChangedCount > 0)
        {
            parts.Add(T("plcwin.io.n.type", changes.TypeChangedCount));
        }

        _ioBar.Text = parts.Count == 0 ? string.Empty : T("plcwin.io.bar", string.Join(", ", parts));
        _ioBar.Visible = parts.Count > 0;
    }

    /// <summary>The renames that still change something in the program, optionally only the one of the selected row.</summary>
    private List<(IoVariable Old, IoVariable New)> OpenRenames(IoVariable? only = null) =>
        _ioChangesNow.Diff.Renamed
            .Where(pair => (only is null || ReferenceEquals(pair.New, only)) && _ioChangesNow.UsesOfRenamed(pair.New).Count > 0)
            .ToList();

    private IoVariable? SelectedVariable() =>
        _ioTree.GetSelected() is { } item && item.GetMetadata(0).AsString() is { Length: > 0 } name
            ? _ioNow.FirstOrDefault(variable => string.Equals(variable.FullName, name, StringComparison.OrdinalIgnoreCase))
            : null;

    private void UpdateReplaceButtons()
    {
        IoVariable? selected = SelectedVariable();
        _replaceButton.Disabled = selected is null || OpenRenames(selected).Count == 0;
        _replaceAllButton.Disabled = OpenRenames().Count == 0;
    }

    private void ReplaceSelected()
    {
        if (SelectedVariable() is { } selected)
        {
            ReplaceRenamed(selected.FullName);
        }
    }

    /// <summary>
    /// <em>Vervang in het programma</em> for one variable: the old name (qualified and bare) becomes the new one in every POU, through the
    /// editors, so undo works and the text of the editor and of the POU stay the same. Returns false when the variable was not renamed or its
    /// old name is no longer used.
    /// </summary>
    public bool ReplaceRenamed(string newFullName)
    {
        IoVariable? variable = _ioNow.FirstOrDefault(v => string.Equals(v.FullName, newFullName, StringComparison.OrdinalIgnoreCase));
        return variable is not null && ReplaceInProgram(OpenRenames(variable)) > 0;
    }

    /// <summary>Replaces every renamed variable at once (two names that swap come out right). Returns the number of texts that changed.</summary>
    public int ReplaceAllRenamed() => ReplaceInProgram(OpenRenames());

    private int ReplaceInProgram(List<(IoVariable Old, IoVariable New)> renames)
    {
        if (renames.Count == 0)
        {
            return 0;
        }

        int changed = 0;
        foreach (PouView view in _views.Values)
        {
            changed += Retype(view.Declaration, IoChanges.ReplaceInDeclaration(view.Declaration.Text, renames), text => view.Pou.Declaration = text);
            changed += Retype(view.Body, IoChanges.ReplaceInBody(view.Body.Text, view.Declaration.Text, renames), text => view.Pou.Body = text);
        }

        Check(refreshIo: true);
        RefreshIoTable();
        return changed;
    }

    /// <summary>Puts a new text in an editor as one step that undo takes back, keeps the cursor where it was, and stores it in the POU at once.</summary>
    private static int Retype(StEditor editor, string text, Action<string> store)
    {
        if (editor.Text == text)
        {
            return 0;
        }

        int line = editor.GetCaretLine();
        int column = editor.GetCaretColumn();
        editor.BeginComplexOperation();
        editor.SelectAll();
        editor.InsertTextAtCaret(text);
        editor.EndComplexOperation();
        if (editor.Text != text)
        {
            editor.Text = text;
        }

        editor.Deselect();
        editor.SetCaretLine(Math.Min(line, editor.GetLineCount() - 1));
        editor.SetCaretColumn(Math.Min(column, editor.GetLine(editor.GetCaretLine()).Length));
        store(editor.Text);                      // the signal of the editor comes later in the frame
        editor.Highlighter.Refresh(editor.Text);
        return 1;
    }
}

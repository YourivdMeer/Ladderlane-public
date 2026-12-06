using System;
using System.Collections.Generic;
using System.Linq;
using FactorySim.Core;
using FactorySim.Core.Scenes;
using Godot;
using static FactorySim.App.Tr;

namespace FactorySim.App.Ui;

/// <summary>
/// Plan 42: the window "Bedieningspaneel ontwerpen". The check mark of the fixed tags, the rows of tiles with a + per
/// row, and on the right the settings of the selected tile. All changes go through the editor, so each one is one
/// step for undo; this class only shows the scene and sends the operations.
/// </summary>
public partial class PanelDesigner : AcceptDialog
{
    private static readonly PanelElementKind[] Kinds =
    {
        PanelElementKind.Button, PanelElementKind.Switch, PanelElementKind.Estop,
        PanelElementKind.Lamp, PanelElementKind.Knob, PanelElementKind.Display,
    };

    private readonly Func<Scene> _scene;
    private readonly Func<Func<Scene, string?>, string?> _edit;
    private readonly Func<bool, string?> _setFixed;
    private readonly List<string> _tiles = new();
    private VBoxContainer _rows = null!;
    private VBoxContainer _settings = null!;
    private CheckBox _fixed = null!;
    private MenuButton _newRow = null!;
    private bool _refreshQueued;

    public PanelDesigner(Func<Scene> scene, Func<Func<Scene, string?>, string?> edit, Func<bool, string?> setFixed)
    {
        _scene = scene;
        _edit = edit;
        _setFixed = setFixed;
    }

    /// <summary>The element whose settings show on the right; null when none is selected.</summary>
    public string? SelectedId { get; private set; }

    /// <summary>The ids of the tiles, row by row, for the self-test.</summary>
    public IReadOnlyList<string> TileIds => _tiles;

    /// <summary>True while the check mark of the fixed tags is set.</summary>
    public bool FixedChecked => _fixed.ButtonPressed;

    /// <summary>True when a new row can still be added.</summary>
    public bool NewRowEnabled => !_newRow.Disabled;

    public override void _Ready()
    {
        Title = T("panel.title");
        OkButtonText = T("common.close");
        MinSize = new Vector2I(620, 380);
        var column = new VBoxContainer { CustomMinimumSize = new Vector2(580.0f, 320.0f) };
        _fixed = new CheckBox { Text = T("panel.fixed"), FocusMode = Control.FocusModeEnum.None };
        _fixed.Toggled += on => OnFixed(on);
        column.AddChild(_fixed);
        column.AddChild(new HSeparator());

        var split = new HBoxContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        split.AddThemeConstantOverride("separation", 16);
        _rows = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _rows.AddThemeConstantOverride("separation", 6);
        var scroll = new ScrollContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(360.0f, 240.0f) };
        scroll.AddChild(_rows);
        split.AddChild(scroll);
        _settings = new VBoxContainer { CustomMinimumSize = new Vector2(190.0f, 0.0f) };
        split.AddChild(_settings);
        column.AddChild(split);
        AddChild(column);
        Refresh();
    }

    /// <summary>Opens the window on the current scene.</summary>
    public void Open()
    {
        Refresh();
        PopupCentered();
    }

    /// <summary>Draws the window again after the scene changed (also by undo); one frame later, outside the signal of a control that goes.</summary>
    public void RefreshLater()
    {
        if (!Visible || _refreshQueued)
        {
            return;
        }

        _refreshQueued = true;
        Callable.From(() =>
        {
            _refreshQueued = false;
            Refresh();
        }).CallDeferred();
    }

    /// <summary>Selects a tile; its settings show on the right.</summary>
    public void Select(string? id)
    {
        SelectedId = id;
        Refresh();
    }

    public void Refresh()
    {
        if (_rows is null)
        {
            return;
        }

        Scene scene = _scene();
        ScenePanel panel = scene.Panel;
        if (SelectedId is not null && panel.Find(SelectedId) is null)
        {
            SelectedId = null;
        }

        _fixed.SetPressedNoSignal(scene.PanelFixed);
        Clear(_rows);
        _tiles.Clear();
        int rowCount = panel.Rows.Count;
        for (int r = 0; r < rowCount; r++)
        {
            AddRowLine(panel, r);
        }

        _newRow = new MenuButton { Text = T("panel.addrow"), Flat = false, FocusMode = Control.FocusModeEnum.None };
        FillKindMenu(_newRow.GetPopup(), kind => Add(rowCount, kind));
        _newRow.Disabled = rowCount >= ScenePanel.MaxRows;
        _newRow.TooltipText = _newRow.Disabled ? T("panel.full") : string.Empty;
        _rows.AddChild(_newRow);
        if (rowCount == 0)
        {
            _rows.AddChild(new Label { Text = T("panel.empty"), Modulate = Shell.Muted, AutowrapMode = TextServer.AutowrapMode.WordSmart });
        }

        BuildSettings(panel);
    }

    private void AddRowLine(ScenePanel panel, int row)
    {
        IReadOnlyList<PanelElement> elements = panel.Rows[row];
        var line = new HBoxContainer();
        line.AddThemeConstantOverride("separation", 4);
        var box = new PanelDropBox { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0.0f, 30.0f) };
        box.AddThemeConstantOverride("separation", 4);
        box.Dropped += id => Move(id, row, int.MaxValue);
        for (int i = 0; i < elements.Count; i++)
        {
            PanelElement element = elements[i];
            int index = i;
            var tile = new PanelTile
            {
                ElementId = element.Id,
                Text = $"{KindSymbol(element.Kind)} {element.DisplayLabel}",
                TooltipText = $"{KindName(element.Kind)}: {element.Name}",
                ToggleMode = true,
                ButtonPressed = element.Id == SelectedId,
                FocusMode = Control.FocusModeEnum.None,
            };
            string id = element.Id;
            tile.Pressed += () => Select(id);
            tile.Dropped += dragged => Move(dragged, row, index);
            box.AddChild(tile);
            _tiles.Add(id);
        }

        line.AddChild(box);
        var add = new MenuButton { Text = "+", Flat = false, FocusMode = Control.FocusModeEnum.None };
        FillKindMenu(add.GetPopup(), kind => Add(row, kind));
        add.Disabled = elements.Count >= ScenePanel.MaxPerRow;
        add.TooltipText = add.Disabled ? T("panel.full") : string.Empty;
        line.AddChild(add);
        _rows.AddChild(line);
    }

    private void BuildSettings(ScenePanel panel)
    {
        Clear(_settings);
        PanelElement? element = SelectedId is null ? null : panel.Find(SelectedId);
        if (element is null)
        {
            _settings.AddChild(new Label { Text = T("panel.select"), Modulate = Shell.Muted, AutowrapMode = TextServer.AutowrapMode.WordSmart });
            return;
        }

        string id = element.Id;
        _settings.AddChild(Shell.Heading(KindName(element.Kind)));
        _settings.AddChild(new Label { Text = T("panel.name") });
        var name = new LineEdit { Text = element.Name };
        name.TextSubmitted += text => Apply(scene => scene.RenamePanelElement(id, text, Catalog));
        name.FocusExited += () => Apply(scene => scene.RenamePanelElement(id, name.Text, Catalog), _scene().Panel.Find(id) is { } live && name.Text != live.Name);
        _settings.AddChild(name);
        _settings.AddChild(new Label { Text = T("panel.label") });
        var label = new LineEdit { Text = element.DisplayLabel };
        label.TextSubmitted += text => Apply(scene => scene.SetPanelElementLabel(id, text, Catalog));
        label.FocusExited += () => Apply(scene => scene.SetPanelElementLabel(id, label.Text, Catalog), _scene().Panel.Find(id) is { } live && label.Text != live.DisplayLabel);
        _settings.AddChild(label);

        if (element.HasColor)
        {
            _settings.AddChild(new Label { Text = T("panel.color") });
            var colour = new OptionButton { FocusMode = Control.FocusModeEnum.None };
            foreach (string name2 in PanelColors.All)
            {
                colour.AddItem(ColourName(name2));
            }

            colour.Selected = Array.IndexOf(PanelColors.All.ToArray(), element.EffectiveColor);
            colour.ItemSelected += index => Apply(scene => scene.SetPanelElementColor(id, PanelColors.All[(int)index], Catalog));
            _settings.AddChild(colour);
        }

        if (element.Kind == PanelElementKind.Knob)
        {
            _settings.AddChild(new Label { Text = T("panel.start") });
            var start = new SpinBox { MinValue = 0, MaxValue = KnobLogic.Maximum, Step = KnobLogic.StepSize, Value = element.Start };
            start.ValueChanged += value => Apply(scene => scene.SetPanelElementStart(id, (int)value, Catalog));
            _settings.AddChild(start);
        }

        if (element.Kind == PanelElementKind.Display)
        {
            _settings.AddChild(new Label { Text = T("panel.decimals") });
            var decimals = new SpinBox { MinValue = 0, MaxValue = DisplayText.MaxDecimals, Step = 1, Value = element.Decimals };
            decimals.ValueChanged += value => Apply(scene => scene.SetPanelElementDecimals(id, (int)value, Catalog));
            _settings.AddChild(decimals);
        }

        _settings.AddChild(Shell.MakeButton("✕ " + T("common.delete"), () =>
        {
            Apply(scene => scene.RemovePanelElement(id, Catalog));
        }));
    }

    private AssetCatalog Catalog => _catalogGetter!();

    /// <summary>The catalog that the scene operations need; set by the editor.</summary>
    public Func<AssetCatalog>? CatalogGetter
    {
        get => _catalogGetter;
        set => _catalogGetter = value;
    }

    private Func<AssetCatalog>? _catalogGetter;

    private void OnFixed(bool on)
    {
        _setFixed(on);
        Refresh();
    }

    /// <summary>Adds an element of a kind at the end of a row (row = number of rows starts a new row) and selects it.</summary>
    public string? Add(int row, PanelElementKind kind)
    {
        PanelElement? added = null;
        string? error = _edit(scene => scene.AddPanelElement(row, int.MaxValue, kind, Catalog, out added));
        if (error is null && added is not null)
        {
            SelectedId = added.Id;
        }

        Refresh();
        return error;
    }

    /// <summary>Moves an element to a place in a row; the same operation as dragging a tile.</summary>
    public string? Move(string id, int row, int index)
    {
        ScenePanel panel = _scene().Panel;
        if (index != int.MaxValue)
        {
            // The index counts the row without the element that moves.
            for (int r = 0; r < panel.Rows.Count; r++)
            {
                int at = panel.Rows[r].ToList().FindIndex(element => element.Id == id);
                if (at >= 0)
                {
                    if (r == row && at < index)
                    {
                        index--;
                    }

                    break;
                }
            }
        }

        string? error = _edit(scene => scene.MovePanelElement(id, row, index, Catalog));
        Refresh();
        return error;
    }

    /// <summary>The name field of the selected element, for the self-test.</summary>
    public LineEdit? NameField => FindNameField(_settings);

    private static LineEdit? FindNameField(Node parent) => parent.GetChildCount() > 2 ? parent.GetChild(2) as LineEdit : null;

    private string? Apply(Func<Scene, string?> change, bool when = true)
    {
        if (!when)
        {
            return null;
        }

        string? error = _edit(change);
        RefreshLater();
        return error;
    }

    private void FillKindMenu(PopupMenu popup, Action<PanelElementKind> chosen)
    {
        for (int i = 0; i < Kinds.Length; i++)
        {
            popup.AddItem(KindName(Kinds[i]), i);
        }

        popup.IdPressed += id => chosen(Kinds[id]);
    }

    private static void Clear(Node parent)
    {
        foreach (Node child in parent.GetChildren())
        {
            parent.RemoveChild(child);
            child.QueueFree();
        }
    }

    /// <summary>The name of a kind in the language of the UI.</summary>
    public static string KindName(PanelElementKind kind) => kind switch
    {
        PanelElementKind.Button => T("panel.kind.button"),
        PanelElementKind.Switch => T("panel.kind.switch"),
        PanelElementKind.Estop => T("panel.kind.estop"),
        PanelElementKind.Lamp => T("panel.kind.lamp"),
        PanelElementKind.Knob => T("panel.kind.knob"),
        _ => T("panel.kind.display"),
    };

    private static string ColourName(string colour) => colour switch
    {
        PanelColors.Red => T("panel.color.red"),
        PanelColors.Yellow => T("panel.color.yellow"),
        PanelColors.Blue => T("panel.color.blue"),
        PanelColors.White => T("panel.color.white"),
        _ => T("panel.color.green"),
    };

    private static string KindSymbol(PanelElementKind kind) => kind switch
    {
        PanelElementKind.Button => "●",
        PanelElementKind.Switch => "◧",
        PanelElementKind.Estop => "■",
        PanelElementKind.Lamp => "○",
        PanelElementKind.Knob => "◐",
        _ => "▭",
    };
}

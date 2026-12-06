using System;
using System.Collections.Generic;
using System.Linq;
using FactorySim.App.Parts;
using FactorySim.App.Ui;
using FactorySim.Core.Plc;
using FactorySim.Core.Scenes;
using FactorySim.Core.Tags;
using Godot;

namespace FactorySim.App;

/// <summary>
/// Scene design mode: pick an asset from the library, place it on the floor, move, rotate,
/// rename or delete it, and save, open, export or import the scene as a file.
/// The simulation is stopped while designing; "Simuleren" rebuilds the scene and its tags.
/// </summary>
public partial class SceneEditor : CanvasLayer
{
    public const string FileExtension = ScenePaths.Extension;
    private const string UserScenesFolder = ScenePaths.OwnFolder;

    private static readonly Color Warning = new(1.0f, 0.75f, 0.2f);

    private readonly Main _main;
    private readonly List<CatalogAsset> _paletteAssets = new();

    private readonly SceneHistory _history = new();
    private Shell _shell = null!;
    private Button _designButton = null!;
    private Button _simulateButton = null!;
    private Button _undoButton = null!;
    private Button _redoButton = null!;
    private LineEdit _sceneName = null!;
    private LineEdit _paletteSearch = null!;
    private string? _categoryId;
    private ItemList _palette = null!;
    private Label _assetInfo = null!;
    private VBoxContainer _selectionBox = null!;
    private Label _noSelection = null!;
    private LineEdit _itemName = null!;
    private Label _itemInfo = null!;
    private SpinBox _itemX = null!;
    private SpinBox _itemZ = null!;
    private SpinBox _itemYaw = null!;
    private VBoxContainer _paramBox = null!;
    private Label _itemTags = null!;
    private VBoxContainer _itemTagsBox = null!;
    private readonly List<(string Tag, string Text, bool Own)> _portFields = new();
    private readonly List<(string Tag, string Text, bool Own)> _portVariables = new();
    private int _portsEpoch;
    private ConfirmationDialog _renumberDialog = null!;
    private readonly List<SceneItem> _clipboard = new();
    private readonly List<string> _selection = new();
    private readonly List<MeshInstance3D> _groupMarks = new();
    private readonly Dictionary<string, Vector3> _dragOrigins = new();
    private readonly Dictionary<string, float> _dragYaws = new();
    private readonly List<(MeshInstance3D Mark, Vector3 Origin, float Yaw)> _dragMarks = new();
    private PortSnap? _dragSnap;
    private PortSnap? _placeSnap;
    private MeshInstance3D _snapDot = null!;
    private Node3D _overlapRoot = null!;
    private Node3D _flashRoot = null!;
    private StandardMaterial3D? _flashMaterial;
    private double _flashLeft;
    private MeshInstance3D _marquee = null!;
    private Vector3? _marqueeStart;
    private string? _dragPrimary;
    private Vector2? _dragDelta;
    private ConfirmationDialog _floorDialog = null!;
    private ConfirmationDialog _simTagsDialog = null!;
    private readonly Dictionary<string, CheckBox> _simTagChecks = new();
    private SpinBox _floorLength = null!;
    private SpinBox _floorWidth = null!;
    private Vector3? _lastFloorPoint;
    private PlacementMode _placementMode = PlacementMode.Grid;
    private double _gridSize = Scene.GridStep;
    private Vector2? _grab;
    private Button _gridButton = null!;
    private Button _freeButton = null!;
    private OptionButton _gridSizeList = null!;
    private FileDialog _fileDialog = null!;
    private Action<string>? _onFileChosen;

    private Node3D? _ghost;
    private CatalogAsset? _placing;
    private float _placingYaw;
    private MeshInstance3D _highlight = null!;
    private SpinBox _itemHeight = null!;
    private bool _updatingSelectionUi;
    private string? _selectedId;
    private bool _dragging;

    public SceneEditor(Main main)
    {
        _main = main;
    }

    public bool DesignMode { get; private set; }

    /// <summary>The fields of <i>Aansluitingen</i> now: the tag, the address shown and whether it is an own address. For the self-test.</summary>
    public IReadOnlyList<(string Tag, string Text, bool Own)> PortFields => _portFields;

    /// <summary>The fields of <i>Aansluitingen</i> with the name of the PLC variable: the tag, the name shown and whether the user chose it. For the self-test.</summary>
    public IReadOnlyList<(string Tag, string Text, bool Own)> PortVariables => _portVariables;

    /// <summary>Plan 41: placing on a grid (the standard) or free. Change it with <see cref="SetPlacementMode"/>.</summary>
    public PlacementMode PlacementMode => _placementMode;

    /// <summary>Plan 41: the size of the grid in metres in <see cref="PlacementMode.Grid"/>. Change it with <see cref="SetGridSize"/>.</summary>
    public double GridSize => _gridSize;

    /// <summary>The toolbar buttons and the list of grid sizes, for the self-test.</summary>
    public Button GridButton => _gridButton;

    public Button FreeButton => _freeButton;

    public OptionButton GridSizeList => _gridSizeList;

    public string? SelectedId => _selectedId;

    /// <summary>Everything that is selected; the last one is <see cref="SelectedId"/>.</summary>
    public IReadOnlyList<string> SelectedIds => _selection;

    /// <summary>How many orange markers show items that stand through each other (only in design mode).</summary>
    public int OverlapMarkerCount => _overlapRoot.GetChildCount();

    /// <summary>The part that is lighting up after a click on its tags, or null.</summary>
    public string? FlashId { get; private set; }

    public bool CanUndo => _history.CanUndo;

    public bool CanRedo => _history.CanRedo;

    /// <summary>Assets shown in the library panel now, after category and search.</summary>
    public IReadOnlyList<CatalogAsset> PaletteAssets => _paletteAssets;

    /// <summary>Names of the parameter fields shown for the selected item.</summary>
    public IReadOnlyList<string> ParamFieldNames { get; private set; } = Array.Empty<string>();

    /// <summary>Ids in the list *Item* of the selected emitter; the first, empty, is "standaard".</summary>
    public IReadOnlyList<string> EmitChoiceIds { get; private set; } = Array.Empty<string>();

    /// <summary>The item the selected emitter was set to; null for the default of its asset.</summary>
    public string? SelectedEmits => _selectedId is null ? null : _main.Scene.Find(_selectedId)?.Emits;

    /// <summary>The text of the selected sign, or null.</summary>
    public string? SelectedText => _selectedId is null ? null : _main.Scene.Find(_selectedId)?.Text;

    /// <summary>Text of the overlap warning in the status bar; empty when nothing overlaps.</summary>
    public string OverlapWarning { get; private set; } = string.Empty;

    /// <summary>Warning about sensors that need a reflector or an emitter in their line of sight and have none.</summary>
    public string SensorWarning { get; private set; } = string.Empty;

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        // The selection marker must exist before the panel is built: the panel updates it.
        _highlight = new MeshInstance3D
        {
            Name = "SelectionHighlight",
            Mesh = new PlaneMesh { Size = Vector2.One },
            MaterialOverride = Shapes.Unshaded(new Color(1.0f, 0.8f, 0.1f, 0.35f)),
            Visible = false,
        };
        _main.AddChild(_highlight);
        _overlapRoot = new Node3D { Name = "OverlapMarkers" };
        _main.AddChild(_overlapRoot);
        _flashRoot = new Node3D { Name = "FlashMarker" };
        _main.AddChild(_flashRoot);
        _marquee = new MeshInstance3D
        {
            Name = "SelectionFrame",
            Mesh = new PlaneMesh { Size = Vector2.One },
            MaterialOverride = Shapes.Unshaded(new Color(0.3f, 0.6f, 1.0f, 0.3f)),
            Visible = false,
        };
        _main.AddChild(_marquee);
        _snapDot = new MeshInstance3D
        {
            Name = "SnapDot",
            Mesh = new SphereMesh { Radius = 0.07f, Height = 0.14f },
            MaterialOverride = Shapes.Unshaded(new Color(0.2f, 0.95f, 0.3f)),
            Visible = false,
        };
        _main.AddChild(_snapDot);

        _shell = _main.Shell;
        BuildToolbar();
        BuildLibraryPanel();
        BuildPropertiesPanel();
        BuildFileDialog();
        BuildFloorDialog();
        BuildSimTagsDialog();
        BuildRenumberDialog();
        BuildPanelDesigner();
        BuildGalleryDialog();
        BuildBlockDialogs();
        BuildAutosave();
        _main.SceneChanged += OnSceneChanged;
        _shell.ShowSidePanels(false);
        _shell.ToolbarEdit.Visible = false;
        _shell.ToolbarSim.Visible = true;
        UpdateSelectionUi();
    }

    // ------------------------------------------------------------ operations
    // The buttons and the mouse use these; so does the self-test.

    /// <summary>
    /// Switches between placing on the grid and placing free (plan 41). The buttons, the key G, the settings and the
    /// self-test all use this one operation. Nothing that is placed moves, and it is no step for undo. A line in the
    /// status bar only when the mode really changes while designing.
    /// </summary>
    public void SetPlacementMode(PlacementMode mode)
    {
        bool changed = mode != _placementMode;
        _placementMode = mode;
        UpdatePlacementUi();
        if (!changed)
        {
            return;
        }

        ApplyFieldSteps();
        RefreshPointer();
        if (DesignMode)
        {
            ShowStatus(mode == PlacementMode.Free ? T("place.now.free") : T("place.now.grid", SizeText(_gridSize)));
        }
    }

    /// <summary>The size of the grid (one of <see cref="Placement.GridSizes"/>; anything else is 0.25 m), like <see cref="SetPlacementMode"/>.</summary>
    public void SetGridSize(double size)
    {
        size = Placement.GridSizes.Contains(size) ? size : Scene.GridStep;
        bool changed = size != _gridSize;
        _gridSize = size;
        UpdatePlacementUi();
        if (!changed)
        {
            return;
        }

        ApplyFieldSteps();
        RefreshPointer();
        if (DesignMode)
        {
            ShowStatus(T("place.gridsize", SizeText(size)));
        }
    }

    private static string SizeText(double size) => size.ToString("0.##", System.Globalization.CultureInfo.CurrentCulture);

    /// <summary>Puts the buttons and the list in the state of the mode; the list is grey in Free.</summary>
    private void UpdatePlacementUi()
    {
        if (_gridButton is null)
        {
            return;
        }

        _gridButton.SetPressedNoSignal(_placementMode == PlacementMode.Grid);
        _freeButton.SetPressedNoSignal(_placementMode == PlacementMode.Free);
        int index = Array.IndexOf(Placement.GridSizes.ToArray(), _gridSize);
        _gridSizeList.Select(index < 0 ? 1 : index);
        _gridSizeList.Disabled = _placementMode == PlacementMode.Free;
    }

    /// <summary>The steps of the fields X, Z and Draaiing follow the mode and the grid (plan 41).</summary>
    private void ApplyFieldSteps()
    {
        if (_itemX is null)
        {
            return;
        }

        foreach (SpinBox box in new[] { _itemX, _itemZ })
        {
            box.Step = Placement.ValueStep;
            box.CustomArrowStep = Placement.ArrowStep(_placementMode, _gridSize);
            box.CustomArrowRound = true;
        }

        _itemYaw.Step = Placement.YawValueStep;
        _itemYaw.CustomArrowStep = Placement.YawArrowStep(_placementMode);
        _itemYaw.CustomArrowRound = true;
    }

    /// <summary>Works out the ghost or the drag again at the last place of the mouse, after the mode or the grid changed.</summary>
    private void RefreshPointer()
    {
        if (_lastFloorPoint is { } point && DesignMode)
        {
            OnFloorPointMoved(point);
        }
    }

    /// <summary>Where the origin of a dragged item goes for a point on the floor plus the grab offset: on the grid, or to the millimetre.</summary>
    private (double X, double Z) AlignDragTarget(double x, double z) =>
        (Placement.Align(x, _placementMode, _gridSize), Placement.Align(z, _placementMode, _gridSize));

    /// <summary>
    /// Gives a tag the address in <paramref name="text"/> (plan 43): a number or an IEC address. A bit that belongs to an automatic tag
    /// is swapped, an empty text makes the tag automatic. One step for undo. Returns the reason it was refused, or null.
    /// </summary>
    public string? SetTagAddress(string tag, string? text) => ApplyIo(IoAssignment.SetAddress(_main.Scene.Tags, tag, text), tag, variable: false);

    /// <summary>
    /// Gives a tag the name of its PLC variable (plan 43), with or without <c>IO.</c>; an empty text makes it automatic. It must be an
    /// IEC identifier, no reserved word and unique whatever the case. One step for undo. Returns the reason it was refused, or null.
    /// </summary>
    public string? SetTagVariable(string tag, string? text) => ApplyIo(IoAssignment.SetVariable(_main.Scene.Tags, tag, text), tag, variable: true);

    /// <summary>Makes the name of the PLC variable of a tag automatic again: made from the tag name. One step for undo.</summary>
    public string? ResetTagVariable(string tag) => SetTagVariable(tag, null);

    /// <summary>Makes the address of a tag automatic again: the lowest free place in its area. One step for undo.</summary>
    public string? ResetTagAddress(string tag) => ApplyIo(IoAssignment.ResetAddress(_main.Scene.Tags, tag), tag, variable: false);

    /// <summary>Numbers every address again from 0 in the order of the scene; own addresses are gone, names stay. One step for undo.</summary>
    public string? RenumberAddresses()
    {
        if (!DesignMode)
        {
            return RefuseIo(T("io.address.designonly"));
        }

        _history.Record(_main.Scene);
        try
        {
            SceneTags.Renumber(_main.Scene, _main.Catalog);
        }
        catch (SceneException e)
        {
            _history.DropLast();
            return RefuseIo(e.Message);
        }

        string? error = Rebuild();
        if (error is not null)
        {
            _history.DropLast();
            return error;
        }

        ShowStatus(T("scene.renumber.done"));
        return null;
    }

    private string? ApplyIo(IoResult result, string tag, bool variable)
    {
        if (!DesignMode)
        {
            return RefuseIo(T("io.address.designonly"));
        }

        if (!result.Ok)
        {
            return RefuseIo(result.Error!);
        }

        if (!result.Changed)
        {
            RefreshIoViews();               // the field may still show what was typed
            return null;
        }

        TagMapEntry[] before = _main.Scene.Tags.ToArray();
        _history.Record(_main.Scene);
        _main.Scene.Tags.Clear();
        _main.Scene.Tags.AddRange(result.Tags);
        string? error = Rebuild();
        if (error is not null)
        {
            _history.DropLast();
            _main.Scene.Tags.Clear();
            _main.Scene.Tags.AddRange(before);
            Rebuild();
            return error;
        }

        TagMapEntry? now = _main.Scene.Tags.FirstOrDefault(entry => entry.Name == tag);
        ShowStatus(result.Message ?? (now is null ? string.Empty
            : variable ? T("io.variable.changed.one", tag, now.Variable ?? string.Empty)
            : T("io.address.changed", tag, now.IecAddress ?? string.Empty)));
        return null;
    }

    /// <summary>Shows a refusal and puts the fields and the cells back as they were.</summary>
    private string RefuseIo(string error)
    {
        ShowStatus(error, isError: true);
        RefreshIoViews();
        return error;
    }

    private void RefreshIoViews()
    {
        UpdateSelectionUi();
        _main.Hud.RefreshIo();
    }

    public void SetDesignMode(bool design)
    {
        if (design == DesignMode)
        {
            return;
        }

        _main.Hud.IoEditable = design;               // plan 43: the cells of the I/O list can be typed in while designing

        if (!design)
        {
            // Leaving design mode: the scene must be able to run.
            string? error = _main.ApplyScene(_main.Scene);
            if (error is not null)
            {
                ShowStatus(error, isError: true);
                UpdateModeButtons();
                return;
            }

            AutosaveIfChanged();                // plan 16: also on leaving design mode
        }
        else
        {
            _main.Sim.Reset();
        }

        DesignMode = design;
        CancelPlacing();
        Select(null);
        _shell.ShowSidePanels(design);
        _shell.ToolbarEdit.Visible = design;
        _shell.ToolbarSim.Visible = !design;      // plan 35: Run, Pause, … only while simulating
        UpdateModeButtons();
        UpdateOverlapWarning();
        if (design)
        {
            _sceneName.Text = _main.Scene.Name;
            ShowStatus(T("editor.hint.design"));
        }
        else
        {
            ShowStatus(T("editor.hint.simulate"));
        }
    }

    /// <summary>
    /// Starts an empty scene. Plan 42: from the menu (<paramref name="panelFixed"/> false) it has no Start button,
    /// Stop button or Run lamp; the self-tests keep the default, which has them.
    /// </summary>
    public string? NewScene(bool panelFixed = true)
    {
        Select(null);
        _history.Clear();
        var fresh = new Scene();
        fresh.SetPanelFixed(panelFixed, _main.Catalog);
        string? error = _main.ApplyScene(fresh);
        if (error is null)
        {
            _main.NoteScenePath(null);
            _main.ResetPlcProject();
            MarkSaved();
        }

        _sceneName.Text = _main.Scene.Name;
        UpdateHistoryButtons();
        return Report(error, T("editor.newscene"));
    }

    /// <summary>Places an asset at a floor position and selects it. Returns null when it cannot be placed.</summary>
    public SceneItem? Place(string assetId, float x, float z, float yaw = 0.0f, PortSnap? clickedOn = null)
    {
        CatalogAsset? asset = _main.Catalog.Find(assetId);
        if (asset is null || !asset.IsPlaceable)
        {
            ShowStatus(T("editor.cannotplace", assetId), isError: true);
            return null;
        }

        _history.Record(_main.Scene);
        SceneItem item = _main.Scene.Add(asset, x, z, yaw, _placementMode, _gridSize);
        if (clickedOn is not null)
        {
            item = _main.Scene.Place(item.Id, clickedOn.X, clickedOn.Z, clickedOn.Yaw);   // plan 17: same undo step
            item = ApplySide(item, asset, clickedOn);
        }

        if (Rebuild() is not null)
        {
            _main.Scene.Remove(item.Id);
            _history.DropLast();
            Rebuild();
            return null;
        }

        Select(item.Id);
        ShowStatus(asset.IsFunctional
            ? T("editor.placed", item.Name)
            : T("editor.placed.visual", item.Name));
        return item;
    }

    public void Select(string? itemId)
    {
        _selection.Clear();
        _selectedId = itemId is not null && _main.Scene.Find(itemId) is not null ? itemId : null;
        if (_selectedId is not null)
        {
            _selection.Add(_selectedId);
        }

        UpdateSelectionUi();
    }

    /// <summary>Shift-click: adds the item to the selection, or takes it out when it is in already.</summary>
    public void ToggleSelect(string itemId)
    {
        if (_main.Scene.Find(itemId) is null)
        {
            return;
        }

        if (!_selection.Remove(itemId))
        {
            _selection.Add(itemId);
        }

        _selectedId = _selection.Count > 0 ? _selection[^1] : null;
        UpdateSelectionUi();
    }

    /// <summary>Makes exactly these items the selection; ids that are not in the scene are skipped.</summary>
    public void SelectMany(IEnumerable<string> itemIds)
    {
        _selection.Clear();
        foreach (string id in itemIds)
        {
            if (_main.Scene.Find(id) is not null && !_selection.Contains(id))
            {
                _selection.Add(id);
            }
        }

        _selectedId = _selection.Count > 0 ? _selection[^1] : null;
        UpdateSelectionUi();
    }

    public void SelectAll() => SelectMany(_main.Scene.Items.Select(item => item.Id).ToArray());

    /// <summary>The item under a point on the screen, found through the floor like the clicks in design mode; null when none.</summary>
    public SceneItem? ItemAtScreen(Vector2 mouse) =>
        FloorPoint(mouse) is { } point ? ScenePicking.ItemAt(_main.Scene, _main.Catalog, point.X, point.Z) : null;

    /// <summary>Lights the part up with a cyan, see-through box for a few seconds, so that it is easy to find, also while simulating.</summary>
    public void FlashItem(string itemId)
    {
        ClearFlash();
        if (_main.Scene.Find(itemId) is not { } item || _main.Catalog.Find(item.Asset) is not { } asset)
        {
            return;
        }

        var size = new Vector3((float)(asset.BoundsMax[0] - asset.BoundsMin[0]), (float)(asset.BoundsMax[1] - asset.BoundsMin[1]),
            (float)(asset.BoundsMax[2] - asset.BoundsMin[2]));
        var middle = new Vector3((float)(asset.BoundsMin[0] + asset.BoundsMax[0]) / 2.0f, (float)(asset.BoundsMin[1] + asset.BoundsMax[1]) / 2.0f,
            (float)(asset.BoundsMin[2] + asset.BoundsMax[2]) / 2.0f);
        _flashMaterial = Shapes.Unshaded(new Color(0.2f, 0.9f, 1.0f, 0.4f));
        var holder = new Node3D { Position = new Vector3((float)item.X, (float)item.Y, (float)item.Z), RotationDegrees = new Vector3(0.0f, (float)item.Yaw, 0.0f) };
        holder.AddChild(Shapes.BoxMesh(size + new Vector3(0.1f, 0.1f, 0.1f), _flashMaterial, middle));
        _flashRoot.AddChild(holder);
        FlashId = itemId;
        _flashLeft = 3.0;
    }

    public override void _Process(double delta)
    {
        PollAutosave();
        if (_flashLeft <= 0.0)
        {
            return;
        }

        _flashLeft -= delta;
        if (_flashMaterial is not null)
        {
            Color colour = _flashMaterial.AlbedoColor;
            colour.A = 0.25f + 0.2f * (float)Math.Sin(_flashLeft * 8.0);
            _flashMaterial.AlbedoColor = colour;
        }

        if (_flashLeft <= 0.0)
        {
            ClearFlash();
        }
    }

    private void ClearFlash()
    {
        foreach (Node child in _flashRoot.GetChildren())
        {
            _flashRoot.RemoveChild(child);
            child.QueueFree();
        }

        _flashLeft = 0.0;
        FlashId = null;
        _flashMaterial = null;
    }

    /// <summary>Moves everything that is selected over the floor by the same amount. One step for undo.</summary>
    public void MoveSelectedBy(float dx, float dz)
    {
        if (_selection.Count == 0 || (Math.Abs(dx) < 0.0005f && Math.Abs(dz) < 0.0005f))
        {
            return;
        }

        _history.Record(_main.Scene);
        _main.Scene.MoveMany(_selection.ToArray(), dx, dz);
        Rebuild();
    }

    public void MoveSelected(float x, float z)
    {
        if (_selectedId is null)
        {
            return;
        }

        SceneItem item = _main.Scene.Find(_selectedId)!;
        if (Placement.Align(x, _placementMode, _gridSize) == item.X && Placement.Align(z, _placementMode, _gridSize) == item.Z)
        {
            return;
        }

        _history.Record(_main.Scene);
        _main.Scene.Move(_selectedId, x, z, _placementMode, _gridSize);
        Rebuild();
    }

    /// <summary>Moves the selected item along X only (the field X): Z stays exactly where it was (plan 41).</summary>
    public void MoveSelectedX(double x)
    {
        if (_selectedId is null || _main.Scene.Find(_selectedId) is not { } item
            || Placement.Align(x, _placementMode, _gridSize) == item.X)
        {
            return;
        }

        _history.Record(_main.Scene);
        _main.Scene.MoveX(_selectedId, x, _placementMode, _gridSize);
        Rebuild();
    }

    /// <summary>Moves the selected item along Z only (the field Z): X stays exactly where it was (plan 41).</summary>
    public void MoveSelectedZ(double z)
    {
        if (_selectedId is null || _main.Scene.Find(_selectedId) is not { } item
            || Placement.Align(z, _placementMode, _gridSize) == item.Z)
        {
            return;
        }

        _history.Record(_main.Scene);
        _main.Scene.MoveZ(_selectedId, z, _placementMode, _gridSize);
        Rebuild();
    }

    /// <summary>Turns the selected item to an absolute angle, in degrees.</summary>
    public void SetSelectedYaw(float degrees)
    {
        if (_selectedId is null)
        {
            return;
        }

        double current = _main.Scene.Find(_selectedId)!.Yaw;
        double target = Placement.AlignYaw(degrees, _placementMode);      // plan 41: a typed 37 is 30 in Grid
        if (Math.Abs(current - target) < 0.01)
        {
            // Nothing to do, but the field may show what was typed: show what the item has.
            if (Math.Abs(_itemYaw.Value - current) >= 0.01)
            {
                _updatingSelectionUi = true;
                _itemYaw.Value = current;
                _updatingSelectionUi = false;
            }

            return;
        }

        _history.Record(_main.Scene);
        _main.Scene.Rotate(_selectedId, target - current);
        Rebuild();
    }

    /// <summary>Copies the selected item next to itself and selects the copy.</summary>
    public SceneItem? DuplicateSelected()
    {
        if (_selectedId is null)
        {
            return null;
        }

        _history.Record(_main.Scene);
        if (_selection.Count > 1)
        {
            return FinishCopyMany(_main.Scene.DuplicateMany(_selection.ToArray(), 0.5, 0.5));
        }

        SceneItem copy = _main.Scene.Duplicate(_selectedId, 0.5, 0.5);
        return FinishCopy(copy);
    }

    /// <summary>Remembers the selected item for <see cref="PasteAt"/>.</summary>
    public void CopySelected()
    {
        _clipboard.Clear();
        _clipboard.AddRange(_selection.Select(id => _main.Scene.Find(id)).OfType<SceneItem>());
        if (_clipboard.Count > 0)
        {
            ShowStatus(_clipboard.Count == 1
                ? T("editor.copied.one", _clipboard[0].Name)
                : T("editor.copied.many", _clipboard.Count));
        }
    }

    /// <summary>Places a copy of the copied item at a floor position and selects it.</summary>
    public SceneItem? PasteAt(float x, float z)
    {
        if (_clipboard.Count == 0)
        {
            return null;
        }

        _history.Record(_main.Scene);
        return _clipboard.Count == 1
            ? FinishCopy(_main.Scene.Paste(_clipboard[0], x, z, _placementMode, _gridSize))
            : FinishCopyMany(_main.Scene.PasteMany(_clipboard.ToArray(), x, z, _placementMode, _gridSize));
    }

    /// <summary>Takes back the last change to the scene.</summary>
    public bool Undo() => Restore(_history.Undo(_main.Scene), T("editor.undone"));

    /// <summary>Does the change that was undone last again.</summary>
    public bool Redo() => Restore(_history.Redo(_main.Scene), T("editor.redone"));

    /// <summary>Filters the library panel: a category id (null for all) and a search text.</summary>
    public void SetPaletteFilter(string? categoryId, string search)
    {
        _categoryId = categoryId;
        _paletteSearch.Text = search;
        FillPalette();
    }

    private SceneItem? FinishCopy(SceneItem copy)
    {
        if (Rebuild() is not null)
        {
            _main.Scene.Remove(copy.Id);
            _history.DropLast();
            Rebuild();
            return null;
        }

        Select(copy.Id);
        ShowStatus(T("editor.duplicated.one", copy.Name));
        return copy;
    }

    /// <summary>Makes the copies of a group the selection; takes them back when the scene cannot run with them.</summary>
    private SceneItem? FinishCopyMany(IReadOnlyList<SceneItem> copies)
    {
        if (Rebuild() is not null)
        {
            _main.Scene.RemoveMany(copies.Select(copy => copy.Id).ToArray());
            _history.DropLast();
            Rebuild();
            return null;
        }

        SelectMany(copies.Select(copy => copy.Id).ToArray());
        ShowStatus(T("editor.duplicated.many", copies.Count));
        return copies.Count > 0 ? copies[0] : null;
    }

    private bool Restore(Scene? scene, string message)
    {
        if (scene is null)
        {
            return false;
        }

        string[] selected = _selection.ToArray();
        string? error = _main.ApplyScene(scene);
        _sceneName.Text = _main.Scene.Name;
        SelectMany(selected);
        Report(error, message);
        UpdateHistoryButtons();
        return error is null;
    }

    /// <summary>Puts the selected item at another height above the floor, e.g. a sensor on a low roller line.</summary>
    public void SetSelectedHeight(float y)
    {
        if (_selectedId is null)
        {
            return;
        }

        if (Math.Abs(_main.Scene.Find(_selectedId)!.Y - y) < 0.0005)
        {
            return;
        }

        _history.Record(_main.Scene);
        try
        {
            _main.Scene.SetHeight(_selectedId, Math.Round(y, 3));
        }
        catch (SceneException e)
        {
            _history.DropLast();
            ShowStatus(e.Message, isError: true);
            return;
        }

        Rebuild();
    }

    /// <summary>Sets the item the selected emitter puts on the line; null or empty goes back to the default of its asset.</summary>
    public void SetSelectedEmits(string? itemId)
    {
        if (_selectedId is null)
        {
            return;
        }

        string? value = string.IsNullOrEmpty(itemId) ? null : itemId;
        if (_main.Scene.Find(_selectedId)!.Emits == value)
        {
            return;
        }

        _history.Record(_main.Scene);
        _main.Scene.SetEmits(_selectedId, value);
        Rebuild();
    }

    /// <summary>Sets the text of the selected sign (plan 19): one step for undo, nothing when it does not change.</summary>
    public void SetSelectedText(string? text)
    {
        if (_selectedId is not null)
        {
            SetItemText(_selectedId, text);
        }
    }

    /// <summary>Sets the text of a sign by id: the text field may lose focus after another item was clicked.</summary>
    private void SetItemText(string itemId, string? text)
    {
        if (_main.Scene.Find(itemId) is not { } item || item.Text == SignText.Normalize(text))
        {
            return;
        }

        _history.Record(_main.Scene);
        _main.Scene.SetText(itemId, text);
        Rebuild();
    }

    /// <summary>Overrides a parameter of the selected item, e.g. "highRatio" of an emitter.</summary>
    public void SetSelectedParam(string name, double value)
    {
        if (_selectedId is null)
        {
            return;
        }

        _history.Record(_main.Scene);
        _main.Scene.SetParam(_selectedId, name, value);
        Rebuild();
    }

    public void RotateSelected(float degrees = 90.0f)
    {
        if (_selectedId is null)
        {
            return;
        }

        _history.Record(_main.Scene);
        if (_selection.Count > 1)
        {
            // A group turns about its own middle.
            (double cx, double cz) = _main.Scene.Centre(_selection.ToArray(), _placementMode, _gridSize);
            _main.Scene.RotateMany(_selection.ToArray(), degrees, cx, cz);
        }
        else
        {
            _main.Scene.Rotate(_selectedId, degrees);
        }

        Rebuild();
    }

    public void DeleteSelected()
    {
        if (_selectedId is null)
        {
            return;
        }

        string name = _selection.Count > 1 ? T("editor.parts", _selection.Count) : _main.Scene.Find(_selectedId)?.Name ?? _selectedId;
        _history.Record(_main.Scene);
        _main.Scene.RemoveMany(_selection.ToArray());
        _selection.Clear();
        _selectedId = null;
        Rebuild();
        ShowStatus(T("editor.deleted", name));
    }

    public string? RenameSelected(string name)
    {
        if (_selectedId is null)
        {
            return null;
        }

        string previous = _main.Scene.Find(_selectedId)!.Name;
        if (previous == name.Trim())
        {
            return null;
        }

        _history.Record(_main.Scene);
        try
        {
            SceneTags.Rename(_main.Scene, _main.Catalog, _selectedId, name);        // plan 43: the tags keep their addresses
        }
        catch (SceneException e)
        {
            _history.DropLast();
            ShowStatus(e.Message, isError: true);
            return e.Message;
        }

        string? error = Rebuild();
        if (error is not null)
        {
            SceneTags.Rename(_main.Scene, _main.Catalog, _selectedId, previous);      // e.g. the new name clashed with a tag
            _history.DropLast();
            Rebuild();
            ShowStatus(error, isError: true);
        }

        return error;
    }

    /// <summary>
    /// Saves or exports the scene. user:// for the own scenes folder, any path for export. Plan 68: the program is saved next to the scene
    /// (<c>.fsplc.json</c>), also with an export. A program file there that cannot be read is not overwritten before the user says so:
    /// without <paramref name="replaceBrokenProgram"/> nothing is saved and the text says why.
    /// </summary>
    public string? SaveTo(string path, bool replaceBrokenProgram = false)
    {
        path = ScenePaths.WithSceneExtension(path);     // plan 22: an old .fslevel.json is written back as .fsscene.json
        if (!replaceBrokenProgram && _main.PlcFileAt(path) is { Status: PlcFileStatus.Broken } broken)
        {
            return RefuseBrokenProgram(path, broken.Problem is { } problem ? Main.PlcReason(problem) : null);
        }

        _main.Scene.Name = string.IsNullOrWhiteSpace(_sceneName.Text) ? _main.Scene.Name : _sceneName.Text.Trim();
        string before = AutosaveScenePath;
        string? error = _main.SaveSceneFile(path);
        if (error is null)
        {
            _main.NoteScenePath(path);
            ClearAutosaves(before, path);       // plan 16: after a save the copies of this scene go
            MarkSaved();
        }

        return Report(error, T("editor.saved", Display(path)) + (_main.LastSaveWroteProgram ? " " + T("plcfile.saved") : string.Empty));
    }

    /// <summary>Opens or imports a scene file.</summary>
    public string? LoadFrom(string path)
    {
        Select(null);
        string? error = _main.LoadSceneFile(path);
        if (error is null)
        {
            _main.NoteScenePath(path);
            _history.Clear();
            UpdateHistoryButtons();
            _sceneName.Text = _main.Scene.Name;
            MarkSaved();
            int skipped = _main.View.Skipped.Count;
            ShowStatus((skipped == 0
                ? T("editor.loaded", Display(path))
                : T("editor.loaded.skipped", skipped, string.Join(", ", _main.View.Skipped)))
                + (_main.TagNotice.Length > 0 ? " " + _main.TagNotice : string.Empty)
                + (_main.PlcFileNotice.Length > 0 ? " " + _main.PlcFileNotice : string.Empty),
                isError: skipped > 0 || _main.PlcFileNotice.Length > 0);
        }
        else
        {
            ShowStatus(T("editor.loadfailed", error), isError: true);
        }

        if (error is null)
        {
            OfferAutosave();
        }

        return error;
    }

    /// <summary>File name in the own scenes folder for the current scene name.</summary>
    public string DefaultSavePath()
    {
        string name = string.IsNullOrWhiteSpace(_sceneName.Text) ? _main.Scene.Name : _sceneName.Text.Trim();
        return $"{UserScenesFolder}/{AutosavePolicy.SafeName(name)}{FileExtension}";
    }

    // ----------------------------------------------------------------- input

    public override void _UnhandledInput(InputEvent @event)
    {
        if (!DesignMode)
        {
            return;
        }

        switch (@event)
        {
            case InputEventMouseMotion motion:
                OnMouseMoved(motion.Position);
                break;

            case InputEventMouseButton { ButtonIndex: MouseButton.Left } click:
                if (click.Pressed)
                {
                    OnLeftPressed(click.Position, click.ShiftPressed);
                }
                else
                {
                    OnLeftReleased(click.Position);
                }

                break;

            case InputEventKey { Pressed: true, Echo: false } key when key.IsCommandOrControlPressed():
                OnControlKey(key.Keycode, key.ShiftPressed);
                break;

            case InputEventKey { Pressed: true, Echo: false } key:
                OnKey(key.PhysicalKeycode);
                break;
        }
    }

    private void OnMouseMoved(Vector2 mouse)
    {
        if (FloorPoint(mouse) is { } point)
        {
            OnFloorPointMoved(point);
        }
    }

    /// <summary>The mouse is over this point on the floor: move the ghost, grow the frame or move the dragged items.</summary>
    private void OnFloorPointMoved(Vector3 point)
    {
        _lastFloorPoint = point;
        if (MoveBlockGhost(point))
        {
            return;
        }

        if (_ghost is not null && _placing is not null)
        {
            _placeSnap = ClickingOn() ? ScenePorts.SnapNew(_main.Scene, _main.Catalog, _placing, _placingYaw, point.X, point.Z, _placementMode, _gridSize) : null;
            _ghost.Position = _placeSnap is { } snap
                ? new Vector3((float)snap.X, (float)_placing.OriginHeight, (float)snap.Z)
                : new Vector3((float)Placement.Align(point.X, _placementMode, _gridSize), (float)_placing.OriginHeight,
                    (float)Placement.Align(point.Z, _placementMode, _gridSize));
            _ghost.RotationDegrees = new Vector3(0.0f, (float)(_placeSnap?.Yaw ?? _placingYaw), 0.0f);
            ShowSnapDot(_placeSnap);
        }
        else if (_marqueeStart is { } start)
        {
            // The frame being drawn with Shift held down.
            float x0 = Mathf.Min(start.X, point.X);
            float x1 = Mathf.Max(start.X, point.X);
            float z0 = Mathf.Min(start.Z, point.Z);
            float z1 = Mathf.Max(start.Z, point.Z);
            ((PlaneMesh)_marquee.Mesh).Size = new Vector2(Mathf.Max(x1 - x0, 0.01f), Mathf.Max(z1 - z0, 0.01f));
            _marquee.Position = new Vector3((x0 + x1) / 2.0f, 0.02f, (z0 + z1) / 2.0f);
            _marquee.Visible = true;
        }
        else if (_dragging && _dragPrimary is not null && _main.Scene.Find(_dragPrimary) is { } primary)
        {
            // Move the nodes directly while dragging, all by the same amount; the scene follows on release.
            // Plan 17: a belt or curve near the free end of another clicks onto it, unless Alt is held.
            // Plan 41: the item keeps the place where it was grabbed, so what goes to the grid or to the click is
            // the mouse plus the difference between the item's origin and the mouse at the press.
            Vector2 grab = _grab ?? Vector2.Zero;
            double gx = point.X + grab.X;
            double gz = point.Z + grab.Y;
            _dragSnap = ClickingOn()
                ? ScenePorts.Snap(_main.Scene, _main.Catalog, _selection.Append(primary.Id), primary.Id, gx, gz, _placementMode, _gridSize)
                : null;
            float turn = (float)(_dragSnap?.TurnDegrees ?? 0.0);
            (double targetX, double targetZ) = AlignDragTarget(gx, gz);
            float dx = (float)((_dragSnap?.X ?? targetX) - primary.X);
            float dz = (float)((_dragSnap?.Z ?? targetZ) - primary.Z);
            var pivot = new Vector3((float)primary.X, 0.0f, (float)primary.Z);
            foreach ((string id, Vector3 origin) in _dragOrigins)
            {
                if (_main.View.NodeOf(id) is { } node)
                {
                    node.Position = Turned(origin, pivot, turn) + new Vector3(dx, 0.0f, dz);
                    node.RotationDegrees = new Vector3(0.0f, _dragYaws[id] + turn, 0.0f);
                }
            }

            foreach ((MeshInstance3D mark, Vector3 origin, float yaw) in _dragMarks)
            {
                mark.Position = Turned(origin, pivot, turn) + new Vector3(dx, 0.0f, dz);
                mark.RotationDegrees = new Vector3(0.0f, yaw + turn, 0.0f);
            }

            _dragDelta = new Vector2(dx, dz);
            ShowSnapDot(_dragSnap);
        }
    }


    private void OnControlKey(Key key, bool shift)
    {
        switch (key)
        {
            case Key.Z when shift:
            case Key.Y:
                Redo();
                break;
            case Key.Z:
                Undo();
                break;
            case Key.A:
                SelectAll();
                break;
            case Key.D:
                DuplicateSelected();
                break;
            case Key.C:
                CopySelected();
                break;
            case Key.V when _lastFloorPoint is { } point:
                PasteAt(point.X, point.Z);
                break;
        }
    }

    private void OnLeftPressed(Vector2 mouse, bool shift)
    {
        // A text field keeps the keyboard until something else is clicked: give it back to the view.
        GetViewport().GuiReleaseFocus();
        if (FloorPoint(mouse) is not { } point)
        {
            return;
        }

        if (ClickBlock(point))
        {
            return;
        }

        if (_placing is not null)
        {
            if (!_main.Scene.OnFloor(point.X, point.Z))
            {
                ShowStatus(T("editor.offfloor"), isError: true);
                return;
            }

            Place(_placing.Id, point.X, point.Z, _placingYaw, _placeSnap);
            return;
        }

        SceneItem? hit = ScenePicking.ItemAt(_main.Scene, _main.Catalog, point.X, point.Z);
        _dragDelta = null;
        if (shift)
        {
            // Shift adds an item to the selection or takes it out; in empty space it starts a frame.
            if (hit is not null)
            {
                ToggleSelect(hit.Id);
            }
            else
            {
                _marqueeStart = point;
            }

            _dragging = false;
            return;
        }

        if (hit is null || !_selection.Contains(hit.Id))
        {
            Select(hit?.Id);
        }

        _dragging = hit is not null;
        _dragPrimary = hit?.Id;
        _grab = hit is null ? null : new Vector2((float)(hit.X - point.X), (float)(hit.Z - point.Z));
        _dragOrigins.Clear();
        _dragYaws.Clear();
        _dragMarks.Clear();
        _dragSnap = null;
        if (_dragging)
        {
            foreach (string id in _selection)
            {
                if (_main.View.NodeOf(id) is { } node)
                {
                    _dragOrigins[id] = node.Position;
                    _dragYaws[id] = node.RotationDegrees.Y;
                }
            }

            foreach (MeshInstance3D mark in _groupMarks.Prepend(_highlight).Where(mark => mark.Visible))
            {
                _dragMarks.Add((mark, mark.Position, mark.RotationDegrees.Y));
            }
        }
    }

    private void OnLeftReleased(Vector2 mouse)
    {
        if (_marqueeStart is { } start)
        {
            _marqueeStart = null;
            _marquee.Visible = false;
            if (FloorPoint(mouse) is { } end)
            {
                var framed = ScenePicking.ItemsIn(_main.Scene, _main.Catalog, Math.Min(start.X, end.X), Math.Min(start.Z, end.Z),
                    Math.Max(start.X, end.X), Math.Max(start.Z, end.Z)).Select(item => item.Id);
                SelectMany(_selection.Concat(framed).Distinct().ToArray());
            }
        }

        if (_dragging && _dragSnap is { } snap && _dragPrimary is not null)
        {
            ApplySnap(_dragPrimary, snap);
        }
        else if (_dragging && _dragDelta is { } delta)
        {
            MoveSelectedBy(delta.X, delta.Y);
        }

        _dragging = false;
        _dragDelta = null;
        _dragPrimary = null;
        _grab = null;
        _dragSnap = null;
        _dragOrigins.Clear();
        _dragYaws.Clear();
        _dragMarks.Clear();
        ShowSnapDot(null);
    }

    private void OnKey(Key key)
    {
        switch (key)
        {
            case Key.R when _placingBlock is not null:
                TurnBlockGhost();
                break;
            case Key.R when _placing is not null:
                _placingYaw = (_placingYaw + 90.0f) % 360.0f;
                if (_ghost is not null)
                {
                    _ghost.RotationDegrees = new Vector3(0.0f, _placingYaw, 0.0f);
                }

                break;
            case Key.R:
                RotateSelected();
                break;
            case Key.G:
                SetPlacementMode(_placementMode == PlacementMode.Free ? PlacementMode.Grid : PlacementMode.Free);
                break;
            case Key.Delete:
            case Key.Backspace:
                DeleteSelected();
                break;
            case Key.Escape:
                CancelPlacing();
                _marqueeStart = null;
                _marquee.Visible = false;
                Select(null);
                break;
        }
    }

    /// <summary>Where the mouse ray meets the floor, or null when it points at the sky.</summary>
    private Vector3? FloorPoint(Vector2 mouse)
    {
        Camera3D camera = _main.Camera;
        Vector3 origin = camera.ProjectRayOrigin(mouse);
        Vector3 direction = camera.ProjectRayNormal(mouse);
        if (direction.Y >= -0.001f)
        {
            return null;
        }

        return origin + direction * (-origin.Y / direction.Y);
    }

    // -------------------------------------------------------------------- UI

    private void BuildToolbar()
    {
        _designButton = Shell.MakeButton(T("mode.design"), () => SetDesignMode(true), T("mode.design.tooltip"));
        _simulateButton = Shell.MakeButton(T("mode.simulate"), () => SetDesignMode(false), T("mode.simulate.tooltip"));
        _designButton.ToggleMode = true;
        _simulateButton.ToggleMode = true;
        _shell.ToolbarMode.AddChild(_designButton);
        _shell.ToolbarMode.AddChild(_simulateButton);
        UpdateModeButtons();

        HBoxContainer bar = _shell.ToolbarEdit;
        var menu = new MenuButton { Text = T("scene.menu"), Flat = false, FocusMode = Control.FocusModeEnum.None };
        PopupMenu popup = menu.GetPopup();
        string[] entries = { T("scene.menu.new"), T("scene.menu.save"), T("scene.menu.open"), T("scene.menu.export"), T("scene.menu.import"), T("scene.menu.floor"), T("scene.menu.simtags"), T("scene.menu.description"), T("scene.menu.panel"), T("scene.menu.renumber") };
        for (int i = 0; i < entries.Length; i++)
        {
            popup.AddItem(entries[i], i);
        }

        popup.IdPressed += id =>
        {
            switch (id)
            {
                case 0:
                    NewScene(false);
                    break;
                case 1:
                    SaveTo(DefaultSavePath());
                    break;
                case 2:
                    ShowGallery();
                    break;
                case 3:
                    AskFile(save: true, own: false, path => SaveTo(path));
                    break;
                case 4:
                    AskFile(save: false, own: false, path => LoadFrom(path));
                    break;
                case 5:
                    AskFloor();
                    break;
                case 6:
                    AskSimTags();
                    break;
                case 7:
                    AskDescription();
                    break;
                case 8:
                    AskPanel();
                    break;
                case 9:
                    _renumberDialog.PopupCentered();
                    break;
            }
        };
        bar.AddChild(menu);

        _sceneName = new LineEdit { CustomMinimumSize = new Vector2(190.0f, 0.0f), TooltipText = T("scene.name.tooltip") };
        _sceneName.TextChanged += text => _main.Scene.Name = text;
        bar.AddChild(_sceneName);

        _undoButton = Shell.MakeButton("↶", () => Undo(), T("editor.undo.tooltip"));
        _redoButton = Shell.MakeButton("↷", () => Redo(), T("editor.redo.tooltip"));
        bar.AddChild(_undoButton);
        bar.AddChild(_redoButton);
        UpdateHistoryButtons();

        // Plan 41: Grid or Free, and the size of the grid.
        _gridButton = Shell.MakeButton(T("place.grid"), () => SetPlacementMode(PlacementMode.Grid), T("place.grid.tooltip"));
        _freeButton = Shell.MakeButton(T("place.free"), () => SetPlacementMode(PlacementMode.Free), T("place.free.tooltip"));
        _gridButton.ToggleMode = true;
        _freeButton.ToggleMode = true;
        _gridSizeList = new OptionButton { FocusMode = Control.FocusModeEnum.None, TooltipText = T("place.gridsize.tooltip") };
        foreach (double size in Placement.GridSizes)
        {
            _gridSizeList.AddItem(SizeText(size) + " m");
        }

        _gridSizeList.ItemSelected += index => SetGridSize(Placement.GridSizes[(int)index]);
        bar.AddChild(_gridButton);
        bar.AddChild(_freeButton);
        bar.AddChild(_gridSizeList);
        UpdatePlacementUi();
    }

    private void BuildLibraryPanel()
    {
        VBoxContainer column = _shell.Left;
        column.AddChild(Shell.Heading("Library"));
        _paletteSearch = new LineEdit { PlaceholderText = T("library.search"), ClearButtonEnabled = true };
        _paletteSearch.TextChanged += _ => FillPalette();
        column.AddChild(_paletteSearch);

        var categories = new HFlowContainer();
        var group = new ButtonGroup();
        AddCategoryButton(categories, group, T("library.all"), null);
        foreach (CatalogCategory category in _main.Catalog.Categories)
        {
            if (_main.Catalog.Placeable(category.Id).Any())
            {
                AddCategoryButton(categories, group, _main.Catalog.CategoryDisplayName(category.Id), category.Id);
            }
        }

        AddCategoryButton(categories, group, T("library.blocks"), BlocksCategory);

        column.AddChild(categories);

        _palette = new ItemList
        {
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            IconMode = ItemList.IconModeEnum.Top,
            FixedIconSize = new Vector2I(72, 72),
            FixedColumnWidth = 84,
            MaxColumns = 0,
            SameColumnWidth = true,
            MaxTextLines = 2,
            FocusMode = Control.FocusModeEnum.None,
        };
        _palette.ItemSelected += index =>
        {
            if (_categoryId == BlocksCategory)
            {
                StartPlacingBlock((int)index);
            }
            else
            {
                StartPlacing(_paletteAssets[(int)index]);
            }
        };
        column.AddChild(_palette);
        BuildBlockActions(column);
        _assetInfo = new Label
        {
            Modulate = Shell.Muted,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            CustomMinimumSize = new Vector2(0.0f, 66.0f),
        };
        column.AddChild(_assetInfo);
        FillPalette();
    }

    private void AddCategoryButton(Container parent, ButtonGroup group, string text, string? categoryId)
    {
        Button button = Shell.MakeButton(text, null);
        button.ToggleMode = true;
        button.ButtonGroup = group;
        button.ButtonPressed = categoryId == _categoryId;
        button.Pressed += () =>
        {
            _categoryId = categoryId;
            FillPalette();
        };
        parent.AddChild(button);
    }

    private void BuildPropertiesPanel()
    {
        VBoxContainer column = _shell.Right;
        column.AddChild(Shell.Heading(T("props.heading")));
        _noSelection = new Label
        {
            Text = T("props.none"),
            Modulate = Shell.Muted,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
        };
        column.AddChild(_noSelection);
        BuildSaveBlockButton(column);

        _selectionBox = new VBoxContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        _itemName = new LineEdit { TooltipText = T("props.name.tooltip") };
        _itemName.TextSubmitted += text => RenameSelected(text);
        _selectionBox.AddChild(_itemName);
        _itemInfo = new Label { Modulate = Shell.Muted, AutowrapMode = TextServer.AutowrapMode.WordSmart };
        _selectionBox.AddChild(_itemInfo);

        var grid = new GridContainer { Columns = 2 };
        grid.AddThemeConstantOverride("h_separation", 12);
        // Plan 41: a field moves only its own axis, and shows the real place to the millimetre.
        _itemX = AddNumber(grid, "X (m)", -7.0, 7.0, Placement.ValueStep, value => MoveSelectedX(value));
        _itemZ = AddNumber(grid, "Z (m)", -5.0, 5.0, Placement.ValueStep, value => MoveSelectedZ(value));
        _itemHeight = AddNumber(grid, T("props.height"), 0.0, 5.0, 0.05, value => SetSelectedHeight((float)value));
        // Up to 360: an arrow up from 359 gives 360, which Placement.AlignYaw turns into 0.
        _itemYaw = AddNumber(grid, T("props.yaw"), 0.0, 360.0, Placement.YawValueStep, value => SetSelectedYaw((float)value));
        ApplyFieldSteps();
        _selectionBox.AddChild(grid);

        _paramBox = new VBoxContainer();
        _selectionBox.AddChild(_paramBox);

        var actionRow = new HBoxContainer();
        actionRow.AddChild(Shell.MakeButton(T("props.rotate"), () => RotateSelected(), "R"));
        actionRow.AddChild(Shell.MakeButton(T("props.duplicate"), () => DuplicateSelected(), "Ctrl+D"));
        actionRow.AddChild(Shell.MakeButton(T("common.delete"), DeleteSelected, "Delete"));
        _selectionBox.AddChild(actionRow);

        _selectionBox.AddChild(new HSeparator());
        _selectionBox.AddChild(Shell.Heading(T("props.ports")));
        _itemTags = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        _selectionBox.AddChild(_itemTags);
        _itemTagsBox = new VBoxContainer();
        _selectionBox.AddChild(_itemTagsBox);
        column.AddChild(_selectionBox);
    }

    private SpinBox AddNumber(Container parent, string label, double min, double max, double step, Action<double> changed)
    {
        parent.AddChild(new Label { Text = label });
        var box = new SpinBox { MinValue = min, MaxValue = max, Step = step, CustomMinimumSize = new Vector2(120.0f, 0.0f) };
        box.ValueChanged += value =>
        {
            if (!_updatingSelectionUi)
            {
                changed(value);
            }
        };
        parent.AddChild(box);
        return box;
    }

    /// <summary>One row per parameter the selected asset lets the user change.</summary>
    private void FillParams(SceneItem item, CatalogAsset asset)
    {
        foreach (Node child in _paramBox.GetChildren())
        {
            _paramBox.RemoveChild(child);
            child.QueueFree();
        }

        IReadOnlyList<ParamField> fields = ItemParams.Editable(asset);
        ParamFieldNames = fields.Select(field => field.Name).ToArray();
        EmitChoiceIds = Array.Empty<string>();
        if (fields.Count == 0)
        {
            return;
        }

        _paramBox.AddChild(new HSeparator());
        _paramBox.AddChild(Shell.Heading(T("props.settings")));
        var grid = new GridContainer { Columns = 2 };
        grid.AddThemeConstantOverride("h_separation", 12);
        if (asset.Behaviour == AssetBehaviours.Emitter)
        {
            grid.AddChild(new Label { Text = "Item", TooltipText = T("props.item.tooltip"), MouseFilter = Control.MouseFilterEnum.Stop });
            grid.AddChild(BuildItemChoice(item, asset));
        }

        if (asset.Behaviour == AssetBehaviours.Sign)
        {
            grid.AddChild(new Label { Text = T("props.text"), TooltipText = TextTooltip, MouseFilter = Control.MouseFilterEnum.Stop });
            grid.AddChild(BuildTextField(item));
        }

        foreach (ParamField field in fields)
        {
            string name = field.Name;
            double value = item.Param(name, asset, field.Default);
            (string label, string tooltip) = asset.Behaviour == AssetBehaviours.Robot ? RobotParamText(name) : ParamText(name);
            grid.AddChild(new Label { Text = label, TooltipText = tooltip, MouseFilter = Control.MouseFilterEnum.Stop });
            if (name == SignText.SizeParam && asset.Behaviour == AssetBehaviours.Sign)
            {
                var sizes = new OptionButton { TooltipText = tooltip, CustomMinimumSize = new Vector2(120.0f, 0.0f) };
                sizes.AddItem(T("props.size.small"));
                sizes.AddItem(T("props.size.medium"));
                sizes.AddItem(T("props.size.large"));
                sizes.Select((int)SignText.SizeOf(value));
                sizes.ItemSelected += index =>
                {
                    if (!_updatingSelectionUi)
                    {
                        SetSelectedParam(name, index);
                    }
                };
                grid.AddChild(sizes);
            }
            else if (field.IsToggle)
            {
                var check = new CheckBox { ButtonPressed = value > 0.5, FocusMode = Control.FocusModeEnum.None, TooltipText = tooltip };

                // A belt that always runs has no tags, so a second direction or a speed from the PLC means nothing (plans 12 and 40).
                check.Disabled = name is SceneTags.TwoWay or SceneTags.SpeedFromPlc && item.Param(SceneTags.AlwaysOn, asset, 0.0) > 0.5;

                // A crane in jog mode has no target (plan 44).
                check.Disabled |= name == SceneTags.StackerTargetNumber && item.Param(SceneTags.StackerJog, asset, 0.0) > 0.5;
                check.Toggled += on => SetSelectedParam(name, on ? 1.0 : 0.0);
                grid.AddChild(check);
            }
            else
            {
                var box = new SpinBox
                {
                    MinValue = field.Min,
                    MaxValue = field.Max,
                    Step = field.Step,
                    Value = value,
                    CustomMinimumSize = new Vector2(120.0f, 0.0f),
                    TooltipText = tooltip,
                };
                box.ValueChanged += changed => SetSelectedParam(name, changed);

                // The ramp time only means something with a speed from the PLC (plan 40).
                if (name == SceneTags.RobotLineSpeed)
                {
                    box.Editable = item.Param(SceneTags.RobotPointTarget, asset, 0.0) > 0.5;
                }

                if (name == SceneTags.RampTime)
                {
                    box.Editable = item.Param(SceneTags.SpeedFromPlc, asset, 0.0) > 0.5 && item.Param(SceneTags.AlwaysOn, asset, 0.0) < 0.5;
                }

                grid.AddChild(box);
            }
        }

        _paramBox.AddChild(grid);
        if (asset.Behaviour == AssetBehaviours.Robot)
        {
            FillRobotPanel(item, FactorySim.Core.Robot.RobotGeometry.FromParams((key, fallback) => item.Param(key, asset, fallback)));
        }
    }

    private static (string Label, string Tooltip) RobotParamText(string name) => name switch
    {
        "speed" => (T("param.robot.speed"), T("param.robot.speed.tip")),
        "pedestal" => (T("param.pedestal"), T("param.pedestal.tip")),
        "maxLoad" => (T("param.maxLoad"), T("param.maxLoad.tip")),
        _ => ParamText(name),
    };

    private static string TextTooltip =>
        T("props.text.tooltip", SignText.MaxLength, SignText.MaxLines);

    /// <summary>The text of a sign: several lines, applied when the field loses focus (one step for undo).</summary>
    private TextEdit BuildTextField(SceneItem item)
    {
        var field = new TextEdit
        {
            Text = item.Text ?? string.Empty,
            PlaceholderText = item.Name,
            CustomMinimumSize = new Vector2(160.0f, 72.0f),
            WrapMode = TextEdit.LineWrappingMode.Boundary,
            TooltipText = TextTooltip,
        };
        string itemId = item.Id;
        field.FocusExited += () =>
        {
            // Leaving the field can happen while the panel is rebuilt: apply after this frame, never in the middle of it.
            string text = field.Text;
            if (!_updatingSelectionUi)
            {
                Callable.From(() => SetItemText(itemId, text)).CallDeferred();
            }
        };
        return field;
    }

    /// <summary>The list *Item* of an emitter: what the asset says, and every item that fits through the portal.</summary>
    private OptionButton BuildItemChoice(SceneItem item, CatalogAsset asset)
    {
        IReadOnlyList<CatalogAsset> items = EmitterItems.Choices(asset, _main.Catalog);
        string standard = asset.Emits is { } own && _main.Catalog.Find(own) is { } ownAsset ? T("props.item.standard", AssetCatalog.DisplayName(ownAsset)) : T("props.item.standard.boxes");
        EmitChoiceIds = new[] { string.Empty }.Concat(items.Select(choice => choice.Id)).ToArray();

        var list = new OptionButton { CustomMinimumSize = new Vector2(160.0f, 0.0f), TooltipText = T("props.item.list.tooltip") };
        list.AddItem(standard);
        foreach (CatalogAsset choice in items)
        {
            list.AddItem(AssetCatalog.DisplayName(choice));
        }

        int selected = item.Emits is null ? 0 : Array.IndexOf(EmitChoiceIds.ToArray(), item.Emits);
        list.Select(Math.Max(selected, 0));
        list.ItemSelected += index =>
        {
            if (!_updatingSelectionUi)
            {
                SetSelectedEmits(index == 0 ? null : EmitChoiceIds[(int)index]);
            }
        };
        return list;
    }

    private static (string Label, string Tooltip) ParamText(string name) => name switch
    {
        "speed" => (T("param.speed"), T("param.speed.tip")),
        "rollSpeed" => (T("param.rollSpeed"), T("param.rollSpeed.tip")),
        "feedSpeed" => (T("param.feedSpeed"), T("param.feedSpeed.tip")),
        "pushSpeed" => (T("param.pushSpeed"), T("param.pushSpeed.tip")),
        "tableSpeed" => (T("param.tableSpeed"), T("param.tableSpeed.tip")),
        "leafSpeed" => (T("param.leafSpeed"), T("param.leafSpeed.tip")),
        "speedZ" => (T("param.speedZ"), T("param.speedZ.tip")),
        "turnSpeed" => (T("param.turnSpeed"), T("param.turnSpeed.tip")),
        "swingSpeed" => (T("param.swingSpeed"), T("param.swingSpeed.tip")),
        "deckSpeed" => (T("param.deckSpeed"), T("param.deckSpeed.tip")),
        "driveSpeed" => (T("param.driveSpeed"), T("param.driveSpeed.tip")),
        "hoistSpeed" => (T("param.hoistSpeed"), T("param.hoistSpeed.tip")),
        "forkSpeed" => (T("param.forkSpeed"), T("param.forkSpeed.tip")),
        "jog" => (T("param.jog"), T("param.jog.tip")),
        "targetNumber" => (T("param.targetNumber"), T("param.targetNumber.tip")),
        "positionNumber" => (T("param.positionNumber"), T("param.positionNumber.tip")),
        "pointTarget" => (T("param.pointTarget"), T("param.pointTarget.tip")),
        "lineSpeed" => (T("param.lineSpeed"), T("param.lineSpeed.tip")),
        "size" => (T("param.size"), T("param.size.tip")),
        "machineTime" => (T("param.machineTime"), T("param.machineTime.tip")),
        "start" => (T("param.start"), T("param.start.tip")),
        "decimals" => (T("param.decimals"), T("param.decimals.tip")),
        "maxInflow" => (T("param.maxInflow"), T("param.maxInflow.tip")),
        "maxOutflow" => (T("param.maxOutflow"), T("param.maxOutflow.tip")),
        "interval" => (T("param.interval"), T("param.interval.tip")),
        "highRatio" => (T("param.highRatio"), T("param.highRatio.tip")),
        "seed" => (T("param.seed"), T("param.seed.tip")),
        "range" => (T("param.range"), T("param.range.tip")),
        "post" => (T("param.post"), T("param.post.tip")),
        "alwaysOn" => (T("param.alwaysOn"), T("param.alwaysOn.tip")),
        "twoWay" => (T("param.twoWay"), T("param.twoWay.tip")),
        "speedFromPlc" => (T("param.speedFromPlc"), T("param.speedFromPlc.tip")),
        "rampTime" => (T("param.rampTime"), T("param.rampTime.tip")),
        "bistable" => (T("param.bistable"), T("param.bistable.tip")),
        "pulseDistance" => (T("param.pulseDistance"), T("param.pulseDistance.tip")),
        "reverse" => (T("param.reverse"), T("param.reverse.tip")),
        "side" => (T("param.side"), T("param.side.tip")),
        "gap" => (T("param.gap"), T("param.gap.tip")),
        _ => (name, name),
    };

    private void BuildFileDialog()
    {
        _fileDialog = new FileDialog
        {
            Access = FileDialog.AccessEnum.Filesystem,
            Filters = new[] { T("file.filter", FileExtension, ScenePaths.LegacyExtension) },
            Size = new Vector2I(820, 520),
        };
        _fileDialog.FileSelected += path =>
        {
            Action<string>? action = _onFileChosen;
            _onFileChosen = null;
            action?.Invoke(path);
        };
        AddChild(_fileDialog);
    }

    private void BuildFloorDialog()
    {
        _floorDialog = new ConfirmationDialog { Title = T("floor.title"), OkButtonText = T("common.apply"), CancelButtonText = T("common.cancel"), Size = new Vector2I(340, 150) };
        var grid = new GridContainer { Columns = 2 };
        grid.AddThemeConstantOverride("h_separation", 12);
        grid.AddChild(new Label { Text = T("floor.length") });
        _floorLength = new SpinBox { MinValue = Scene.MinFloor, MaxValue = Scene.MaxFloor, Step = Scene.FloorStep, CustomMinimumSize = new Vector2(110.0f, 0.0f) };
        grid.AddChild(_floorLength);
        grid.AddChild(new Label { Text = T("floor.width") });
        _floorWidth = new SpinBox { MinValue = Scene.MinFloor, MaxValue = Scene.MaxFloor, Step = Scene.FloorStep, CustomMinimumSize = new Vector2(110.0f, 0.0f) };
        grid.AddChild(_floorWidth);
        _floorDialog.AddChild(grid);
        _floorDialog.Confirmed += () => SetFloor(_floorLength.Value, _floorWidth.Value);
        AddChild(_floorDialog);
    }

    private void AskFloor()
    {
        _floorLength.Value = _main.Scene.Floor.Length;
        _floorWidth.Value = _main.Scene.Floor.Width;
        _floorDialog.PopupCentered();
    }

    /// <summary>Makes the floor of the scene this size (rounded to half a metre). One step for undo. Returns an error text, or null.</summary>
    public string? SetFloor(double length, double width)
    {
        FloorSize before = _main.Scene.Floor;
        _history.Record(_main.Scene);
        try
        {
            _main.Scene.SetFloor(length, width);
        }
        catch (SceneException e)
        {
            _history.DropLast();
            ShowStatus(e.Message, isError: true);
            return e.Message;
        }

        if (_main.Scene.Floor == before)
        {
            _history.DropLast();
            return null;
        }

        string? error = Rebuild();
        ShowStatus(T("floor.status", _main.Scene.Floor.Length, _main.Scene.Floor.Width));
        return error;
    }

    private void BuildRenumberDialog()
    {
        _renumberDialog = new ConfirmationDialog
        {
            Title = T("scene.renumber.title"),
            DialogText = T("scene.renumber.confirm"),
            DialogAutowrap = true,
            OkButtonText = T("common.apply"),
            CancelButtonText = T("common.cancel"),
            Size = new Vector2I(460, 170),
        };
        _renumberDialog.Confirmed += () => RenumberAddresses();
        _main.AddChild(_renumberDialog);
    }

    private void BuildSimTagsDialog()
    {
        _simTagsDialog = new ConfirmationDialog
        {
            Title = T("simtags.title"), OkButtonText = T("common.apply"), CancelButtonText = T("common.cancel"), Size = new Vector2I(420, 190),
        };
        var column = new VBoxContainer();
        column.AddChild(new Label { Text = T("simtags.intro"), AutowrapMode = TextServer.AutowrapMode.WordSmart });
        (string Name, string Tip)[] options =
        {
            (SceneTags.SimPaused, T("simtags.paused.tip")),
            (SceneTags.SimReset, T("simtags.reset.tip")),
        };
        foreach ((string name, string tip) in options)
        {
            var check = new CheckBox { Text = $"{name} — {tip}" };
            _simTagChecks[name] = check;
            column.AddChild(check);
        }

        _simTagsDialog.AddChild(column);
        _simTagsDialog.Confirmed += () => SetSimTags(_simTagChecks.Where(pair => pair.Value.ButtonPressed).Select(pair => pair.Key).ToArray());
        AddChild(_simTagsDialog);
    }

    private void AskSimTags()
    {
        foreach ((string name, CheckBox check) in _simTagChecks)
        {
            check.ButtonPressed = _main.Scene.SimTags.Contains(name);
        }

        _simTagsDialog.PopupCentered();
    }

    /// <summary>
    /// Switches on exactly these optional simulation tags (plan 14) and builds the tags again.
    /// One step for undo. Returns an error text, or null.
    /// </summary>
    public string? SetSimTags(IReadOnlyList<string> names)
    {
        string[] before = _main.Scene.SimTags.ToArray();
        _history.Record(_main.Scene);
        try
        {
            _main.Scene.SetSimTags(names);
        }
        catch (SceneException e)
        {
            _history.DropLast();
            ShowStatus(e.Message, isError: true);
            return e.Message;
        }

        if (_main.Scene.SimTags.SequenceEqual(before))
        {
            _history.DropLast();
            return null;
        }

        string? error = Rebuild();
        ShowStatus(_main.Scene.SimTags.Count == 0
            ? T("simtags.off")
            : T("simtags.on", string.Join(", ", _main.Scene.SimTags)));
        return error;
    }

    private void AskFile(bool save, bool own, Action<string> action)
    {
        System.IO.Directory.CreateDirectory(ProjectSettings.GlobalizePath(UserScenesFolder));
        _onFileChosen = action;
        _fileDialog.FileMode = save ? FileDialog.FileModeEnum.SaveFile : FileDialog.FileModeEnum.OpenFile;
        _fileDialog.Title = (save, own) switch
        {
            (true, _) => T("file.export.title"),
            (false, true) => T("file.open.title"),
            _ => T("file.import.title"),
        };
        _fileDialog.CurrentDir = own
            ? ProjectSettings.GlobalizePath(UserScenesFolder)
            : System.Environment.GetFolderPath(System.Environment.SpecialFolder.MyDocuments);
        if (save)
        {
            _fileDialog.CurrentFile = System.IO.Path.GetFileName(DefaultSavePath());
        }

        _fileDialog.PopupCentered();
    }

    private void FillPalette()
    {
        _palette.Clear();
        _paletteAssets.Clear();
        if (_categoryId == BlocksCategory)
        {
            FillBlockPalette();
            return;
        }

        _paletteBlocks.Clear();
        _blockActions.Visible = false;
        foreach (CatalogAsset asset in _main.Catalog.Search(_paletteSearch.Text, _categoryId))
        {
            Texture2D? icon = ResourceLoader.Exists("res://" + asset.Thumbnail) ? GD.Load<Texture2D>("res://" + asset.Thumbnail) : null;
            int index = _palette.AddItem(AssetCatalog.DisplayName(asset), icon);
            _palette.SetItemTooltip(index, asset.IsFunctional
                ? T("library.works", AssetCatalog.DisplayName(asset))
                : T("library.visual", AssetCatalog.DisplayName(asset)));
            if (!asset.IsFunctional)
            {
                _palette.SetItemCustomFgColor(index, Shell.Muted);
            }

            _paletteAssets.Add(asset);
        }

        _assetInfo.Text = _paletteAssets.Count == 0 ? T("library.none") : T("library.grey");
    }

    private void StartPlacing(CatalogAsset asset)
    {
        CancelPlacing();
        Select(null);
        _placing = asset;
        _placingYaw = 0.0f;
        _ghost = Models.Instantiate(asset.Id);
        _ghost.Name = "PlacingGhost";
        _ghost.Position = new Vector3(0.0f, (float)asset.OriginHeight, 0.0f);
        MakeTranslucent(_ghost);
        _main.AddChild(_ghost);
        _assetInfo.Text = T("library.info", AssetCatalog.DisplayName(asset), asset.Size[0], asset.Size[2], asset.Size[1])
            + (asset.IsFunctional ? T("library.info.works") : T("library.info.visual"));
        ShowStatus(T("library.place", AssetCatalog.DisplayName(asset)));
    }

    private void CancelPlacing(bool keepPaletteChoice = false)
    {
        _ghost?.QueueFree();
        _ghost = null;
        _placing = null;
        _placingBlock = null;
        _placeSnap = null;
        _snapDot.Visible = false;
        if (!keepPaletteChoice)
        {
            _palette?.DeselectAll();
        }
    }

    /// <summary>Draws a model half see-through, so it reads as "not placed yet".</summary>
    private static void MakeTranslucent(Node node)
    {
        if (node is GeometryInstance3D geometry)
        {
            geometry.Transparency = 0.45f;
        }

        foreach (Node child in node.GetChildren())
        {
            MakeTranslucent(child);
        }
    }

    private void UpdateModeButtons()
    {
        _designButton.SetPressedNoSignal(DesignMode);
        _simulateButton.SetPressedNoSignal(!DesignMode);
    }

    private void UpdateHistoryButtons()
    {
        _undoButton.Disabled = !_history.CanUndo;
        _redoButton.Disabled = !_history.CanRedo;
    }

    private void UpdateOverlapWarning()
    {
        IReadOnlyList<(SceneItem First, SceneItem Second)> pairs = SceneOverlap.Find(_main.Scene, _main.Catalog);
        OverlapWarning = pairs.Count switch
        {
            0 => string.Empty,
            1 => T("warn.overlap.one", pairs[0].First.Name, pairs[0].Second.Name),
            _ => T("warn.overlap.many", pairs.Count, pairs[0].First.Name, pairs[0].Second.Name),
        };
        IReadOnlyList<SceneItem> unpaired = SensorPairing.Unpaired(_main.Scene, _main.Catalog);
        SensorWarning = unpaired.Count switch
        {
            0 => string.Empty,
            1 => T("warn.sensor.one", unpaired[0].Name),
            _ => T("warn.sensor.many", unpaired.Count, unpaired[0].Name),
        };
        string both = OverlapWarning.Length > 0 && SensorWarning.Length > 0 ? "   " : string.Empty;
        _shell.StatusWarning.Text = DesignMode ? OverlapWarning + both + SensorWarning : string.Empty;
        UpdateOverlapMarkers();
    }

    /// <summary>An orange, see-through box round every item that stands through another one. Not in simulate mode.</summary>
    private void UpdateOverlapMarkers()
    {
        foreach (Node child in _overlapRoot.GetChildren())
        {
            _overlapRoot.RemoveChild(child);
            child.QueueFree();
        }

        if (!DesignMode)
        {
            return;
        }

        foreach (SceneItem item in SceneOverlap.Involved(_main.Scene, _main.Catalog))
        {
            if (_main.Catalog.Find(item.Asset) is not { } asset)
            {
                continue;
            }

            var size = new Vector3((float)(asset.BoundsMax[0] - asset.BoundsMin[0]), (float)(asset.BoundsMax[1] - asset.BoundsMin[1]),
                (float)(asset.BoundsMax[2] - asset.BoundsMin[2]));
            var middle = new Vector3((float)(asset.BoundsMin[0] + asset.BoundsMax[0]) / 2.0f, (float)(asset.BoundsMin[1] + asset.BoundsMax[1]) / 2.0f,
                (float)(asset.BoundsMin[2] + asset.BoundsMax[2]) / 2.0f);
            var holder = new Node3D { Name = "Overlap_" + item.Id, Position = new Vector3((float)item.X, (float)item.Y, (float)item.Z),
                RotationDegrees = new Vector3(0.0f, (float)item.Yaw, 0.0f) };
            holder.AddChild(Shapes.BoxMesh(size, Shapes.Unshaded(new Color(1.0f, 0.45f, 0.1f, 0.35f)), middle));
            _overlapRoot.AddChild(holder);
        }
    }

    private void OnSceneChanged()
    {
        if (FlashId is not null && _main.Scene.Find(FlashId) is null)
        {
            ClearFlash();
        }

        _selection.RemoveAll(id => _main.Scene.Find(id) is null);
        if (_selectedId is not null && _main.Scene.Find(_selectedId) is null)
        {
            _selectedId = _selection.Count > 0 ? _selection[^1] : null;
        }

        if (IsNodeReady())
        {
            UpdateSelectionUi();
            UpdateOverlapWarning();
            UpdateHistoryButtons();
        }
    }

    private void UpdateSelectionUi()
    {
        SceneItem? item = _selectedId is null ? null : _main.Scene.Find(_selectedId);
        CatalogAsset? asset = item is null ? null : _main.Catalog.Find(item.Asset);
        bool group = _selection.Count > 1;
        _saveBlockButton.Visible = group && DesignMode;
        _selectionBox.Visible = !group && item is not null && asset is not null;
        _noSelection.Visible = !_selectionBox.Visible;
        _highlight.Visible = !group && item is not null && asset is not null && DesignMode;
        UpdateGroupMarks(group);
        if (group)
        {
            ParamFieldNames = Array.Empty<string>();
            EmitChoiceIds = Array.Empty<string>();
            _noSelection.Text = T("props.multi", _selection.Count);
            return;
        }

        _noSelection.Text = T("props.none.shift");
        if (item is null || asset is null)
        {
            ParamFieldNames = Array.Empty<string>();
            return;
        }

        _updatingSelectionUi = true;
        _itemName.Text = item.Name;
        double reachX = Math.Max(_main.Scene.Floor.Length / 2.0, _main.Scene.Items.Max(other => Math.Abs(other.X)) + 1.0);
        double reachZ = Math.Max(_main.Scene.Floor.Width / 2.0, _main.Scene.Items.Max(other => Math.Abs(other.Z)) + 1.0);
        _itemX.MinValue = -reachX;
        _itemX.MaxValue = reachX;
        _itemZ.MinValue = -reachZ;
        _itemZ.MaxValue = reachZ;
        _itemX.Value = item.X;
        _itemZ.Value = item.Z;
        _itemHeight.Value = item.Y;
        _itemYaw.Value = item.Yaw;
        _updatingSelectionUi = false;
        _itemInfo.Text = T("library.info", AssetCatalog.DisplayName(asset), asset.Size[0], asset.Size[2], asset.Size[1]);
        FillParams(item, asset);

        FillPorts(item, asset);

        PlaceMarker(_highlight, item, asset);
    }

    /// <summary>
    /// <i>Aansluitingen</i> (plan 43): per tag of the part its area and a field with the address, in the colour of an own address when
    /// the user chose it, and a button ↺ that makes it automatic again. A field applies on Enter or when it loses the focus; the
    /// epoch makes the field that was replaced by the new panel stand down.
    /// </summary>
    private void FillPorts(SceneItem item, CatalogAsset asset)
    {
        _portsEpoch++;
        int epoch = _portsEpoch;
        _portFields.Clear();
        _portVariables.Clear();
        foreach (Node child in _itemTagsBox.GetChildren())
        {
            _itemTagsBox.RemoveChild(child);
            child.QueueFree();
        }

        var names = SceneTags.TagsOf(item, asset).Select(tag => tag.Name).ToHashSet();
        TagMapEntry[] entries = _main.TagMap.Entries.Where(entry => names.Contains(entry.Name)).ToArray();
        _itemTags.Visible = !asset.IsFunctional || entries.Length == 0;
        _itemTags.Text = !asset.IsFunctional ? T("props.tags.visual") : T("props.tags.none");
        foreach (TagMapEntry entry in entries)
        {
            string tag = entry.Name;
            _itemTagsBox.AddChild(new Label { Text = $"{tag}  ({IoList.ModbusText(entry)})", Modulate = Shell.Muted });
            _portFields.Add((tag, entry.IecAddress ?? string.Empty, entry.OwnAddress == true));
            AddPortField(epoch, entry.IecAddress ?? string.Empty, entry.OwnAddress == true, T("io.address.tooltip"),
                text => SetTagAddress(tag, text), () => ResetTagAddress(tag), T("props.ports.auto"));
            _portVariables.Add((tag, entry.Variable ?? string.Empty, entry.OwnVariable == true));
            AddPortField(epoch, entry.Variable ?? string.Empty, entry.OwnVariable == true, T("io.variable.tooltip"),
                text => SetTagVariable(tag, text), () => ResetTagVariable(tag), T("props.ports.auto.name"));
        }
    }

    /// <summary>One field with a button ↺ in <i>Aansluitingen</i>: Enter or leaving the field applies it, unless the panel was built again meanwhile.</summary>
    private void AddPortField(int epoch, string shown, bool own, string tooltip, Action<string> apply, Action reset, string resetTooltip)
    {
        var row = new HBoxContainer();
        var field = new LineEdit
        {
            Text = shown,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            TooltipText = own ? T("props.ports.own.tooltip") : tooltip,
        };
        if (own)
        {
            field.AddThemeColorOverride("font_color", Shell.Accent);
        }

        field.TextSubmitted += text =>
        {
            if (epoch == _portsEpoch)
            {
                apply(text);
            }
        };
        field.FocusExited += () =>
        {
            if (epoch == _portsEpoch && field.Text.Trim() != shown)
            {
                apply(field.Text);
            }
        };
        row.AddChild(field);
        Button auto = Shell.MakeButton("↺", () => reset(), resetTooltip);
        auto.Disabled = !own;
        row.AddChild(auto);
        _itemTagsBox.AddChild(row);
    }

    /// <summary>One yellow marker on the floor under every selected item when there are several.</summary>
    private void UpdateGroupMarks(bool group)
    {
        int wanted = group && DesignMode ? _selection.Count : 0;
        while (_groupMarks.Count < wanted)
        {
            var mark = new MeshInstance3D { Name = "GroupMark", Mesh = new PlaneMesh { Size = Vector2.One }, MaterialOverride = _highlight.MaterialOverride };
            _main.AddChild(mark);
            _groupMarks.Add(mark);
        }

        for (int i = 0; i < _groupMarks.Count; i++)
        {
            SceneItem? member = i < wanted ? _main.Scene.Find(_selection[i]) : null;
            CatalogAsset? memberAsset = member is null ? null : _main.Catalog.Find(member.Asset);
            _groupMarks[i].Visible = member is not null && memberAsset is not null;
            if (member is not null && memberAsset is not null)
            {
                PlaceMarker(_groupMarks[i], member, memberAsset);
            }
        }
    }

    private static void PlaceMarker(MeshInstance3D marker, SceneItem item, CatalogAsset asset)
    {
        (double minX, double maxX, double minZ, double maxZ) = ScenePicking.Footprint(item, asset);
        ((PlaneMesh)marker.Mesh).Size = new Vector2((float)(maxX - minX) + 0.2f, (float)(maxZ - minZ) + 0.2f);
        marker.RotationDegrees = new Vector3(0.0f, (float)item.Yaw, 0.0f);
        // The footprint need not be centred on the origin: shift the marker to its middle.
        var centre = new Vector3((float)(minX + maxX) / 2.0f, 0.0f, (float)(minZ + maxZ) / 2.0f);
        marker.Position = new Vector3((float)item.X, 0.012f, (float)item.Z) + marker.Basis * centre;
    }

    private string? Rebuild()
    {
        string? error = _main.ApplyScene(_main.Scene);
        if (error is not null)
        {
            ShowStatus(error, isError: true);
        }
        else if (_main.TagNotice.Length > 0)
        {
            ShowStatus(_main.TagNotice);
        }

        UpdateSelectionUi();
        UpdateHistoryButtons();
        return error;
    }

    private string? Report(string? error, string success)
    {
        ShowStatus(error is null ? success : T("common.failed", error), isError: error is not null);
        return error;
    }

    /// <summary>Shows a line in the status bar, in orange for an error.</summary>
    public void ShowMessage(string text, bool isError) => ShowStatus(text, isError);

    private void ShowStatus(string text, bool isError = false)
    {
        if (_shell is null)
        {
            return;
        }

        _shell.StatusMessage.Text = text;
        _shell.StatusMessage.Modulate = isError ? Warning : Colors.White;
    }

    private static string Display(string path) =>
        path.StartsWith("user://", StringComparison.Ordinal) ? ProjectSettings.GlobalizePath(path) : path;
}

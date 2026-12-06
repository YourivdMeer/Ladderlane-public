using System;
using System.Collections.Generic;
using System.Linq;
using FactorySim.Core.Scenes;
using FactorySim.Core.Tags;
using Godot;

namespace FactorySim.App;

/// <summary>
/// Self-test "operator" (plan 42): the operator panel with the editor's own operations and the panel state.
/// 1. MVP scene: the fixed tags are there, no strip. 2. A new scene: no fixed tags, the buttons Start and Stop are
/// gone. 3. Two rows of elements: tags with the right direction, type and distinct addresses; the strip shows.
/// 4. Operating through the panel state; lamp and display follow forced tags (a few frames later). 5. Moving an
/// element changes no tag; undo puts it back. 6. Save and open. 7. The check mark refuses while a name is taken.
/// 8. Reset. (Detaching into a window follows with the window.)
/// </summary>
public partial class SelfTest
{
    private int _opPhase;
    private bool _opPass = true;
    private int _opWaited;
    private (string Id, int Steps)? _opRenameCheck;

    private void RunOperatorFrame()
    {
        if (_opPhase == 0)
        {
            BuildOperator();
            _opPhase = 1;
            return;
        }

        _opWaited++;
        if (_opWaited == 1)
        {
            RunOperatorRenameCheck();
            return;
        }

        if (_opWaited < 5)
        {
            return;
        }

        Ui.PanelView view = Main.Hud.PanelView;
        string? lamp = view.Widgets.Keys.FirstOrDefault(id => Main.Scene.Panel.Find(id)?.Name == "Klaar");
        string? display = view.Widgets.Keys.FirstOrDefault(id => Main.Scene.Panel.Find(id)?.Name == "Teller");
        OperatorCheck("lamp lit by its tag, display shows 123",
            lamp is not null && display is not null && view.LampColor(lamp) is { } colour && colour.G > 0.5f
            && view.DisplayValue(display) == "123");
        SaveScreenshot(suffix: "_operator");
        _reported = true;
        GD.Print(_opPass ? "SELFTEST RESULT: PASS" : "SELFTEST RESULT: FAIL");
        GetTree().Quit(_opPass ? 0 : 1);
    }

    private void RunOperatorRenameCheck()
    {
        if (_opRenameCheck is { } rename)
        {
            // After the deferred refresh one undo must take the whole rename back (not two steps for one rename).
            string? before = Main.Scene.Panel.Find(rename.Id)?.Name;
            Editor.Undo();
            string? after = Main.Scene.Panel.Find(rename.Id)?.Name;
            OperatorCheck($"one rename is one undo step ('{before}' then '{after}')", before == "Hernoemd" && after is not null && after != "Hernoemd");
        }

        // The undo built the scene again, so the forced tags start here.
        Main.Tags.Force("Klaar", true);
        Main.Tags.Force("Teller", 123);
    }

    private PanelElement? OperatorAdd(int row, PanelElementKind kind, string name)
    {
        PanelElement? added = null;
        string? error = Editor.EditPanel(scene => scene.AddPanelElement(row, int.MaxValue, kind, Main.Catalog, out added));
        if (error is not null || added is null)
        {
            return null;
        }

        string id = added.Id;
        string? renamed = Editor.EditPanel(scene => scene.RenamePanelElement(id, name, Main.Catalog));
        return renamed is null ? Main.Scene.Panel.Find(id) : null;
    }

    private string OperatorAddresses() =>
        string.Join("|", Main.TagMap.Entries.Select(entry => $"{entry.Name}:{entry.Area}:{entry.Offset}"));

    private void BuildOperator()
    {
        Editor.SetDesignMode(true);

        // 1. The MVP scene keeps its three fixed tags and has no strip.
        OperatorCheck("MVP scene opened", Editor.LoadFrom("res://scenes/mvp_sorting.fsscene.json") is null);
        OperatorCheck("fixed tags in the MVP scene, no strip, fixed buttons shown",
            Main.Scene.PanelFixed && Main.Tags.SensorNames.Contains("Start button") && Main.Tags.ActuatorNames.Contains("Run lamp")
            && !Main.Shell.PanelStrip.Visible && Main.Hud.FixedButtonsVisible && Main.Hud.DetachButton.Visible);

        // 2. A new scene from the menu has none of them.
        OperatorCheck("new scene opened", Editor.NewScene(false) is null);
        OperatorCheck("new scene: no fixed tags, only Sim running, buttons hidden",
            !Main.Scene.PanelFixed && !Main.Tags.SensorNames.Contains("Start button") && !Main.Tags.SensorNames.Contains("Stop button")
            && !Main.Tags.ActuatorNames.Contains("Run lamp") && Main.Tags.SensorNames.Contains("Sim running") && !Main.Hud.FixedButtonsVisible);

        // 3. Two rows of elements.
        PanelElement? start = OperatorAdd(0, PanelElementKind.Button, "Band start");
        PanelElement? stop = OperatorAdd(0, PanelElementKind.Button, "Band stop");
        PanelElement? auto = OperatorAdd(0, PanelElementKind.Switch, "Auto");
        PanelElement? estop = OperatorAdd(1, PanelElementKind.Estop, "Noodstop");
        PanelElement? speed = OperatorAdd(1, PanelElementKind.Knob, "Snelheid");
        PanelElement? counter = OperatorAdd(1, PanelElementKind.Display, "Teller");
        PanelElement? ready = OperatorAdd(1, PanelElementKind.Lamp, "Klaar");
        bool all = start is not null && stop is not null && auto is not null && estop is not null && speed is not null
            && counter is not null && ready is not null;
        OperatorCheck("seven elements added", all);
        if (!all)
        {
            return;
        }

        string speedId = speed!.Id;
        OperatorCheck("start value of the knob", Editor.EditPanel(scene => scene.SetPanelElementStart(speedId, 500, Main.Catalog)) is null);
        TagMapEntry? Entry(string name) => Main.TagMap.Entries.FirstOrDefault(entry => entry.Name == name);
        string[] names = { "Band start", "Band stop", "Auto", "Noodstop", "Snelheid", "Teller", "Klaar" };
        TagMapEntry?[] addresses = names.Select(Entry).ToArray();
        OperatorCheck("tags: direction, type, distinct addresses",
            addresses.All(entry => entry is not null)
            && Entry("Band start")!.Direction == TagDirection.Sensor && Entry("Klaar")!.Direction == TagDirection.Actuator
            && Entry("Snelheid")!.Direction == TagDirection.Sensor && Entry("Snelheid")!.Max == 1000
            && Entry("Teller")!.Direction == TagDirection.Actuator && Entry("Teller")!.Kind == TagKind.Int
            && addresses.Select(entry => (entry!.Area, entry.Offset)).Distinct().Count() == 7);
        OperatorCheck($"strip shows two rows ({Main.Hud.PanelView.RowCount})",
            Main.Shell.PanelStrip.Visible && Main.Hud.PanelView.RowCount == 2);

        // 4. Operating through the panel state.
        PanelState state = Main.Hud.PanelState;
        PanelSignal Signal(string name) => state.SensorValues().First(s => s.Name == name);
        state.Press(start!.Id);
        bool held = Signal("Band start").Value;
        state.Release(start.Id);
        bool released = !Signal("Band start").Value;
        state.Press(auto!.Id);
        state.Release(auto.Id);
        bool switchedOn = Signal("Auto").Value;
        bool estopOk = Signal("Noodstop").Value;
        state.Press(estop!.Id);
        state.Release(estop.Id);
        bool estopPushed = !Signal("Noodstop").Value;
        state.Turn(speedId, 3);
        int knob = Signal("Snelheid").Number;
        OperatorCheck($"button, switch, emergency stop, knob ({held}, {released}, {switchedOn}, {estopOk}, {estopPushed}, {knob})",
            held && released && switchedOn && estopOk && estopPushed && knob == 650);

        // 5. Moving an element changes no tag and no address; undo puts it back.
        string before = OperatorAddresses();
        string autoId = auto.Id;
        OperatorCheck("auto to the first row, first place",
            Editor.EditPanel(scene => scene.MovePanelElement(autoId, 0, 0, Main.Catalog)) is null);
        bool first = Main.Scene.Panel.Rows[0][0].Id == autoId;
        OperatorCheck("moving changes no tag or address", before == OperatorAddresses() && first);
        Editor.Undo();
        OperatorCheck("undo puts it back", Main.Scene.Panel.Rows[0][2].Id == autoId);

        // 6. Save and open.
        string json = Main.Scene.ToJson();
        Scene reopened = Scene.FromJson(json);
        OperatorCheck("save and open: same panel",
            reopened.ToJson() == json && reopened.Panel.Elements.Count() == 7 && !reopened.PanelFixed);

        // 7. The check mark refuses while a name is taken.
        PanelElement? taken = OperatorAdd(1, PanelElementKind.Lamp, "Run lamp");
        string? refused = Editor.SetPanelFixedChecked(true);
        OperatorCheck($"fixed tags refused while 'Run lamp' is taken ('{refused}')",
            taken is not null && refused is not null && !Main.Scene.PanelFixed);
        if (taken is not null)
        {
            string takenId = taken.Id;
            Editor.EditPanel(scene => scene.RemovePanelElement(takenId, Main.Catalog));
        }

        // 7b. The design window shows the same rows; adding and moving through it are the same operations.
        Ui.PanelDesigner designer = Editor.PanelDesigner;
        designer.Open();
        int tilesBefore = designer.TileIds.Count;
        string? addError = designer.Add(0, PanelElementKind.Lamp);
        string? added = designer.SelectedId;
        string? moveError = added is null ? "none added" : designer.Move(added, 1, 0);
        OperatorCheck($"design window: {tilesBefore} tiles, one added ({addError ?? "ok"}) and moved to row 2 ({moveError ?? "ok"})",
            tilesBefore == 7 && addError is null && moveError is null && designer.TileIds.Count == 8
            && Main.Scene.Panel.Rows[1][0].Id == added && designer.NewRowEnabled);
        OperatorCheck("design window: fixed check mark follows the scene", !designer.FixedChecked);
        designer.Select(added);
        LineEdit? field = designer.NameField;
        int undoSteps = 0;
        if (field is not null)
        {
            field.Text = "Hernoemd";
            field.EmitSignal(LineEdit.SignalName.TextSubmitted, "Hernoemd");
            _opRenameCheck = (added!, undoSteps);
        }

        OperatorCheck("design window: name field found", field is not null);
        designer.Hide();

        // 7c. Detach into a window of its own and back.
        Ui.Hud hud = Main.Hud;
        Editor.SetDesignMode(false);
        hud.DetachPanel();
        Ui.PanelWindow? window = hud.PanelWindowNode;
        OperatorCheck($"detached: the rows and the fixed buttons are in the window, the strip is gone (embedded: {window?.IsEmbedded()})",
            window is not null && hud.PanelView.GetWindow() == window && !Main.Shell.PanelStrip.Visible && hud.DetachButton.Visible);
        hud.TogglePanelWindow();
        OperatorCheck("attached again: the strip is back and the window is gone",
            !hud.PanelDetached && Main.Shell.PanelStrip.Visible && hud.PanelView.GetWindow() == GetTree().Root);
        Editor.SetDesignMode(true);

        // 8. Reset: the knob goes back to its start value (the panel state is new after every edit, so 500).
        Main.Hud.PanelState.Turn(speedId, 3);
        Main.Hud.ResetPanel();
        OperatorCheck("reset: knob on its start value",
            Main.Hud.PanelState.SensorValues().First(s => s.Name == "Snelheid").Number == 500);

    }

    private void OperatorCheck(string what, bool ok)
    {
        GD.Print($"SELFTEST operator {what}: {(ok ? "ok" : "FAILED")}");
        _opPass &= ok;
    }
}

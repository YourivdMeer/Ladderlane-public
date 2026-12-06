using System;
using System.Linq;
using FactorySim.Core.Scenes;
using FactorySim.Core.Settings;
using Godot;

namespace FactorySim.App;

/// <summary>
/// Self-test "freeplace" (plan 41): placing on a grid or free, with the editor's own operations and the toolbar buttons.
/// The mode starts on Grid (a self-test reads no settings). In Free a line goes exactly where it is put (4 m belt at
/// (−3.37; 0.42)), a belt from the library clicks onto it to the millimetre, a loose sensor is dragged to
/// (2.123; −1.234), the line is dragged, copied and pasted as a group, and a building block is placed, all off the grid
/// and with the same distances. Turning a sensor goes per degree. A save and open keeps every place. The settings put the
/// editor and the buttons in Free and back. Back in Grid nothing has moved, a new sensor goes to the grid, a field changes
/// only its own axis; with a grid of 0.5 m a new sensor goes to that grid and a drag keeps the grab offset. Then 5 boxes
/// ride over the two belts that were placed free: all arrive and none falls.
/// </summary>
public partial class SelfTest
{
    private const int FreePlaceBoxes = 5;
    private const double FreePlaceTimeout = 80.0;

    private int _fpPhase;
    private bool _fpPass = true;
    private int _fpEmitted;
    private int _fpRemoved;
    private string _fpEmitter = string.Empty;
    private bool _fpHooked;

    /// <summary>Physics side: everything on until five boxes are out, then only the belts; stop when they are all in.</summary>
    private void RunFreePlacePhysics()
    {
        if (_fpPhase != 1)
        {
            return;
        }

        double now = Main.Sim.SimTime;
        bool done = _fpRemoved >= FreePlaceBoxes || now > FreePlaceTimeout;
        Main.Tags.ApplyActuators(Main.Tags.ActuatorNames
            .Select(name => !done && (name != _fpEmitter || _fpEmitted < FreePlaceBoxes)).ToArray());
        if (done)
        {
            (int inScene, int fallen) = Main.CountBoxes();
            FreePlaceCheck($"ride: {_fpEmitted} emitted, {_fpRemoved} at the remover, {fallen} fallen, {inScene} left, {now:0.0} s",
                _fpEmitted == FreePlaceBoxes && _fpRemoved == FreePlaceBoxes && fallen == 0);
            _fpPhase = 2;
        }
    }

    /// <summary>Frame side: builds and checks everything with the editor, then reports after the ride.</summary>
    private void RunFreePlaceFrame()
    {
        switch (_fpPhase)
        {
            case 0:
                BuildFreePlace();
                _fpPhase = _fpPass ? 1 : 2;
                break;
            case 2:
                SaveScreenshot(suffix: "_freeplace");
                _reported = true;
                GD.Print(_fpPass ? "SELFTEST RESULT: PASS" : "SELFTEST RESULT: FAIL");
                GetTree().Quit(_fpPass ? 0 : 1);
                break;
        }
    }

    private bool FpAt(SceneItem? item, double x, double z) =>
        item is not null && Main.Scene.Find(item.Id) is { } now && Math.Abs(now.X - x) < 1e-6 && Math.Abs(now.Z - z) < 1e-6;

    private void PressFreePlaceKey(Key key) =>
        Editor._UnhandledInput(new InputEventKey { PhysicalKeycode = key, Keycode = key, Pressed = true, Echo = false });

    private void BuildFreePlace()
    {
        // 1. A new scene starts on the grid, with the button down.
        Editor.SetDesignMode(true);
        Editor.NewScene();
        FreePlaceCheck("starts on Grid, button Raster down",
            Editor.PlacementMode == PlacementMode.Grid && Editor.GridButton.ButtonPressed && !Editor.FreeButton.ButtonPressed
            && Editor.GridSize == 0.25 && !Editor.GridSizeList.Disabled);
        FreePlaceCheck($"the new scene is named in the language of the UI: \"{Main.Scene.Name}\"", Main.Scene.Name == T("scene.new.name"));

        // 2. The button Vrij and the key G.
        Editor.FreeButton.EmitSignal(BaseButton.SignalName.Pressed);
        string status = Main.Shell.StatusMessage.Text;
        FreePlaceCheck($"button Vrij: Free, button down, sizes grey, status \"{status}\"",
            Editor.PlacementMode == PlacementMode.Free && Editor.FreeButton.ButtonPressed && !Editor.GridButton.ButtonPressed
            && Editor.GridSizeList.Disabled && status == T("place.now.free"));
        PressFreePlaceKey(Key.G);
        bool toGrid = Editor.PlacementMode == PlacementMode.Grid && Editor.GridButton.ButtonPressed;
        PressFreePlaceKey(Key.G);
        FreePlaceCheck("the key G switches to Grid and back to Free",
            toGrid && Editor.PlacementMode == PlacementMode.Free && Editor.FreeButton.ButtonPressed);

        // 3. A line exactly where it is put.
        SceneItem? belt1 = Editor.Place("belt_conveyor_4m", -3.37f, 0.42f);
        SceneItem? emitter = Editor.Place("emitter_gantry", -4.87f, 0.42f);
        bool low = SetParam("highRatio", 0.0);
        FreePlaceCheck($"belt at ({belt1?.X}; {belt1?.Z}), emitter at ({emitter?.X}; {emitter?.Z})",
            FpAt(belt1, -3.37, 0.42) && FpAt(emitter, -4.87, 0.42) && low);

        // 4. A belt from the library clicks onto the end of the first one, to the millimetre.
        CatalogAsset library = Main.Catalog.Get("belt_conveyor_2m");
        PortSnap? held = ScenePorts.SnapNew(Main.Scene, Main.Catalog, library, 0.0, -0.25, 0.5);
        SceneItem? belt2 = Editor.Place(library.Id, -0.25f, 0.5f, 0.0f, held);
        SceneItem? remover = Editor.Place("remover_hood_1m0", 0.88f, 0.42f);
        FreePlaceCheck($"second belt clicks onto the first at ({belt2?.X}; {belt2?.Z})",
            held is not null && FpAt(belt2, -0.37, 0.42) && belt1 is not null && belt2 is not null && Meets(belt1.Id, belt2.Id) && remover is not null);

        // 5. A loose sensor, dragged without clicking, and one undo step.
        SceneItem? sensor = Editor.Place("diffuse_sensor", 2.0f, -2.0f);
        bool placed = FpAt(sensor, 2.0, -2.0);
        Editor.DragSelectedTo(2.123f, -1.234f, clickOn: false);
        bool dragged = FpAt(sensor, 2.123, -1.234);
        Editor.Undo();
        bool undone = FpAt(sensor, 2.0, -2.0);
        Editor.Redo();
        FreePlaceCheck("loose sensor dragged to (2.123; -1.234), one undo step",
            placed && dragged && undone && FpAt(sensor, 2.123, -1.234));

        // 6. The whole line dragged as a group; every item moves by exactly the same amount.
        if (emitter is null || belt1 is null || belt2 is null || remover is null || sensor is null)
        {
            _fpPass = false;
            return;
        }

        string[] line = { emitter.Id, belt2.Id, remover.Id, belt1.Id };
        (double X, double Z)[] before = line.Select(id => (Main.Scene.Find(id)!.X, Main.Scene.Find(id)!.Z)).ToArray();
        Editor.SelectMany(line);
        Editor.DragSelectedTo(-3.247f, 0.369f, clickOn: false);
        bool group = Editor.SelectedId == belt1.Id;
        for (int i = 0; i < line.Length; i++)
        {
            group &= FpAt(Main.Scene.Find(line[i]), before[i].X + 0.123, before[i].Z - 0.051);
        }

        FreePlaceCheck($"line dragged as a group by (0.123; -0.051), ends still touching: {Meets(belt1.Id, belt2.Id)}",
            group && Meets(belt1.Id, belt2.Id));

        // 7. Copy and paste the line, and place a building block, both off the grid; then undo both.
        int count = Main.Scene.Items.Count;
        Editor.SelectMany(line);
        Editor.CopySelected();
        SceneItem? firstCopy = Editor.PasteAt(1.111f, 3.333f);
        SceneItem[] pasted = Editor.SelectedIds.Select(id => Main.Scene.Find(id)!).ToArray();      // the copies are selected
        bool pastedOk = firstCopy is not null && pasted.Length == line.Length;
        if (pastedOk)
        {
            (double cx, double cz) = Main.Scene.Centre(pasted.Select(item => item.Id), PlacementMode.Free);
            pastedOk = Math.Abs(cx - 1.111) < 0.0015 && Math.Abs(cz - 3.333) < 0.0015;
            var sources = line.Select(id => Main.Scene.Find(id)!).ToArray();
            for (int i = 1; i < sources.Length; i++)
            {
                pastedOk &= Math.Abs((pasted[i].X - pasted[0].X) - (sources[i].X - sources[0].X)) < 1e-6
                    && Math.Abs((pasted[i].Z - pasted[0].Z) - (sources[i].Z - sources[0].Z)) < 1e-6;
            }
        }

        SceneEditor.BlockEntry? example = Editor.Blocks().FirstOrDefault(entry => !entry.Own && entry.Block.Name == "Invoer");
        var block = example is null ? null : Editor.PlaceBlock(example.Block, 2.37f, -3.37f);
        bool blockOk = block is { Count: > 0 };
        if (block is not null)
        {
            (double bx, double bz) = Main.Scene.Centre(block.Select(item => item.Id), PlacementMode.Free);
            blockOk = Math.Abs(bx - 2.37) < 0.0015 && Math.Abs(bz + 3.37) < 0.0015;
        }

        Editor.Undo();
        Editor.Undo();
        FreePlaceCheck($"paste at (1.111; 3.333) and the block 'Invoer' at (2.37; -3.37) off the grid, undone in two steps ({Main.Scene.Items.Count} of {count} items)",
            pastedOk && blockOk && Main.Scene.Items.Count == count);

        // 8. Turning goes per degree in Free; R is a quarter turn.
        Editor.Select(sensor.Id);
        Editor.SetSelectedYaw(37.0f);
        bool yaw37 = Math.Abs(Main.Scene.Find(sensor.Id)!.Yaw - 37.0) < 1e-6;
        Editor.RotateSelected();
        FreePlaceCheck($"yaw 37 gives {Main.Scene.Find(sensor.Id)!.Yaw}",
            yaw37 && Math.Abs(Main.Scene.Find(sensor.Id)!.Yaw - 127.0) < 1e-6);

        // 9. Save and open again: every place is still there to the millimetre.
        string file = "user://selftest/freeplace_test" + SceneEditor.FileExtension;
        string json = Main.Scene.ToJson();
        bool saved = Editor.SaveTo(file) is null;
        Editor.NewScene();
        bool wiped = Main.Scene.Items.Count == 0;
        bool opened = Editor.LoadFrom(file) is null && Main.Scene.ToJson() == json;
        FreePlaceCheck("saved and opened again, the same scene", saved && wiped && opened && FpAt(sensor, 2.123, -1.234));

        // 10. The settings put the editor and the buttons in a mode, and read it back; no settings file is touched.
        bool noFile = Main.SettingsPath is null;
        Main.ApplySettings(Main.CaptureSettings() with { Placement = PlacementMode.Grid }, includeWindow: false);
        bool inGrid = Editor.PlacementMode == PlacementMode.Grid && Editor.GridButton.ButtonPressed && Main.CaptureSettings().Placement == PlacementMode.Grid;
        Main.ApplySettings(Main.CaptureSettings() with { Placement = PlacementMode.Free }, includeWindow: false);
        bool inFree = Editor.PlacementMode == PlacementMode.Free && Editor.FreeButton.ButtonPressed && Main.CaptureSettings().Placement == PlacementMode.Free;
        FreePlaceCheck("settings: Grid and Free, in the editor, the buttons and the captured settings", noFile && inGrid && inFree);

        // 11. Back to Grid: nothing moved; a new sensor goes to the grid; a field changes only its own axis.
        string beforeSwitch = Main.Scene.ToJson();
        Editor.GridButton.EmitSignal(BaseButton.SignalName.Pressed);
        bool nothingMoved = Main.Scene.ToJson() == beforeSwitch && Editor.PlacementMode == PlacementMode.Grid;
        SceneItem? onGrid = Editor.Place("diffuse_sensor", 0.37f, 3.12f);
        bool gridPlace = FpAt(onGrid, 0.25, 3.0);
        Editor.Select(sensor.Id);
        Editor.MoveSelectedX(1.1);
        bool oneAxis = FpAt(sensor, 1.0, -1.234);
        FreePlaceCheck($"back to Grid: nothing moved, new sensor at ({onGrid?.X}; {onGrid?.Z}), field X only: ({Main.Scene.Find(sensor.Id)?.X}; {Main.Scene.Find(sensor.Id)?.Z})",
            nothingMoved && gridPlace && oneAxis);

        // 11b. A grid of 0.5 m: a new sensor goes to it, and a drag keeps the place where the item was grabbed.
        string beforeSize = Main.Scene.ToJson();
        Editor.SetGridSize(0.5);
        SceneItem? coarse = Editor.Place("diffuse_sensor", 0.37f, 3.62f);
        bool coarsePlace = FpAt(coarse, 0.5, 3.5);
        Editor.DragSelectedTo(2.3f, 3.5f, clickOn: false, grabX: -0.3f, grabZ: 0.0f);       // grabbed 0.3 m beside the origin
        bool grabbed = FpAt(coarse, 2.0, 3.5);
        Editor.SetGridSize(0.25);
        Editor.Undo();
        Editor.Undo();
        FreePlaceCheck($"grid of 0.5 m: new sensor at ({coarse?.X}; {coarse?.Z}), drag with grab offset to 2.0; undone",
            coarsePlace && grabbed && Main.Scene.ToJson() == beforeSize && Editor.GridSize == 0.25);

        // 12. Simulate: the line was moved, copied and rebuilt free; boxes must still ride it.
        Editor.SetDesignMode(false);
        _fpEmitter = emitter.Name;
        FreePlaceCheck("simulation ready", Main.Tags.ActuatorNames.Contains(_fpEmitter));
        if (!_fpHooked)
        {
            _fpHooked = true;
            Main.View.ItemEmitted += (_, _) => _fpEmitted++;
            Main.View.ItemRemoved += (_, _) => _fpRemoved++;
        }

        Main.Camera.Frame(new Vector3(-1.5f, 0.8f, 0.4f), 9.0f);
        Main.Sim.Run();
    }

    private void FreePlaceCheck(string what, bool ok)
    {
        GD.Print($"SELFTEST freeplace {what}: {(ok ? "ok" : "FAILED")}");
        _fpPass &= ok;
    }
}

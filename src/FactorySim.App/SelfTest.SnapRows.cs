using System;
using System.Linq;
using FactorySim.App.Parts;
using FactorySim.Core.Scenes;
using Godot;

namespace FactorySim.App;

/// <summary>
/// Self-test "snap", second part (plan 46): two more rows, built with the editor's own drag and click and then run.
/// Row 1, at roller height: roller conveyor → chain transfer → roller conveyor straight on, and a roller conveyor clicked to
/// the right side; the transfer's right side output is on, so every box leaves sideways. Row 2, at belt height: belt →
/// wheel sorter at 45° → a belt held near the left exit, which turns to 45° and clicks; the left output is on.
/// </summary>
public partial class SelfTest
{
    private const int SnapRowBoxes = 3;

    private double _snRowStart;
    private string _snRowOff = " left";
    private string _snRowEmitter = string.Empty;
    private int _snRowStep;
    private double _snRowClearAt;

    /// <summary>Angle of the wheel sorter in the sorter row; 45 for <c>snap</c>, other angles in <c>sorterangle</c> (plan 72).</summary>
    private double _snAngle = 45.0;

    /// <summary>Length of the wheel sorter in the sorter row, in metres: 1 in <c>snap</c>; other lengths in <c>sorterangle</c> (plan 72).</summary>
    private double _snSorterLength = 1.0;

    /// <summary>Physics side of the rows (phases 4 and 6): everything on except the other side's output, until three boxes are out.</summary>
    private void RunSnapRowPhysics()
    {
        MeasureExit();
        double elapsed = Main.Sim.SimTime - _snRowStart;
        bool done = _snRemoved >= SnapRowBoxes || elapsed > SnapTimeout;
        var names = Main.Tags.ActuatorNames;
        System.Collections.Generic.HashSet<string> on;
        if (_snPhase == 4)
        {
            // As the "heavy" self-test does: feed until a box is on the transfer, then stop the feed and send it off to the right.
            bool atCentre = Sensor(Main.Tags.SnapshotSensors(), "Sensor");
            on = new System.Collections.Generic.HashSet<string>(names.Where(name => name is "Conveyor 2" or "Conveyor 3"));
            if (_snRowStep == 0)
            {
                on.UnionWith(new[] { "Conveyor", "Emitter", "Chain transfer" });
                if (atCentre)
                {
                    _snRowStep = 1;
                    _snRowClearAt = elapsed;
                }
            }
            else
            {
                on.Add("Chain transfer right");
                if (atCentre)
                {
                    _snRowClearAt = elapsed;
                }
                else if (elapsed - _snRowClearAt > 2.5)
                {
                    _snRowStep = 0;
                }
            }

            on.IntersectWith(names);
            if (done)
            {
                on.Clear();
            }
        }
        else
        {
            on = new System.Collections.Generic.HashSet<string>(names.Where(name => !done && !name.EndsWith(_snRowOff, StringComparison.Ordinal)
                && (name != _snRowEmitter || _snEmitted < SnapRowBoxes)));
        }

        Main.Tags.ApplyActuators(names.Select(name => on.Contains(name)).ToArray());
        if (!done)
        {
            return;
        }

        (int inScene, int fallen) = Main.CountBoxes();
        string row = _snPhase switch { 4 => "chain transfer row", 6 => SorterRowLabel(), 8 => "arm sorter left of the belt", _ => "arm sorter right of the belt" };
        Remover? target = Main.View.Find<Remover>(_snPhase == 6 ? "Remover" : "Remover 2");
        SnapCheck($"{row}: {_snEmitted} emitted, {_snRemoved} removed, {target?.Count} at the end of the side belt, {fallen} fallen, {inScene} left, {elapsed:0.0} s",
            _snRemoved >= SnapRowBoxes && target is { Count: >= SnapRowBoxes } && fallen == 0);
        if (_snPhase == 6)
        {
            SnapCheck($"{row}: the boxes run within 5 cm of the clicked belt's centre line (largest {_snMaxOffAxis * 100.0:0.0} cm over {_snOffAxisSamples} samples)",
                _snOffAxisSamples >= 2 * SnapRowBoxes && _snMaxOffAxis < 0.05);
        }

        _snPhase++;
    }

    // Plan 53: how far from the clicked belt's centre line the box centres run, measured further along the belt.
    // Plan 72: the levels lie 0.6 and 1.2 m along the belt (any angle), and the x where each box centre crosses the edge of the
    // sorter is recorded too: that is where the exit of the sorter belongs (see ScenePorts.WheelLead).
    private readonly System.Collections.Generic.Dictionary<ulong, int> _snMeasured = new();
    private readonly System.Collections.Generic.Dictionary<ulong, (double X, double Z)> _snPrevious = new();
    private readonly System.Collections.Generic.List<double> _snCrossX = new();
    private readonly System.Collections.Generic.List<double> _snSignedOffsets = new();
    private double _snMaxOffAxis;
    private int _snOffAxisSamples;

    /// <summary>The left exit of the wheel sorter in the scene (the one at z &lt; 0), as the editor clicks a belt onto it.</summary>
    private ScenePort LeftSorterExit()
    {
        SceneItem sorter = Main.Scene.Items.First(i => i.Asset == "popup_wheel_sorter");
        return ScenePorts.Ports(sorter, Main.Catalog.Get(sorter.Asset)).First(p => !p.IsIn && p.DirZ < -0.1);
    }

    /// <summary>"sorter row at 45°", with the length of the sorter when it is not the 1 m of the library.</summary>
    private string SorterRowLabel() => Math.Abs(_snSorterLength - 1.0) > 1e-9
        ? $"sorter row at {_snAngle:0}°, {_snSorterLength:0.0#} m long"
        : $"sorter row at {_snAngle:0}°";

    private void MeasureExit()
    {
        if (_snPhase != 6)
        {
            return;
        }

        double angle = _snAngle * Math.PI / 180.0;
        double cos = Math.Cos(angle), sin = Math.Sin(angle);
        ScenePort exit = LeftSorterExit();
        double[] levels = { 0.6, 1.2 };                 // metres along the belt that starts at the exit
        foreach (Box bx in GetTree().GetNodesInGroup(Box.Group).OfType<Box>())
        {
            ulong id = bx.GetInstanceId();
            double x = bx.GlobalPosition.X, z = bx.GlobalPosition.Z;
            if (_snPrevious.TryGetValue(id, out (double X, double Z) before) && before.Z > exit.Z && z <= exit.Z)
            {
                _snCrossX.Add(before.X + (before.Z - exit.Z) / (before.Z - z) * (x - before.X));
            }

            _snPrevious[id] = (x, z);
            _snMeasured.TryGetValue(id, out int stage);
            double along = (x - exit.X) * cos - (z - exit.Z) * sin;
            if (stage < levels.Length && along > levels[stage])
            {
                _snMeasured[id] = stage + 1;
                double off = (x - exit.X) * sin + (z - exit.Z) * cos;
                _snSignedOffsets.Add(off);
                _snMaxOffAxis = Math.Max(_snMaxOffAxis, Math.Abs(off));
                _snOffAxisSamples++;
            }
        }
    }

    /// <summary>Frame side (phases 3 and 5): builds a row.</summary>
    private void BuildSnapRow(bool chain)
    {
        Editor.SetDesignMode(true);
        Editor.NewScene();
        _snEmitted = 0;
        _snRemoved = 0;
        string label = chain ? "chain transfer row" : SorterRowLabel();

        // The pieces are put down far away and then dragged to a few centimetres from the right place.
        SceneItem? first = Editor.Place(chain ? "roller_conveyor_2m" : "belt_conveyor_2m", 0.0f, 0.0f);
        SceneItem? emitter = Editor.Place("emitter_gantry", -0.5f, 0.0f);
        bool low = SetParam("highRatio", 0.0);
        _snRowEmitter = emitter?.Name ?? string.Empty;
        SnapCheck($"{label}: first belt and emitter", first is not null && emitter is not null && low);

        string deviceAsset = chain ? "chain_transfer" : "popup_wheel_sorter";
        SceneItem? device = Editor.Place(deviceAsset, 6.0f, 6.0f);
        bool built = true;
        if (!chain && Math.Abs(_snAngle - 45.0) > 1e-9)
        {
            built &= SetParam("angle", _snAngle);       // the device is still the selected item; its ends follow the params
        }

        if (!chain && Math.Abs(_snSorterLength - 1.0) > 1e-9)
        {
            built &= SetParam("length", _snSorterLength);
        }

        double deviceX = chain ? 1.75 : 1.0 + _snSorterLength / 2.0;     // the first belt ends at x = 1
        PortSnap? deviceSnap = Editor.DragSelectedTo((float)(deviceX + 0.1), 0.05f);
        SceneItem? placed = device is null ? null : Main.Scene.Find(device.Id);
        SnapCheck($"{label}: {deviceAsset} clicks on at ({placed?.X}, {placed?.Z})",
            deviceSnap is not null && placed is not null && Math.Abs(placed.X - deviceX) < 1e-6 && Math.Abs(placed.Z) < 1e-6 && placed.Yaw == 0.0);

        if (chain)
        {
            // Straight on, then the right side (z = +0.65 at the transfer's middle): it travels +Z, so yaw 270.
            SceneItem? ahead = Editor.Place("roller_conveyor_2m", 8.0f, 8.0f);
            Editor.DragSelectedTo(3.6f, 0.05f);
            SceneItem? ahead2 = ahead is null ? null : Main.Scene.Find(ahead.Id);
            built &= ahead2 is not null && Math.Abs(ahead2.X - 3.5) < 1e-6 && Math.Abs(ahead2.Z) < 1e-6;
            built &= Editor.Place("remover_hood_1m0", 4.75f, 0.0f) is not null;

            SceneItem? side = Editor.Place("roller_conveyor_2m", 8.0f, 9.0f, 270.0f);
            Editor.DragSelectedTo(1.8f, 1.7f);
            SceneItem? side2 = side is null ? null : Main.Scene.Find(side.Id);
            built &= side2 is not null && Math.Abs(side2.X - 1.75) < 1e-6 && Math.Abs(side2.Z - 1.65) < 1e-6 && side2.Yaw == 270.0;
            built &= Editor.Place("remover_hood_1m0", 1.75f, 3.0f, 270.0f) is not null;
            built &= Editor.Place("diffuse_sensor", 1.75f, -1.0f) is not null;
            Editor.SetSelectedHeight(0.6f);      // the roller line is 0.5 m high; the default 0.9 m looks over the boxes
            built &= device is not null && ahead is not null && side is not null
                && Meets(first!.Id, device.Id) && Meets(device.Id, ahead.Id) && Meets(device.Id, side.Id);
            _snRowOff = " left";
        }
        else
        {
            // The belt is held 7 cm from the left exit, where a box crosses the edge (plan 53): it turns to 45° and its in lands
            // on the exit.
            double angle = _snAngle * Math.PI / 180.0;
            double cos = Math.Cos(angle), sin = Math.Sin(angle);
            double exitX = LeftSorterExit().X;
            SceneItem? slanted = Editor.Place("belt_conveyor_2m", 8.0f, 8.0f);
            PortSnap? slantedSnap = Editor.DragSelectedTo((float)(exitX + 1.07), -0.4f);
            SceneItem? placedBelt = slanted is null ? null : Main.Scene.Find(slanted.Id);
            built &= slantedSnap is not null && placedBelt is not null && Math.Abs(placedBelt.Yaw - _snAngle) < 1e-6
                && Math.Abs(placedBelt.X - (exitX + cos)) < 2e-3 && Math.Abs(placedBelt.Z - (-0.4 - sin)) < 2e-3;
            built &= Editor.Place("remover_hood_1m0", (float)(exitX + 2.26 * cos), (float)(-0.4 - 2.26 * sin), (float)_snAngle) is not null;
            built &= device is not null && slanted is not null && Meets(device.Id, slanted.Id);
            SnapCheck($"{label}: no overlap marker for the belt at the exit ({Editor.OverlapMarkerCount}: {Editor.OverlapWarning})",
                Editor.OverlapMarkerCount == 0);
            _snRowOff = " right";
            _snMeasured.Clear();
            _snPrevious.Clear();
            _snCrossX.Clear();
            _snSignedOffsets.Clear();
            _snMaxOffAxis = 0.0;
            _snOffAxisSamples = 0;
        }

        Editor.SetDesignMode(false);
        SnapCheck($"{label}: everything clicked on and the ends meet", built);
        Main.Camera.Frame(chain ? new Vector3(2.5f, 0.5f, 1.0f) : new Vector3(2.0f, 0.5f, -1.0f), 8.0f);
        Main.Sim.Run();
        _snRowStart = Main.Sim.SimTime;
        _snRowStep = 0;
    }

    /// <summary>
    /// Plan 49, frame side (phases 7 and 9): a belt of 4 m with an emitter and a remover, a pivot arm sorter put down far away
    /// and dragged 0.2 m from the right place beside the belt (left of it, or with <paramref name="right"/> right of it), and
    /// a lane with a remover on the side it pushes to. The arm is on all the time: all three boxes must leave sideways.
    /// </summary>
    private void BuildArmRow(bool right)
    {
        Editor.SetDesignMode(true);
        Editor.NewScene();
        _snEmitted = 0;
        _snRemoved = 0;
        string label = right ? "arm sorter right" : "arm sorter left";
        float side = right ? 1.0f : -1.0f;               // +Z is the right of a belt that runs along +X

        SceneItem? belt = Editor.Place("belt_conveyor_4m", 0.0f, 0.0f);
        SceneItem? emitter = Editor.Place("emitter_gantry", -1.5f, 0.0f);
        bool low = SetParam("highRatio", 0.0);
        _snRowEmitter = emitter?.Name ?? string.Empty;
        bool built = Editor.Place("remover_hood_1m0", 2.25f, 0.0f) is not null;
        SnapCheck($"{label}: belt and emitter", belt is not null && emitter is not null && low && built);

        SceneItem? arm = Editor.Place("pivot_arm_sorter", 6.0f, side * 6.0f);
        PortSnap? clicked = Editor.DragSelectedTo(0.1f, side * 0.7f);
        SceneItem? placed = arm is null ? null : Main.Scene.Find(arm.Id);
        CatalogAsset armAsset = Main.Catalog.Get("pivot_arm_sorter");
        double sideValue = placed?.Param(SceneTags.Side, armAsset, 0.0) ?? -1.0;
        SnapCheck($"{label}: clicks on at ({placed?.X}, {placed?.Z}) yaw {placed?.Yaw}, side {sideValue}",
            clicked is { OtherId: var other } && other == belt?.Id && placed is not null
                && Math.Abs(placed.X) < 1e-6 && Math.Abs(placed.Z - side * 0.5) < 1e-6 && placed.Yaw == 0.0
                && sideValue == (right ? 1.0 : 0.0));

        // One undo step for drag, click and side.
        Editor.Undo();
        bool undone = arm is not null && Main.Scene.Find(arm.Id) is { X: 6.0 } back && Math.Abs(back.Z - side * 6.0) < 1e-6
            && back.Param(SceneTags.Side, armAsset, 0.0) == 0.0;
        Editor.Redo();
        SnapCheck($"{label}: one undo step", undone && Main.Scene.Find(arm!.Id)!.Param(SceneTags.Side, armAsset, 0.0) == (right ? 1.0 : 0.0));

        // The lane on the side where it pushes to, as in the self-test "sorters": 0.75 m downstream.
        bool lane = Editor.Place("belt_conveyor_2m", 0.75f, -side * 1.5f, right ? 90.0f : 270.0f) is not null
            && Editor.Place("remover_hood_1m0", 0.75f, -side * 2.75f, right ? 90.0f : 270.0f) is not null;
        Editor.SetDesignMode(false);
        SnapCheck($"{label}: lane built and the tag is there", lane && Main.Tags.ActuatorNames.Contains("Arm sorter"));
        _snRowOff = "\0";
        Main.Camera.Frame(new Vector3(0.5f, 0.8f, 0.0f), 7.0f);
        Main.Sim.Run();
        _snRowStart = Main.Sim.SimTime;
        _snRowStep = 0;
    }
}

using System;
using System.Linq;
using FactorySim.App.Parts;
using FactorySim.Core.Scenes;
using Godot;

namespace FactorySim.App;

/// <summary>
/// Self-test "snap", third part (plan 51): 10 low boxes over a row of three belts under 30 degrees, with an emitter and a
/// remover under the same angle. The row is built with the editor's own drag and click, after the rows of plans 46 and 49.
/// </summary>
public partial class SelfTest
{
    private const int SnapAngledBoxes = 10;
    private const double SnapAngledDegrees = 30.0;

    private double _snAngledStart;

    /// <summary>Frame side (phase 11 to 12): builds the angled row and starts the run.</summary>
    private void BuildAngledRide()
    {
        Editor.SetDesignMode(true);
        Editor.NewScene();
        _snEmitted = 0;
        _snRemoved = 0;

        SceneItem? previous = Editor.Place("belt_conveyor_2m", 0.0f, 0.0f, (float)SnapAngledDegrees);
        bool built = previous is not null;
        if (previous is not null)
        {
            ScenePort start = ScenePorts.Ports(previous, Main.Catalog.Get(previous.Asset)).First(p => p.IsIn);
            SceneItem? emitter = Editor.Place("emitter_gantry", (float)(start.X + 0.5 * start.DirX), (float)(start.Z + 0.5 * start.DirZ),
                (float)SnapAngledDegrees);
            bool low = SetParam("highRatio", 0.0);
            _snRowEmitter = emitter?.Name ?? string.Empty;
            built &= emitter is not null && low;
        }

        for (int i = 0; i < 2 && previous is not null; i++)
        {
            SceneItem? next = Editor.Place("belt_conveyor_2m", 20.0f, -12.0f - 4.0f * i);
            if (next is null)
            {
                built = false;
                break;
            }

            ScenePort end = ScenePorts.Ports(previous, Main.Catalog.Get(previous.Asset)).First(p => !p.IsIn);
            PortSnap? snap = Editor.DragSelectedTo((float)(end.X + 1.05), (float)(end.Z + 0.05));
            SceneItem? placed = Main.Scene.Find(next.Id);
            built &= snap is not null && placed is not null && Math.Abs(placed.Yaw - SnapAngledDegrees) < 1e-6 && Meets(previous.Id, next.Id);
            previous = placed;
        }

        if (previous is not null)
        {
            ScenePort last = ScenePorts.Ports(previous, Main.Catalog.Get(previous.Asset)).First(p => !p.IsIn);
            built &= Editor.Place("remover_hood_1m0", (float)(last.X + 0.25 * last.DirX), (float)(last.Z + 0.25 * last.DirZ),
                (float)SnapAngledDegrees) is not null;
        }

        SnapCheck("angled ride: three belts at 30°, emitter and remover built, the ends meet", built);
        Editor.SetDesignMode(false);
        if (!_snHooked)
        {
            _snHooked = true;
            Main.View.ItemEmitted += (_, _) => _snEmitted++;
            Main.View.ItemRemoved += (_, _) => _snRemoved++;
        }

        Main.Camera.Frame(new Vector3(2.5f, 0.6f, 1.5f), 9.0f);
        Main.Sim.Run();
        _snAngledStart = Main.Sim.SimTime;
    }

    /// <summary>Physics side (phase 12): everything on until 10 boxes are out; then report.</summary>
    private void RunSnapAngledPhysics()
    {
        double elapsed = Main.Sim.SimTime - _snAngledStart;
        bool done = _snRemoved >= SnapAngledBoxes || elapsed > SnapTimeout;
        Main.Tags.ApplyActuators(Main.Tags.ActuatorNames
            .Select(name => !done && (name != _snRowEmitter || _snEmitted < SnapAngledBoxes)).ToArray());
        if (!done)
        {
            return;
        }

        (int inScene, int fallen) = Main.CountBoxes();
        SnapCheck($"angled ride: {_snEmitted} emitted, {_snRemoved} removed, {fallen} fallen, {inScene} left, {elapsed:0.0} s",
            _snEmitted == SnapAngledBoxes && _snRemoved == SnapAngledBoxes && fallen == 0);
        _snPhase = 3;                   // then the rows of plans 46 and 49
    }
}

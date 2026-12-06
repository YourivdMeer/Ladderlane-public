using System;
using System.Collections.Generic;
using System.Linq;
using FactorySim.App.Parts;
using FactorySim.Core;
using FactorySim.Core.Robot;
using FactorySim.Core.Scenes;
using Godot;

namespace FactorySim.App;

/// <summary>
/// The "robotsize" self-test (plan 47): the larger robot arms and the maximum load. Three cases, each on a fresh scene built with
/// the editor, with belts that stand still and one item put on a belt by the test. The PLC program only reads and writes tags.
/// 1. The large arm on a pedestal picks an item from the far edge of a belt and sets it on a belt behind it.
/// 2. The extra large arm on the floor does the same from the far belt of two belts side by side, with an item of 4 kg.
/// 3. The small arm tries the same item of 4 kg: it is not taken, `error` is on, and `error` goes off when grip goes off.
/// Then the scene is saved and opened again.
/// </summary>
public partial class SelfTest
{
    private sealed record RobotSizeCase(string Label, string Asset, float[] PickBeltZ, float ItemX, float ItemZ, float ItemMass, bool ExpectHold,
        float PlaceBeltZ, float PlaceZ);

    private static readonly RobotSizeCase[] RobotSizeCases =
    {
        new("large arm, far edge of a belt", "robot_6axis_large", new[] { -0.725f }, 0.3f, -1.1f, 2.0f, true, 0.725f, 1.0f),
        new("extra large arm, far belt of two", "robot_6axis_xl", new[] { -0.725f, -1.775f }, 0.3f, -1.6f, 4.0f, true, 0.725f, 1.0f),
        new("small arm, item too heavy", "robot_6axis", new[] { -0.75f }, 0.0f, -0.5f, 4.0f, false, 0.75f, 0.75f),
    };

    private int _robotSizeCase;
    private int _robotSizePhase;
    private Box? _robotSizeBox;
    private Vector3d _robotSizePick;

    private bool BuildRobotSizeScene(RobotSizeCase c)
    {
        Editor.SetDesignMode(true);
        Editor.NewScene();
        SceneItem? robot = Editor.Place(c.Asset, 0.0f, 0.0f);
        _robotId = robot?.Id;
        bool built = robot is not null;
        Editor.Select(_robotId);
        Editor.SetSelectedParam(SceneTags.RobotPointTarget, 1.0);
        foreach (float z in c.PickBeltZ.Append(c.PlaceBeltZ))
        {
            built &= Editor.Place("belt_conveyor_2m", 0.0f, z) is not null;
        }

        return built;
    }

    private void RunRobotSize(double delta)
    {
        _wallClock += delta;
        RobotArm? robot = Robot();
        RobotSizeCase c = RobotSizeCases[Math.Min(_robotSizeCase, RobotSizeCases.Length - 1)];

        switch (_robotSizePhase)
        {
            case 0:
            {
                if (_robotSizeCase >= RobotSizeCases.Length)
                {
                    _robotSizePhase = 90;
                    break;
                }

                bool built = BuildRobotSizeScene(c);
                Editor.SetDesignMode(false);
                robot = Robot();
                GD.Print($"SELFTEST robotsize {c.Label}: reach {robot?.Controller.Geometry.Reach:0.00} m, max load {robot?.MaxLoad:0.0} kg, pedestal {robot?.Pedestal:0.00} m");
                SortersCheck($"{c.Label}: built", built && robot is not null && Main.Tags.ActuatorNames.Contains(RobotTag("go point")));
                _robotSizeBox = new Box { Kind = BoxKind.Low, ItemMass = c.ItemMass };
                Main.AddChild(_robotSizeBox);
                _robotSizeBox.GlobalPosition = new Vector3(c.ItemX, 1.0f, c.ItemZ);
                _wallClock = 0.0;
                Main.Sim.Run();
                _robotSizePhase = 1;
                break;
            }

            case 1 when _wallClock >= 2.5:
            {
                bool rests = _robotSizeBox is not null && IsInstanceValid(_robotSizeBox) && _robotSizeBox.LinearVelocity.Length() < 0.05f;
                if (rests && robot is not null)
                {
                    Vector3 top = _robotSizeBox!.GlobalPosition + new Vector3(0.0f, _robotSizeBox.Height / 2.0f, 0.0f);
                    _robotSizePick = robot.WorldToFoot(top);
                }

                GD.Print($"SELFTEST robotsize {c.Label}: item at {_robotSizeBox?.GlobalPosition}, pick {_robotSizePick} from the foot, {_robotSizePick.Length:0.00} m");
                SortersCheck($"{c.Label}: item rests", rests);
                _robotPlan = BuildRobotSizePlan(c);
                _robotIndex = 0;
                _robotStepSince = _elapsed;
                _wallClock = 0.0;
                _robotPoint = (0, 0, 0);
                _robotRz = 0;
                _robotSizePhase = 2;
                break;
            }

            case 2 when _robotPlan is not null && _robotIndex >= _robotPlan.Count:
                GD.Print($"SELFTEST robotsize {c.Label}: plan finished at {_elapsed:0.0} s");
                _robotSizeCase++;
                _robotSizePhase = 3;
                _wallClock = 0.0;
                break;

            case 2 when _wallClock >= 90.0:
                GD.Print($"SELFTEST robotsize {c.Label}: stuck in step {_robotIndex} ({_robotPlan?[Math.Min(_robotIndex, _robotPlan.Count - 1)].Label}), "
                    + $"angles={robot?.Controller.Angles} holding={robot?.Holding}");
                SortersCheck($"{c.Label}: plan finished in time", false);
                _robotSizePhase = 99;
                break;

            case 3 when _wallClock >= 0.3:
                _robotPlan = null;
                _robotSizeBox?.QueueFree();           // the next scene must not start with this item in it
                _robotSizeBox = null;
                _robotSizePhase = 0;
                break;

            case 90:
            {
                // The panel with the larger sizes: a point beyond the reach of the small arm is solved and taught, the maximum load is
                // changed, and after saving and opening again the load and the position are still there.
                Editor.SetDesignMode(true);
                Editor.NewScene();
                SceneItem? placed = Editor.Place("robot_6axis_xl", 0.0f, 0.0f);
                _robotId = placed?.Id;
                Editor.Select(_robotId);
                Editor.SetSelectedParam("maxLoad", 7.0);
                bool solved = Editor.SetRobotDraftToPoint(new Vector3d(1.8, 1.0, 0.0), toolDown: true);
                bool added = solved && Editor.AddRobotPose("Ver") is null;
                bool tooFar = !Editor.SetRobotDraftToPoint(new Vector3d(2.3, 0.5, 0.0), toolDown: true);
                string saved = "user://selftest/robotsize_test" + SceneEditor.FileExtension;
                string before = Main.Scene.ToJson();
                bool save = Editor.SaveTo(saved) is null;
                Editor.NewScene();
                bool load = Editor.LoadFrom(saved) is null && Main.Scene.ToJson() == before;
                SceneItem? again = Main.Scene.Items.FirstOrDefault(item => item.Asset == "robot_6axis_xl");
                bool kept = again is not null && again.Params is { } saved7 && saved7.TryGetValue("maxLoad", out double load7) && Math.Abs(load7 - 7.0) < 1e-9 && again.Poses?.Count == 1;
                GD.Print($"SELFTEST robotsize panel: solved={solved} added={added} tooFarRefused={tooFar} save={save} load={load} kept={kept}");
                SortersCheck("panel, teaching and save/open with the larger arm", solved && added && tooFar && save && load && kept);
                _robotSizePhase = 99;
                break;
            }

            case 99:
                _reported = true;
                GD.Print(_sortersOk ? "SELFTEST RESULT: PASS" : "SELFTEST RESULT: FAIL");
                GetTree().Quit(_sortersOk ? 0 : 1);
                break;
        }
    }

    private List<CraneStep> BuildRobotSizePlan(RobotSizeCase c)
    {
        string grip = RobotTag("grip");
        Vector3d pick = _robotSizePick;
        var place = new Vector3d(c.ItemX, pick.Y, c.PlaceZ);
        (int, int, int) aboveItem = Millimetres(pick + new Vector3d(0.0, 0.2, 0.0));
        (int, int, int) onItem = Millimetres(pick + new Vector3d(0.0, 0.003, 0.0));
        (int, int, int) aboveBelt = Millimetres(place + new Vector3d(0.0, 0.2, 0.0));
        (int, int, int) onBelt = Millimetres(place + new Vector3d(0.0, 0.03, 0.0));
        var plan = new List<CraneStep>
        {
            RobotGoPoint("above the item", aboveItem),
            RobotArrivePoint("at above the item", aboveItem),
            RobotGoPoint("on the item", onItem),
            RobotArrivePoint("at on the item", onItem),
            new("grip", RobotLine.Append(grip).ToArray(), Array.Empty<string>(), Array.Empty<string>(), 0.4,
                sensors => c.ExpectHold
                    ? Robot() is { Holding: true } && !Sensor(sensors, RobotTag("error"))
                    : Robot() is { Holding: false } && Sensor(sensors, RobotTag("error")) && Sensor(sensors, RobotTag("item")),
                Point: onItem),
            RobotGoPoint("lift", aboveItem, grip),
            RobotArrivePoint("at lift", aboveItem, grip),
        };

        if (!c.ExpectHold)
        {
            // Nothing came along and error stays on; with grip off, error goes off.
            plan.Add(new CraneStep("nothing came along", RobotLine.Append(grip).ToArray(), Array.Empty<string>(), Array.Empty<string>(), 0.3,
                sensors => Robot() is { Holding: false } && Sensor(sensors, RobotTag("error"))
                    && _robotSizeBox is { } box && IsInstanceValid(box) && box.GlobalPosition.Y < 1.0f, Point: aboveItem));
            plan.Add(new CraneStep("grip off: error off", RobotLine, Array.Empty<string>(), Array.Empty<string>(), 0.3,
                sensors => !Sensor(sensors, RobotTag("error")), Point: aboveItem));
            return WithoutBelts(plan);
        }

        plan.Add(RobotGoPoint("over the belt behind", aboveBelt, grip));
        plan.Add(RobotArrivePoint("at over the belt behind", aboveBelt, grip));
        plan.Add(RobotGoPoint("down", onBelt, grip));
        plan.Add(RobotArrivePoint("at down", onBelt, grip));
        plan.Add(new CraneStep("release", RobotLine, Array.Empty<string>(), Array.Empty<string>(), 1.5,
            _ =>
            {
                return Robot() is { Holding: false } && _robotSizeBox is { } box && IsInstanceValid(box)
                && Math.Abs(box.GlobalPosition.Z - c.PlaceZ) < 0.1f && Main.CountBoxes().Fallen == 0
                && box.LinearVelocity.Length() < 0.1f;
            }, Point: onBelt));
        plan.Add(RobotGoPoint("up", aboveBelt));
        plan.Add(RobotArrivePoint("at up", aboveBelt));
        return WithoutBelts(plan);
    }

    /// <summary>The belts of this test stand still: the steps of the robot test would switch them on.</summary>
    private static List<CraneStep> WithoutBelts(List<CraneStep> plan) =>
        plan.Select(step => step with
        {
            On = step.On.Where(name => name is not ("Conveyor" or "Stop")).ToArray(),
            // A short ride is over before the go step ends; the go must drop for a tick or the next go has no rising flank.
            MinTime = step.Label.StartsWith("at ", StringComparison.Ordinal) ? Math.Max(step.MinTime, 0.1) : step.MinTime,
        }).ToList();
}

using System;
using System.Collections.Generic;
using System.Linq;
using FactorySim.App.Parts;
using FactorySim.Core.Scenes;
using FactorySim.Core.Robot;
using Godot;

namespace FactorySim.App;

/// <summary>
/// The "robot" self-test: a robot arm on a pedestal between two belts takes raw material from a
/// stop on the first belt and sets it down on the second, which carries it to a remover.
/// </summary>
public partial class SelfTest
{
    private const string RobotName = "Robot";
    private const int RobotItems = 4;

    private List<CraneStep>? _robotPlan;
    private int _robotIndex;
    private double _robotStepSince;
    private string? _robotId;
    private Vector3d _robotPick;
    private string _robotSavedPoses = string.Empty;

    private static string RobotTag(string suffix) => RobotName + " " + suffix;

    /// <summary>The second run of the "robot" test: the position goes as one number on "Robot pos" (plan 44).</summary>
    private bool _robotByNumber;

    /// <summary>The number the PLC program writes now; a step with a Number sets it.</summary>
    private int _robotNumber;

    private IReadOnlyList<RobotPose> _robotTaught = Array.Empty<RobotPose>();

    /// <summary>The point (millimetres from the foot) the PLC program writes now; a step with a Point sets it.</summary>
    private (int X, int Y, int Z) _robotPoint;

    /// <summary>The turn of the gripper (degrees) the PLC program writes now; a step with an Rz sets it.</summary>
    private int _robotRz;

    /// <summary>The height of the line ride in metres and the worst distance from it, measured every tick during the ride.</summary>
    private double _robotLineY;
    private double _robotLineWorst;

    private double _robotYawAtPick;

    private Box? RobotBoxNearTip() => Robot() is { } arm
        ? GetTree().GetNodesInGroup(Box.Group).OfType<Box>().Where(box => !box.IsQueuedForDeletion())
            .OrderBy(box => box.GlobalPosition.DistanceTo(arm.TipPosition)).FirstOrDefault()
        : null;

    private static double BoxYaw(Box box) => Mathf.RadToDeg(box.GlobalBasis.GetEuler().Y);

    private static double Wrap180(double degrees)
    {
        double value = degrees % 360.0;
        return value > 180.0 ? value - 360.0 : value <= -180.0 ? value + 360.0 : value;
    }

    private CraneStep RobotGoLine(string label, (int X, int Y, int Z) point, int rz, params string[] more) =>
        new(label, RobotLine.Concat(more).Append(RobotTag("go line")).ToArray(), Array.Empty<string>(), Array.Empty<string>(), 0.2,
            Point: point, Rz: rz);

    private static (int X, int Y, int Z) Millimetres(Vector3d metres) =>
        ((int)Math.Round(metres.X * 1000.0), (int)Math.Round(metres.Y * 1000.0), (int)Math.Round(metres.Z * 1000.0));

    private CraneStep RobotGoPoint(string label, (int X, int Y, int Z) point, params string[] more) =>
        new(label, RobotLine.Concat(more).Append(RobotTag("go point")).ToArray(), Array.Empty<string>(), Array.Empty<string>(), 0.2, Point: point);

    private CraneStep RobotArrivePoint(string label, (int X, int Y, int Z) point, params string[] more) =>
        new(label, RobotLine.Concat(more).ToArray(), new[] { RobotTag("at pos") }, new[] { RobotTag("busy") }, 0.0, Point: point);

    /// <summary>The PLC program for a target as a point: two items from the stop on belt 1 to belt 2 on x, y, z, then a point out of reach.</summary>
    private List<CraneStep> BuildRobotPointPlan()
    {
        string grip = RobotTag("grip");
        Vector3d pick = _robotPick;
        var place = new Vector3d(pick.X, pick.Y, -pick.Z);
        (int, int, int) aboveItem = Millimetres(pick + new Vector3d(0.0, 0.2, 0.0));
        (int, int, int) onItem = Millimetres(pick + new Vector3d(0.0, 0.003, 0.0));
        (int, int, int) aboveBelt = Millimetres(place + new Vector3d(0.0, 0.2, 0.0));
        (int, int, int) onBelt = Millimetres(place + new Vector3d(0.0, 0.01, 0.0));
        var plan = new List<CraneStep>();
        for (int item = 1; item <= 2; item++)
        {
            plan.Add(new CraneStep($"point item {item}: feed", new[] { "Conveyor", "Stop", "Emitter" }, new[] { "Sensor" }, Array.Empty<string>(), 0.0));
            plan.Add(new CraneStep($"point item {item}: settle", RobotLine, new[] { "Sensor" }, Array.Empty<string>(), 1.0));
            plan.Add(RobotGoPoint("above the item", aboveItem));
            plan.Add(RobotArrivePoint("at above the item", aboveItem));
            plan.Add(RobotGoPoint("on the item", onItem));
            plan.Add(RobotArrivePoint("at on the item", onItem));
            plan.Add(new CraneStep($"point item {item}: grip", RobotLine.Append(grip).ToArray(), new[] { RobotTag("item") }, Array.Empty<string>(), 0.2,
                Point: onItem));
            plan.Add(RobotGoPoint("lift", aboveItem, grip));
            plan.Add(RobotArrivePoint("at lift", aboveItem, grip));
            plan.Add(RobotGoPoint("over belt 2", aboveBelt, grip));
            plan.Add(RobotArrivePoint("at over belt 2", aboveBelt, grip));
            plan.Add(RobotGoPoint("down", onBelt, grip));
            plan.Add(RobotArrivePoint("at down", onBelt, grip));
            plan.Add(new CraneStep($"point item {item}: release", RobotLine, Array.Empty<string>(), Array.Empty<string>(), 0.3,
                _ => Robot() is { Holding: false }, Point: onBelt));
            plan.Add(RobotGoPoint("up", aboveBelt));
            plan.Add(RobotArrivePoint("at up", aboveBelt));
        }

        plan.Add(new CraneStep("point items delivered", RobotLine, Array.Empty<string>(), Array.Empty<string>(), 4.0,
            _ => Main.View.Find<Remover>("Remover") is { Count: 2 } && Main.CountBoxes().Fallen == 0, Point: aboveBelt));

        // A third item along a straight line, turned a quarter at the put-down: the tip keeps its height all the way.
        _robotLineY = aboveItem.Item2 / 1000.0;
        plan.Add(new CraneStep("line item: feed", new[] { "Conveyor", "Stop", "Emitter" }, new[] { "Sensor" }, Array.Empty<string>(), 0.0));
        plan.Add(new CraneStep("line item: settle", RobotLine, new[] { "Sensor" }, Array.Empty<string>(), 1.0));
        plan.Add(RobotGoPoint("line item: above the item", aboveItem));
        plan.Add(RobotArrivePoint("line item: at above the item", aboveItem));
        plan.Add(RobotGoPoint("line item: on the item", onItem));
        plan.Add(RobotArrivePoint("line item: at on the item", onItem));
        plan.Add(new CraneStep("line item: grip", RobotLine.Append(grip).ToArray(), new[] { RobotTag("item") }, Array.Empty<string>(), 0.2,
            Point: onItem));
        plan.Add(RobotGoPoint("line item: lift", aboveItem, grip));
        plan.Add(RobotArrivePoint("line item: at lift", aboveItem, grip));
        plan.Add(new CraneStep("line item: yaw at pick", RobotLine.Append(grip).ToArray(), Array.Empty<string>(), Array.Empty<string>(), 0.2,
            _ =>
            {
                Box? held = RobotBoxNearTip();
                _robotYawAtPick = held is null ? 0.0 : BoxYaw(held);
                return Robot() is { Holding: true } && held is not null;
            }));
        _robotLineWorst = 0.0;
        plan.Add(RobotGoLine("line go", aboveBelt, 90, grip));
        plan.Add(new CraneStep("line arrive", RobotLine.Append(grip).ToArray(), new[] { RobotTag("at pos") }, new[] { RobotTag("busy") }, 0.0,
            sensors => !Sensor(sensors, RobotTag("error")) && _robotLineWorst <= 0.001
                && Robot() is { Holding: true } arm && Math.Abs(Wrap180(RobotKinematics.GripperAngle(arm.Controller.Geometry, arm.Controller.Angles) - 90.0)) <= 1.0,
            Point: aboveBelt, Rz: 90));
        plan.Add(RobotGoPoint("line item: down", onBelt, grip));
        // Still held, over the belt: the item has turned a quarter since the pick (it is removed soon after the release).
        plan.Add(new CraneStep("line item: at down", RobotLine.Append(grip).ToArray(), new[] { RobotTag("at pos") }, new[] { RobotTag("busy") }, 0.0,
            _ =>
            {
                Box? box = RobotBoxNearTip();
                double turned = box is null ? 0.0 : Math.Abs(Wrap180(BoxYaw(box) - _robotYawAtPick));
                GD.Print($"SELFTEST robot line: the item turned {turned:0.0} degrees, the tip stayed within {_robotLineWorst * 1000.0:0.00} mm of its height");
                return Robot() is { Holding: true } && Math.Abs(turned - 90.0) <= 2.0;
            }, Point: onBelt));
        plan.Add(new CraneStep("line item: release", RobotLine, Array.Empty<string>(), Array.Empty<string>(), 0.3,
            _ => Robot() is { Holding: false }, Point: onBelt));
        plan.Add(RobotGoPoint("line item: up", aboveBelt));
        plan.Add(RobotArrivePoint("line item: at up", aboveBelt));

        // A line through the foot: error on, no ride, the arm stays where it is.
        plan.Add(RobotGoLine("line through the foot", (-aboveBelt.Item1, aboveBelt.Item2, -aboveBelt.Item3), 90));
        plan.Add(new CraneStep("line through the foot: error", RobotLine.Append(RobotTag("go line")).ToArray(), Array.Empty<string>(), Array.Empty<string>(), 0.6,
            sensors => Sensor(sensors, RobotTag("error")) && !Sensor(sensors, RobotTag("busy"))
                && Robot() is { } arm && (RobotKinematics.Forward(arm.Controller.Geometry, arm.Controller.Angles).Tip
                    - new Vector3d(aboveBelt.Item1 / 1000.0, aboveBelt.Item2 / 1000.0, aboveBelt.Item3 / 1000.0)).Length < 0.002,
            Point: (-aboveBelt.Item1, aboveBelt.Item2, -aboveBelt.Item3), Rz: 90));

        // Out of reach: error on, no ride, the arm stays where it is.
        plan.Add(new CraneStep("point out of reach", RobotLine.Append(RobotTag("go point")).ToArray(), Array.Empty<string>(), Array.Empty<string>(), 0.6,
            sensors => Sensor(sensors, RobotTag("error")) && !Sensor(sensors, RobotTag("busy"))
                && Robot() is { } arm && (RobotKinematics.Forward(arm.Controller.Geometry, arm.Controller.Angles).Tip - new Vector3d(aboveBelt.Item1 / 1000.0, aboveBelt.Item2 / 1000.0, aboveBelt.Item3 / 1000.0)).Length < 0.002,
            Point: (2000, 0, 0)));
        return plan;
    }

    private string[] RobotBits(int number) => _robotByNumber
        ? Array.Empty<string>()
        : new[] { 1, 2, 4, 8 }.Where(weight => (number & weight) != 0).Select(weight => RobotTag("pos " + weight)).ToArray();

    private static readonly string[] RobotLine = { "Conveyor", "Stop" };

    private CraneStep RobotGo(int number, params string[] more) =>
        new($"go {number}", RobotLine.Concat(RobotBits(number)).Concat(more).Append(RobotTag("go")).ToArray(),
            Array.Empty<string>(), Array.Empty<string>(), 0.2, Number: _robotByNumber ? number : null);

    private CraneStep RobotArrive(int number, params string[] more) =>
        new($"at {number}", RobotLine.Concat(RobotBits(number)).Concat(more).ToArray(), new[] { RobotTag("at pos") },
            new[] { RobotTag("busy") }, 0.0);

    private RobotArm? Robot() => Main.View.Find<RobotArm>(RobotName);

    /// <summary>Run the line until one item rests against the stop, to see where the robot has to pick.</summary>
    private static List<CraneStep> BuildRobotProbe() => new()
    {
        new("feed one item", new[] { "Conveyor", "Stop", "Emitter" }, new[] { "Sensor" }, Array.Empty<string>(), 0.0),
        new("let it settle against the stop", RobotLine, Array.Empty<string>(), Array.Empty<string>(), 1.5),
    };

    /// <summary>The PLC program: four items from the stop on belt 1 to belt 2, then a go to a position that was not taught.</summary>
    /// <summary>The short PLC program for the position as a number: a taught position, home, one not taught and one that does not exist.</summary>
    private List<CraneStep> BuildRobotNumberPlan()
    {
        Func<int, Func<bool[], bool>> stands = number => _ => Robot() is { } arm && arm.Controller.Angles == _robotTaught.First(pose => pose.Number == number).Angles;
        return new List<CraneStep>
        {
            RobotGo(1),
            new("number 1: at pos", RobotLine, new[] { RobotTag("at pos") }, new[] { RobotTag("busy") }, 0.0, stands(1), 1),
            RobotGo(3),
            new("number 3: at pos", RobotLine, new[] { RobotTag("at pos") }, new[] { RobotTag("busy") }, 0.0, stands(3), 3),
            // A number that was not taught, and one that does not exist: error on, the arm stays where it is.
            new("number 9", RobotLine.Append(RobotTag("go")).ToArray(), Array.Empty<string>(), Array.Empty<string>(), 0.6,
                sensors => Sensor(sensors, RobotTag("error")) && !Sensor(sensors, RobotTag("busy")) && !Sensor(sensors, RobotTag("at pos"))
                    && stands(3)(sensors), 9),
            new("number 9: go off", RobotLine, Array.Empty<string>(), Array.Empty<string>(), 0.3),
            new("number 16", RobotLine.Append(RobotTag("go")).ToArray(), Array.Empty<string>(), Array.Empty<string>(), 0.6,
                sensors => Sensor(sensors, RobotTag("error")) && !Sensor(sensors, RobotTag("busy")) && stands(3)(sensors), 16),
            new("number 16: go off", RobotLine, Array.Empty<string>(), Array.Empty<string>(), 0.3),
            RobotGo(0),
            new("number 0: home", RobotLine, new[] { RobotTag("at pos") }, new[] { RobotTag("busy") }, 0.0,
                _ => Robot() is { } arm && arm.Controller.Angles == RobotAngles.Home && !arm.Controller.Error, 0),
        };
    }

    private List<CraneStep> BuildRobotPlan()
    {
        string grip = RobotTag("grip");
        var plan = new List<CraneStep>();
        for (int item = 1; item <= RobotItems; item++)
        {
            plan.Add(new CraneStep($"item {item}: feed", new[] { "Conveyor", "Stop", "Emitter" }, new[] { "Sensor" }, Array.Empty<string>(), 0.0));
            plan.Add(new CraneStep($"item {item}: settle", RobotLine, new[] { "Sensor" }, Array.Empty<string>(), 1.0));
            plan.Add(RobotGo(1));
            plan.Add(RobotArrive(1));
            plan.Add(RobotGo(2));
            plan.Add(RobotArrive(2));
            plan.Add(new CraneStep($"item {item}: grip", RobotLine.Concat(RobotBits(2)).Append(grip).ToArray(), new[] { RobotTag("item") },
                Array.Empty<string>(), 0.2));
            plan.Add(RobotGo(1, grip));
            plan.Add(RobotArrive(1, grip));
            plan.Add(RobotGo(3, grip));
            if (item == 1)
            {
                plan.Add(new CraneStep("halfway with an item", RobotLine.Concat(RobotBits(3)).Append(grip).ToArray(), Array.Empty<string>(),
                    Array.Empty<string>(), 0.6,
                    _ =>
                    {
                        SaveScreenshot(suffix: "_robot");
                        return Robot() is { Holding: true };
                    }));
            }

            plan.Add(RobotArrive(3, grip));
            plan.Add(RobotGo(4, grip));
            plan.Add(RobotArrive(4, grip));
            plan.Add(new CraneStep($"item {item}: release", RobotLine.Concat(RobotBits(4)).ToArray(), Array.Empty<string>(), Array.Empty<string>(), 0.3,
                _ => Robot() is { Holding: false }));
            plan.Add(RobotGo(3));
            plan.Add(RobotArrive(3));
        }

        plan.Add(RobotGo(0));
        plan.Add(RobotArrive(0));
        plan.Add(new CraneStep("all items delivered", RobotLine, Array.Empty<string>(), Array.Empty<string>(), 4.0,
            _ => Main.View.Find<Remover>("Remover") is { Count: RobotItems } && Main.CountBoxes().Fallen == 0));

        // A position that was not taught: error on, the arm stays at home.
        plan.Add(new CraneStep("go 9", RobotLine.Concat(RobotBits(9)).Append(RobotTag("go")).ToArray(), Array.Empty<string>(),
            Array.Empty<string>(), 0.6,
            sensors => Sensor(sensors, RobotTag("error")) && !Sensor(sensors, RobotTag("busy")) && !Sensor(sensors, RobotTag("at pos"))
                && Robot() is { } robot && robot.Controller.Angles == RobotAngles.Home));
        return plan;
    }

    private void RunRobotPlc()
    {
        if (_robotPlan is null || !Main.Tags.SensorNames.Contains(RobotTag("busy")))
        {
            return;
        }

        bool[] sensors = Main.Tags.SnapshotSensors();
        CraneStep? step = _robotIndex < _robotPlan.Count ? _robotPlan[_robotIndex] : null;
        while (step is not null && _elapsed - _robotStepSince >= step.MinTime
            && step.WaitFor.All(name => Sensor(sensors, name)) && step.WaitNot.All(name => !Sensor(sensors, name)))
        {
            if (step.Verify is { } verify)
            {
                bool ok = verify(sensors);
                GD.Print($"SELFTEST robot plc: {step.Label}: {(ok ? "ok" : "WRONG")} at {_elapsed:0.0} s");
                if (!ok)
                {
                    RobotArm? robot = Robot();
                    GD.Print($"SELFTEST robot state: angles={robot?.Controller.Angles} holding={robot?.Holding} "
                        + $"removed={Main.View.Find<Remover>("Remover")?.Count} fallen={Main.CountBoxes().Fallen}");
                }

                SortersCheck(step.Label, ok);
            }

            _robotIndex++;
            _robotStepSince = _elapsed;
            step = _robotIndex < _robotPlan.Count ? _robotPlan[_robotIndex] : null;
        }

        var on = new HashSet<string>(step?.On ?? Array.Empty<string>());
        if (step?.Number is { } number)
        {
            _robotNumber = number;
        }

        if (step?.Point is { } point)
        {
            _robotPoint = point;
        }

        if (step?.Rz is { } rz)
        {
            _robotRz = rz;
        }

        // The height of the tip during the line ride, every tick.
        if (step is { Label: "line go" or "line arrive" } && Robot() is { } watched)
        {
            double y = RobotKinematics.Forward(watched.Controller.Geometry, watched.Controller.Angles).Tip.Y;
            _robotLineWorst = Math.Max(_robotLineWorst, Math.Abs(y - _robotLineY));
        }

        // One image for the bits and the numbers, like the link does (plan 44).
        Main.Tags.ApplyActuatorImage(Main.Tags.ActuatorNames.Select(on.Contains).ToArray(),
            Main.Tags.AnalogActuatorNames.Select(name =>
                name == RobotTag("pos") ? _robotNumber
                : name == RobotTag("x") ? _robotPoint.X
                : name == RobotTag("y") ? _robotPoint.Y
                : name == RobotTag("z") ? _robotPoint.Z
                : name == RobotTag("rz") ? _robotRz : 0).ToArray());
    }

    /// <summary>Builds the line with the editor; true when every part was placed.</summary>
    private bool BuildRobotLine()
    {
        Editor.SetDesignMode(true);
        Editor.NewScene();
        SceneItem? robot = Editor.Place("robot_6axis", 0.0f, 0.0f);
        _robotId = robot?.Id;
        bool built = robot is not null
            // Belt 1 runs along +X at z = -0.75; the emitter puts the items on its robot side, 0.5 m from the robot.
            && Editor.Place("belt_conveyor_2m", 0.0f, -0.75f) is not null
            && Editor.Place("emitter_raw_blue", -0.75f, -0.5f) is not null
            && Editor.Place("stop_blade", 0.25f, -0.75f) is not null
            && Editor.Place("diffuse_sensor", 0.0f, -1.5f) is not null
            // Belt 2 at z = +0.75 always runs, to a remover.
            && Editor.Place("belt_conveyor_2m", 0.0f, 0.75f) is not null;
        Editor.SetSelectedParam(SceneTags.AlwaysOn, 1.0);
        built = built && Editor.Place("remover_hood_1m0", 0.75f, 0.75f) is not null;
        return built;
    }

    /// <summary>Teaches the four positions through the editor, solved from points relative to the foot.</summary>
    private bool TeachRobot()
    {
        Editor.Select(_robotId);
        var place = new Vector3d(_robotPick.X, _robotPick.Y, -_robotPick.Z);
        (string Name, Vector3d Point)[] points =
        {
            ("Boven het item", _robotPick + new Vector3d(0.0, 0.2, 0.0)),
            ("Op het item", _robotPick + new Vector3d(0.0, 0.003, 0.0)),
            ("Boven band 2", place + new Vector3d(0.0, 0.2, 0.0)),
            ("Op band 2", place + new Vector3d(0.0, 0.01, 0.0)),
        };
        bool ok = true;
        foreach ((string name, Vector3d point) in points)
        {
            bool solved = Editor.SetRobotDraftToPoint(point, toolDown: true);
            bool added = solved && Editor.AddRobotPose(name) is null;
            GD.Print($"SELFTEST robot teach {name} at {point}: solved={solved} added={added} angles={Editor.RobotDraft}");
            ok &= added;
        }

        IReadOnlyList<RobotPose> poses = Editor.SelectedRobotPoses;
        ok &= poses.Select(pose => pose.Number).SequenceEqual(new[] { 1, 2, 3, 4 });
        bool outOfReach = !Editor.SetRobotDraftToPoint(new Vector3d(1.5, 0.0, 0.0), toolDown: true);
        Editor.SelectRobotPose(0);
        bool homeLocked = Editor.SelectedRobotPose == 0 && Editor.RobotDraft == RobotAngles.Home
            && Editor.OverwriteRobotPose() is not null && Editor.RemoveRobotPose() is not null
            && Editor.SelectedRobotPoses.Count == 4;
        Editor.SelectRobotPose(2);
        bool goTo = Editor.SelectedRobotPose == 2 && Robot() is { } arm && arm.Controller.Angles == poses[1].Angles;
        GD.Print($"SELFTEST robot teach: poses={poses.Count} outOfReachRefused={outOfReach} homeLocked={homeLocked} goTo={goTo}");
        return ok && outOfReach && homeLocked && goTo;
    }

    /// <summary>Saves the scene, wipes it and opens it again; true when the positions are still there.</summary>
    private bool SaveAndOpenRobot()
    {
        string saved = "user://selftest/robot_test" + SceneEditor.FileExtension;
        string before = Main.Scene.ToJson();
        _robotSavedPoses = string.Join("; ", Main.Scene.Find(_robotId!)?.Poses?.Select(pose => $"{pose.Number} {pose.Angles}") ?? Array.Empty<string>());
        bool save = Editor.SaveTo(saved) is null;
        Editor.NewScene();
        bool load = Editor.LoadFrom(saved) is null && Main.Scene.ToJson() == before;
        string after = string.Join("; ", Main.Scene.Find(_robotId!)?.Poses?.Select(pose => $"{pose.Number} {pose.Angles}") ?? Array.Empty<string>());
        GD.Print($"SELFTEST robot files: save={save} load={load} poses={after}");
        return save && load && after == _robotSavedPoses && after.Length > 0;
    }

    /// <summary>
    /// A robot arm on its pedestal between two belts, built with the editor. First one item runs to
    /// the stop so the test knows where to pick; then four positions are taught with the editor's
    /// solver, the scene is saved and opened again, and a PLC program on tags moves four items from
    /// belt 1 to belt 2. A go to a position that was not taught gives an error; reset puts the arm home.
    /// </summary>
    private void RunRobot(double delta)
    {
        _wallClock += delta;
        RobotArm? robot = Robot();

        switch (_controlsPhase)
        {
            case 0:
            {
                bool built = BuildRobotLine();
                Editor.SetDesignMode(false);
                string[] actuators = { "pos 1", "pos 2", "pos 4", "pos 8", "go", "grip" };
                string[] sensors = { "busy", "at pos", "item", "error" };
                SortersCheck("built", built
                    && actuators.All(suffix => Main.Tags.ActuatorNames.Contains(RobotTag(suffix)))
                    && sensors.All(suffix => Main.Tags.SensorNames.Contains(RobotTag(suffix)))
                    && new[] { "Conveyor", "Emitter", "Stop" }.All(Main.Tags.ActuatorNames.Contains)
                    && Main.Tags.SensorNames.Contains("Sensor"));
                _robotPlan = BuildRobotProbe();
                _robotIndex = 0;
                _robotStepSince = _elapsed;
                Main.Camera.Frame(new Vector3(0.0f, 1.0f, -0.2f), 3.5f);
                Main.Camera.SetView(150.0f, -30.0f);
                Main.Sim.Run();
                _controlsPhase = 1;
                break;
            }

            case 1 when _robotPlan is not null && _robotIndex >= _robotPlan.Count:
            {
                Box? first = GetTree().GetNodesInGroup(Box.Group).OfType<Box>().Where(box => !box.IsQueuedForDeletion())
                    .OrderByDescending(box => box.GlobalPosition.X).FirstOrDefault();
                bool probed = first is not null && robot is not null && first.LinearVelocity.Length() < 0.05f;
                if (probed)
                {
                    Vector3 top = first!.GlobalPosition + new Vector3(0.0f, first.Height / 2.0f, 0.0f);
                    _robotPick = robot!.WorldToFoot(top);
                }

                GD.Print($"SELFTEST robot probe: item at {first?.GlobalPosition}, pick {_robotPick} (from the foot)");
                SortersCheck("item rests at the stop", probed && Math.Abs(_robotPick.Z + 0.5) < 0.05);
                Editor.SetDesignMode(true);
                bool taught = TeachRobot();
                SortersCheck("taught four positions", taught);
                SortersCheck("save and open keep the positions", SaveAndOpenRobot());
                Editor.SetDesignMode(false);
                SortersCheck("at home", Robot() is { Holding: false } arm && arm.Controller.Angles == RobotAngles.Home
                    && Main.CountBoxes().InScene == 0);
                _robotPlan = BuildRobotPlan();
                _robotIndex = 0;
                _robotStepSince = _elapsed;
                _wallClock = 0.0;
                Main.Sim.Run();
                _controlsPhase = 2;
                break;
            }

            case 1 when _wallClock >= 30.0:
                GD.Print("SELFTEST robot: no item reached the stop");
                SortersCheck("probe finished in time", false);
                _controlsPhase = 9;
                break;

            case 2 when _robotPlan is not null && _robotIndex >= _robotPlan.Count:
                GD.Print($"SELFTEST robot: plan finished at {_elapsed:0.0} s");
                Main.Sim.Reset();
                _wallClock = 1000.0;
                _controlsPhase = 3;
                break;

            case 2 when _wallClock >= 240.0:
                GD.Print($"SELFTEST robot: stuck in step {_robotIndex} ({_robotPlan?[Math.Min(_robotIndex, _robotPlan.Count - 1)].Label}), "
                    + $"angles={robot?.Controller.Angles} holding={robot?.Holding}");
                SortersCheck("sequence finished in time", false);
                _controlsPhase = 9;
                break;

            case 3 when _wallClock >= 1001.0:
                SortersCheck("reset", robot is { Holding: false, ItemDetected: false } && !robot.Controller.Busy && !robot.Controller.Error
                    && robot.Controller.Angles == RobotAngles.Home && Main.CountBoxes().InScene == 0);
                _controlsPhase = 4;
                break;

            case 4:
            {
                // The same robot with the position as one number (plan 44): the taught positions stay.
                Editor.SetDesignMode(true);
                Editor.Select(_robotId);
                Editor.SetSelectedParam(SceneTags.RobotPositionNumber, 1.0);
                _robotTaught = Editor.SelectedRobotPoses.ToList();
                Editor.SetDesignMode(false);
                SortersCheck("position as number: tags", Main.Tags.AnalogActuatorNames.Contains(RobotTag("pos"))
                    && !Main.Tags.ActuatorNames.Contains(RobotTag("pos 1")) && Main.Tags.ActuatorNames.Contains(RobotTag("go")));
                _robotByNumber = true;
                _robotNumber = 0;
                _robotPlan = BuildRobotNumberPlan();
                _robotIndex = 0;
                _robotStepSince = _elapsed;
                _wallClock = 0.0;
                Main.Sim.Run();
                _controlsPhase = 5;
                break;
            }

            case 5 when _robotPlan is not null && _robotIndex >= _robotPlan.Count:
                GD.Print($"SELFTEST robot: number plan finished at {_elapsed:0.0} s");
                _controlsPhase = 6;
                break;

            case 5 when _wallClock >= 120.0:
                GD.Print($"SELFTEST robot: number plan stuck in step {_robotIndex}");
                SortersCheck("number plan finished in time", false);
                _controlsPhase = 9;
                break;

            case 6:
            {
                // The same robot with a target as a point: x, y, z in millimetres and go point (plan 44).
                Editor.SetDesignMode(true);
                Editor.Select(_robotId);
                Editor.SetSelectedParam(SceneTags.RobotPointTarget, 1.0);
                Editor.SetDesignMode(false);
                SortersCheck("target as point: tags", new[] { "x", "y", "z", "rz" }.All(axis => Main.Tags.AnalogActuatorNames.Contains(RobotTag(axis)))
                    && Main.Tags.ActuatorNames.Contains(RobotTag("go point")) && Main.Tags.ActuatorNames.Contains(RobotTag("go line"))
                    && Main.Tags.ActuatorNames.Contains(RobotTag("go")));
                _robotPoint = (0, 0, 0);
                _robotRz = 0;
                _robotPlan = BuildRobotPointPlan();
                _robotIndex = 0;
                _robotStepSince = _elapsed;
                _wallClock = 0.0;
                Main.Sim.Run();
                _controlsPhase = 7;
                break;
            }

            case 7 when _robotPlan is not null && _robotIndex >= _robotPlan.Count:
                GD.Print($"SELFTEST robot: point plan finished at {_elapsed:0.0} s");
                _controlsPhase = 9;
                break;

            case 7 when _wallClock >= 240.0:
                GD.Print($"SELFTEST robot: point plan stuck in step {_robotIndex} ({_robotPlan?[Math.Min(_robotIndex, _robotPlan.Count - 1)].Label}), "
                    + $"angles={robot?.Controller.Angles} holding={robot?.Holding}");
                SortersCheck("point plan finished in time", false);
                _controlsPhase = 9;
                break;

            case 9:
                _reported = true;
                GD.Print(_sortersOk ? "SELFTEST RESULT: PASS" : "SELFTEST RESULT: FAIL");
                GetTree().Quit(_sortersOk ? 0 : 1);
                break;
        }
    }
}

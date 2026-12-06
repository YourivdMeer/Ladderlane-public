using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using FactorySim.App.Parts;
using FactorySim.App.Ui;
using FactorySim.Core.Scenes;
using FactorySim.Core.Robot;
using Godot;

namespace FactorySim.App;

/// <summary>
/// The editor's panel for teaching positions to a robot arm. The panel edits a draft pose: the
/// arm in the scene jumps to it, by axis or by a point the editor solves for. <i>Nieuw</i> and
/// <i>Overschrijf</i> store the draft as a numbered position of the item. Every change of the
/// positions is one step for undo. The logic is in <see cref="RobotPoses"/> and
/// <see cref="RobotKinematics"/>; this file only shows it.
/// </summary>
public partial class SceneEditor
{

    private readonly SpinBox[] _robotAxes = new SpinBox[RobotAngles.Count];
    private RobotAngles _robotDraft = RobotAngles.Home;
    private string? _robotDraftFor;
    private int _robotPose;
    private Label? _robotTip;

    /// <summary>The pose the panel is editing; the arm in the scene stands on it.</summary>
    public RobotAngles RobotDraft => _robotDraft;

    /// <summary>The position selected in the list; 0 is home.</summary>
    public int SelectedRobotPose => _robotPose;

    /// <summary>The taught positions of the selected robot, or none.</summary>
    public IReadOnlyList<RobotPose> SelectedRobotPoses =>
        _selectedId is not null && _main.Scene.Find(_selectedId) is { } item ? item.Poses ?? Array.Empty<RobotPose>() : Array.Empty<RobotPose>();

    /// <summary>Puts the draft (and the arm) on these angles, clamped to the axis ranges.</summary>
    public void SetRobotDraft(RobotAngles angles)
    {
        if (SelectedRobot() is not { } robot)
        {
            return;
        }

        _robotDraft = robot.Geometry.Clamp(angles);
        _robotDraftFor = robot.Item.Id;
        ShowDraft(robot);
    }

    /// <summary>
    /// Solves the angles for a point relative to the foot of the robot and makes them the draft.
    /// False, with a message, when the point is out of reach; the draft then stays as it was.
    /// </summary>
    public bool SetRobotDraftToPoint(Vector3d point, bool toolDown)
    {
        if (SelectedRobot() is not { } robot)
        {
            return false;
        }

        RobotAngles? angles = RobotKinematics.Solve(robot.Geometry, point, toolDown, _robotDraft);
        if (angles is null)
        {
            ShowStatus(T("robot.outofreach", point), isError: true);
            return false;
        }

        SetRobotDraft(angles.Value);
        return true;
    }

    /// <summary>Selects a position in the list and puts the arm on it (T("robot.goto")); 0 is home.</summary>
    public void SelectRobotPose(int number)
    {
        if (SelectedRobot() is not { } robot)
        {
            return;
        }

        RobotPose? pose = robot.Item.Poses?.FirstOrDefault(candidate => candidate.Number == number);
        if (number != 0 && pose is null)
        {
            return;
        }

        _robotPose = number;
        SetRobotDraft(pose?.Angles ?? RobotAngles.Home);
        UpdateSelectionUi();
    }

    /// <summary>Stores the draft as a new position under the lowest free number; null or an error message.</summary>
    public string? AddRobotPose(string name)
    {
        string? error = ChangePoses(poses => RobotPoses.Add(poses, name, _robotDraft), out IReadOnlyList<RobotPose>? after);
        if (error is null && after is not null)
        {
            _robotPose = after.Where(pose => pose.Name == name.Trim() && pose.Angles == _robotDraft).Select(pose => pose.Number).DefaultIfEmpty(0).Max();
            UpdateSelectionUi();
        }

        return error;
    }

    public string? OverwriteRobotPose() =>
        _robotPose == 0 ? Refuse(T("robot.home.fixed")) : ChangePoses(poses => RobotPoses.Overwrite(poses, _robotPose, _robotDraft), out _);

    public string? RemoveRobotPose()
    {
        if (_robotPose == 0)
        {
            return Refuse(T("robot.home.nodelete"));
        }

        string? error = ChangePoses(poses => RobotPoses.Remove(poses, _robotPose), out _);
        if (error is null)
        {
            _robotPose = 0;
            UpdateSelectionUi();
        }

        return error;
    }

    public string? RenameRobotPose(string name) =>
        _robotPose == 0 ? Refuse(T("robot.home.name")) : ChangePoses(poses => RobotPoses.Rename(poses, _robotPose, name), out _);

    public string? RenumberRobotPose(int number)
    {
        if (_robotPose == 0 || number == _robotPose)
        {
            return _robotPose == 0 ? Refuse(T("robot.home.zero")) : null;
        }

        string? error = ChangePoses(poses => RobotPoses.Renumber(poses, _robotPose, number), out _);
        if (error is null)
        {
            _robotPose = number;
            UpdateSelectionUi();
        }

        return error;
    }

    private string Refuse(string message)
    {
        ShowStatus(message, isError: true);
        return message;
    }

    private string? ChangePoses(Func<IReadOnlyList<RobotPose>?, IReadOnlyList<RobotPose>> change, out IReadOnlyList<RobotPose>? after)
    {
        after = null;
        if (SelectedRobot() is not { } robot)
        {
            return T("robot.none");
        }

        try
        {
            after = change(robot.Item.Poses);
        }
        catch (SceneException e)
        {
            return Refuse(e.Message);
        }

        _history.Record(_main.Scene);
        _main.Scene.SetPoses(robot.Item.Id, after);
        return Rebuild();
    }

    private (SceneItem Item, RobotGeometry Geometry)? SelectedRobot()
    {
        if (_selectedId is null || _main.Scene.Find(_selectedId) is not { } item
            || _main.Catalog.Find(item.Asset) is not { Behaviour: AssetBehaviours.Robot } asset)
        {
            return null;
        }

        return (item, RobotGeometry.FromParams((name, fallback) => item.Param(name, asset, fallback)));
    }

    /// <summary>Jumps the arm of the selected robot to the draft and shows the draft in the fields.</summary>
    private void ShowDraft((SceneItem Item, RobotGeometry Geometry) robot)
    {
        if (_main.View.NodeOf(robot.Item.Id) is RobotArm arm)
        {
            arm.Jump(_robotDraft);
        }

        bool updating = _updatingSelectionUi;
        _updatingSelectionUi = true;
        for (int axis = 0; axis < RobotAngles.Count; axis++)
        {
            if (_robotAxes[axis] is { } box && IsInstanceValid(box))
            {
                box.Value = _robotDraft[axis];
            }
        }

        _updatingSelectionUi = updating;
        if (_robotTip is not null && IsInstanceValid(_robotTip))
        {
            Vector3d tip = RobotKinematics.Forward(robot.Geometry, _robotDraft).Tip;
            _robotTip.Text = T("robot.tip", tip.X, tip.Y, tip.Z);

            // With a target as a point the PLC writes millimetres: show the numbers it would write for this stand (plan 44).
            if (_main.Catalog.Find(robot.Item.Asset) is { } robotAsset && robot.Item.Param(SceneTags.RobotPointTarget, robotAsset, 0.0) > 0.5)
            {
                _robotTip.Text += "\n" + T("robot.tip.plc", Math.Round(tip.X * 1000.0), Math.Round(tip.Y * 1000.0), Math.Round(tip.Z * 1000.0),
                    Math.Round(RobotKinematics.GripperAngle(robot.Geometry, _robotDraft)));
            }
        }
    }

    /// <summary>The section *Posities* of the properties panel, for a robot arm.</summary>
    private void FillRobotPanel(SceneItem item, RobotGeometry geometry)
    {
        if (_robotDraftFor != item.Id)
        {
            _robotDraftFor = item.Id;
            _robotDraft = RobotAngles.Home;
            _robotPose = 0;
        }

        if (_robotPose != 0 && item.Poses?.All(pose => pose.Number != _robotPose) != false)
        {
            _robotPose = 0;
        }

        _paramBox.AddChild(new HSeparator());
        _paramBox.AddChild(Shell.Heading(T("robot.poses")));
        var list = new ItemList { CustomMinimumSize = new Vector2(0.0f, 130.0f), TooltipText = T("robot.poses.tooltip") };
        var numbers = new List<int> { 0 };
        list.AddItem("0 · Home");
        foreach (RobotPose pose in item.Poses ?? Array.Empty<RobotPose>())
        {
            numbers.Add(pose.Number);
            list.AddItem($"{pose.Number} · {pose.Name}");
        }

        list.Select(Math.Max(0, numbers.IndexOf(_robotPose)));
        list.ItemSelected += index => SelectRobotPose(numbers[(int)index]);
        _paramBox.AddChild(list);

        RobotPose? selected = item.Poses?.FirstOrDefault(pose => pose.Number == _robotPose);
        var nameRow = new HBoxContainer();
        var name = new LineEdit
        {
            Text = selected?.Name ?? "Home",
            Editable = selected is not null,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            TooltipText = T("robot.pose.name.tooltip"),
        };
        name.TextSubmitted += text => RenameRobotPose(text);
        nameRow.AddChild(name);
        var number = new SpinBox
        {
            MinValue = 1,
            MaxValue = RobotController.MaxPosition,
            Step = 1,
            Value = Math.Max(1, _robotPose),
            Editable = selected is not null,
            TooltipText = T("robot.pose.number.tooltip"),
        };
        number.ValueChanged += value =>
        {
            if (!_updatingSelectionUi)
            {
                RenumberRobotPose((int)value);
            }
        };
        nameRow.AddChild(number);
        _paramBox.AddChild(nameRow);

        var buttons = new HBoxContainer();
        buttons.AddChild(Shell.MakeButton(T("robot.new"), () => AddRobotPose(NewPoseName(item, name.Text)), T("robot.new.tooltip")));
        buttons.AddChild(Shell.MakeButton(T("robot.overwrite"), () => OverwriteRobotPose(), T("robot.overwrite.tooltip")));
        buttons.AddChild(Shell.MakeButton(T("common.delete"), () => RemoveRobotPose(), T("robot.delete.tooltip")));
        buttons.AddChild(Shell.MakeButton(T("robot.goto"), () => SelectRobotPose(_robotPose), T("robot.goto.tooltip")));
        _paramBox.AddChild(buttons);

        _paramBox.AddChild(Shell.Heading(T("robot.axes")));
        var axes = new GridContainer { Columns = 4 };
        axes.AddThemeConstantOverride("h_separation", 8);
        for (int axis = 0; axis < RobotAngles.Count; axis++)
        {
            int index = axis;
            axes.AddChild(new Label { Text = T("robot.axis", axis + 1) });
            var box = new SpinBox
            {
                MinValue = geometry.Min[axis],
                MaxValue = geometry.Max[axis],
                Step = 0.5,
                Value = _robotDraft[axis],
                CustomMinimumSize = new Vector2(90.0f, 0.0f),
                TooltipText = T("robot.axis.range", geometry.Min[axis], geometry.Max[axis]),
            };
            box.ValueChanged += value =>
            {
                if (!_updatingSelectionUi)
                {
                    double[] values = _robotDraft.ToArray();
                    values[index] = value;
                    SetRobotDraft(RobotAngles.FromArray(values));
                }
            };
            _robotAxes[axis] = box;
            axes.AddChild(box);
        }

        _paramBox.AddChild(axes);

        _paramBox.AddChild(Shell.Heading(T("robot.point")));
        Vector3d tip = RobotKinematics.Forward(geometry, _robotDraft).Tip;
        var point = new GridContainer { Columns = 6 };
        point.AddThemeConstantOverride("h_separation", 6);
        SpinBox x = AddPointField(point, "X", tip.X);
        SpinBox y = AddPointField(point, "Y", tip.Y);
        SpinBox z = AddPointField(point, "Z", tip.Z);
        _paramBox.AddChild(point);
        var solveRow = new HBoxContainer();
        var down = new CheckBox { Text = T("robot.gripperdown"), ButtonPressed = true, FocusMode = Control.FocusModeEnum.None };
        solveRow.AddChild(down);
        solveRow.AddChild(Shell.MakeButton(T("robot.solve"), () => SetRobotDraftToPoint(new Vector3d(x.Value, y.Value, z.Value), down.ButtonPressed),
            T("robot.solve.tooltip")));
        _paramBox.AddChild(solveRow);
        _robotTip = new Label { Modulate = Shell.Muted };
        _paramBox.AddChild(_robotTip);
        _paramBox.AddChild(new Label
        {
            Text = T("robot.ptp.note"),
            Modulate = Shell.Muted,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
        });

        ShowDraft((item, geometry));
    }

    private static SpinBox AddPointField(Container parent, string label, double value)
    {
        parent.AddChild(new Label { Text = label });
        var box = new SpinBox { MinValue = -1.0, MaxValue = 1.5, Step = 0.005, Value = value, CustomMinimumSize = new Vector2(80.0f, 0.0f) };
        parent.AddChild(box);
        return box;
    }

    private static string NewPoseName(SceneItem item, string typed)
    {
        bool fresh = typed.Trim().Length > 0 && typed.Trim() != "Home" && item.Poses?.All(pose => pose.Name != typed.Trim()) != false;
        return fresh ? typed : T("robot.pose.default", (item.Poses?.Count ?? 0) + 1);
    }
}

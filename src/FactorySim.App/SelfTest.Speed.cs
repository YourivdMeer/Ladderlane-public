using System;
using System.Collections.Generic;
using System.Linq;
using FactorySim.App.Parts;
using FactorySim.Core.Scenes;
using FactorySim.Core.Tags;
using Godot;

namespace FactorySim.App;

/// <summary>
/// Self-test "speed" (plan 40): belts with <c>speedFromPlc</c>, a run bit and a speed in percent on an Int tag.
/// Row 1: a 4 m belt with <c>twoWay</c>, an emitter that makes one box, a photo-eye near each end and an encoder.
/// The PLC runs it forward (writes 150: the tag clips to 100, the box drives 0.60 m/s), back at 50 % (0.30 m/s the
/// other way), forward at 0 % (still, no conflict, no message), with the run bit off at 100 % (still), and forward
/// while the speed tag is forced to 25 (0.15 m/s, the encoder counts the same distance). Row 2: belt, bend and belt
/// at 50 % for the whole test, three boxes must get through. Row 3: a belt with a ramp time of 2 s, started and
/// stopped. At the end the trace holds 100, 50, 0 and 25, the speed tag is not a driven tag, and a reset stops it all.
/// The PLC only reads and writes tags; the checks may read the position of the boxes, as <c>bidir</c> does.
/// </summary>
public partial class SelfTest
{
    private const double SpeedTimeout = 120.0;

    private int _spPhase;
    private bool _spPass = true;
    private double _spStart;
    private double _spPhaseStart;
    private int _spStage;
    private bool _spOpen;
    private double _spT0;
    private double _spV0;
    private double _spE0;
    private int _spResetFrames;
    private string _spBelt = string.Empty;
    private string _spSpeed = string.Empty;
    private string _spNear = string.Empty;
    private string _spFar = string.Empty;
    private string _spEncoder = string.Empty;
    private string _spEmitter1 = string.Empty;
    private string _spBeltA = string.Empty;
    private string _spBend = string.Empty;
    private string _spBeltB = string.Empty;
    private string _spEmitter2 = string.Empty;
    private string _spRemover = string.Empty;
    private string _spRamp = string.Empty;
    private string _spEmitter3 = string.Empty;

    /// <summary>The box nearest to a row of the test, by its z; the rows are 6 m apart.</summary>
    private Box? SpeedBox(double z) => GetTree().GetNodesInGroup(Box.Group).OfType<Box>()
        .Where(box => !box.IsQueuedForDeletion() && Math.Abs(box.GlobalPosition.Z - z) < 0.6)
        .OrderBy(box => box.GlobalPosition.X).FirstOrDefault();

    private double SpeedBoxX(double z) => SpeedBox(z)?.GlobalPosition.X ?? double.NaN;

    /// <summary>
    /// Opens a window of simulation time inside the phase and gives the speed of what <paramref name="read"/> returns
    /// when it closes: (end − start) / seconds. Null while it is not yet closed.
    /// </summary>
    private double? SpeedWindow(double inPhase, double from, double to, Func<double> read)
    {
        if (!_spOpen && inPhase >= from)
        {
            _spOpen = true;
            _spT0 = inPhase;
            _spV0 = read();
        }

        if (_spOpen && inPhase >= to)
        {
            _spOpen = false;
            return (read() - _spV0) / (inPhase - _spT0);
        }

        return null;
    }

    private void NextSpeedPhase(int phase, double now)
    {
        _spPhase = phase;
        _spPhaseStart = now;
        _spStage = 0;
        _spOpen = false;
    }

    private void SpeedCheck(string what, bool ok)
    {
        GD.Print($"SELFTEST speed {what}: {(ok ? "ok" : "FAILED")}");
        _spPass &= ok;
    }

    /// <summary>Physics side: plays the PLC on simulation time.</summary>
    private void RunSpeedPhysics()
    {
        double now = Main.Sim.SimTime;
        double inPhase = now - _spPhaseStart;
        (_, int fallen) = Main.CountBoxes();
        _maxFallen = Math.Max(_maxFallen, fallen);
        var on = new HashSet<string>();
        var numbers = new Dictionary<string, int>();
        Conveyor? belt = Main.View.Find<Conveyor>(_spBelt);
        double rowZ = Main.Scene.Items.First(item => item.Name == _spBelt).Z;
        double rampZ = Main.Scene.Items.First(item => item.Name == _spRamp).Z;

        if (_spPhase is >= 1 and <= 10)
        {
            // Row 2 runs the whole test: belt, bend and belt at 50 %, with an emitter every 4 s.
            foreach (string name in new[] { _spBeltA, _spBend, _spBeltB, _spEmitter2 })
            {
                on.Add(name);
            }

            foreach (string name in new[] { _spBeltA, _spBend, _spBeltB })
            {
                numbers[SceneTags.ConveyorSpeed(name)] = 50;
            }

            // Rows 1 and 3 each make one box and wait.
            if (Main.View.Find<Emitter>(_spEmitter1) is { EmittedCount: 0 })
            {
                on.Add(_spEmitter1);
            }

            if (Main.View.Find<Emitter>(_spEmitter3) is { EmittedCount: 0 })
            {
                on.Add(_spEmitter3);
            }

            if (now - _spStart > SpeedTimeout)
            {
                SpeedCheck($"timeout in phase {_spPhase}", false);
                NextSpeedPhase(11, now);
            }
        }

        switch (_spPhase)
        {
            case 1:
                // Belts off, let the boxes fall and settle.
                if (inPhase >= 1.5 && SpeedBox(rowZ) is not null && SpeedBox(rampZ) is not null)
                {
                    NextSpeedPhase(2, now);
                }

                break;
            case 2:
                // Forward, the PLC writes 150: the tag clips to 100 and the belt runs at its set speed.
                on.Add(_spBelt);
                numbers[_spSpeed] = 150;
                if (SpeedWindow(inPhase, 0.5, 2.5, () => SpeedBoxX(rowZ)) is double forward)
                {
                    int number = Main.Tags.GetActuatorNumber(_spSpeed);
                    SpeedCheck($"forward, the PLC writes 150: tag {number}, box {forward:0.000} m/s", number == 100 && Math.Abs(forward - 0.60) <= 0.03);
                    NextSpeedPhase(3, now);
                }

                break;
            case 3:
                // Carry on forward until the far eye sees the box.
                on.Add(_spBelt);
                numbers[_spSpeed] = 100;
                if (PanelSensor(_spFar))
                {
                    NextSpeedPhase(4, now);
                }
                else if (inPhase > 15.0)
                {
                    SpeedCheck("the box reaches the far eye", false);
                    NextSpeedPhase(11, now);
                }

                break;
            case 4:
                // Back at 50 %.
                on.Add(SceneTags.ConveyorReverse(_spBelt));
                numbers[_spSpeed] = 50;
                if (SpeedWindow(inPhase, 0.5, 2.5, () => SpeedBoxX(rowZ)) is double back)
                {
                    SpeedCheck($"reverse at 50 %: box {back:0.000} m/s, belt backward={belt?.Backward} fraction {belt?.SpeedFraction:0.00}",
                        Math.Abs(back + 0.30) <= 0.015 && belt is { Backward: true });
                    NextSpeedPhase(5, now);
                }

                break;
            case 5:
                // Run bit on, 0 %: still, no conflict and no message.
                on.Add(_spBelt);
                numbers[_spSpeed] = 0;
                if (SpeedWindow(inPhase, 1.5, 2.5, () => SpeedBoxX(rowZ)) is double zero)
                {
                    string warning = Main.Shell.StatusWarning.Text;
                    SpeedCheck($"run bit on at 0 %: box {zero * 1000.0:0.0} mm/s, running={belt?.Running}, fraction {belt?.SpeedFraction}, conflict={belt?.Conflict}, status \"{warning}\"",
                        Math.Abs(zero) < 0.01 && belt is { Running: false, Conflict: false, SpeedFraction: 0.0f } && warning.Length == 0);
                    NextSpeedPhase(6, now);
                }

                break;
            case 6:
                // Run bit off, 100 %: still.
                numbers[_spSpeed] = 100;
                if (SpeedWindow(inPhase, 0.0, 1.0, () => SpeedBoxX(rowZ)) is double off)
                {
                    SpeedCheck($"run bit off at 100 %: box {off * 1000.0:0.0} mm/s, running={belt?.Running}",
                        Math.Abs(off) < 0.01 && belt is { Running: false });
                    Main.Tags.Force(_spSpeed, 25);
                    NextSpeedPhase(7, now);
                }

                break;
            case 7:
            {
                // Forward at 100, but the speed tag is forced to 25: 0.15 m/s, and the encoder counts the same distance.
                on.Add(_spBelt);
                numbers[_spSpeed] = 100;
                Encoder? encoder = Main.View.Find<Encoder>(_spEncoder);
                if (!_spOpen && inPhase >= 0.5)
                {
                    _spE0 = encoder?.Distance ?? double.NaN;
                }

                if (SpeedWindow(inPhase, 0.5, 2.5, () => SpeedBoxX(rowZ)) is double forced)
                {
                    double counted = ((encoder?.Distance ?? double.NaN) - _spE0) / (inPhase - _spT0);
                    int number = Main.Tags.GetActuatorNumber(_spSpeed);
                    SpeedCheck($"forced to 25: tag {number}, box {forced:0.000} m/s, encoder {counted:0.000} m/s",
                        number == 25 && Math.Abs(forced - 0.15) <= 0.0075 && Math.Abs(counted - 0.15) <= 0.0075);
                    Main.Tags.Release(_spSpeed);
                    NextSpeedPhase(8, now);
                }

                break;
            }

            case 8:
            case 9:
            {
                // Row 3, ramp time 2 s. Phase 8: run bit on at 100 % from standstill; phase 9: run bit off.
                string rampSpeed = SceneTags.ConveyorSpeed(_spRamp);
                numbers[rampSpeed] = 100;
                if (_spPhase == 8)
                {
                    on.Add(_spRamp);
                }

                if (_spStage == 0 && SpeedWindow(inPhase, 0.9, 1.1, () => SpeedBoxX(rampZ)) is double middle)
                {
                    SpeedCheck($"ramp, phase {_spPhase}, 1 s in: box {middle:0.000} m/s",
                        Math.Abs(middle - 0.30) <= 0.045);
                    _spStage = 1;
                }
                else if (_spStage == 1 && SpeedWindow(inPhase, 2.4, 2.6, () => SpeedBoxX(rampZ)) is double end)
                {
                    Conveyor? ramp = Main.View.Find<Conveyor>(_spRamp);
                    bool ok = _spPhase == 8 ? Math.Abs(end - 0.60) <= 0.03 : Math.Abs(end) < 0.025 && ramp is { Running: false };
                    SpeedCheck($"ramp, phase {_spPhase}, 2.5 s in: box {end:0.000} m/s, belt fraction {ramp?.SpeedFraction:0.00}", ok);
                    NextSpeedPhase(_spPhase + 1, now);
                }

                break;
            }

            case 10:
            {
                // Row 2: three boxes through belt, bend and belt.
                Remover? remover = Main.View.Find<Remover>(_spRemover);
                if (remover is { Count: >= 3 } || now - _spStart > 60.0)
                {
                    SpeedCheck($"bend row: {remover?.Count} boxes removed at {now - _spStart:0.0} s, fallen {_maxFallen}", remover is { Count: >= 3 } && _maxFallen == 0);
                    NextSpeedPhase(11, now);
                }

                break;
            }
        }

        // After the end the PLC writes nothing: the frame side resets the scene.
        if (_spPhase <= 10)
        {
            Main.Tags.ApplyActuators(Main.Tags.ActuatorNames.Select(on.Contains).ToArray());
            Main.Tags.ApplyActuatorNumbers(Main.Tags.AnalogActuatorNames.Select(name => numbers.GetValueOrDefault(name)).ToArray());
        }
    }

    /// <summary>Frame side: builds the scene, and resets at the end.</summary>
    private void RunSpeedFrame()
    {
        switch (_spPhase)
        {
            case 0:
            {
                Editor.SetDesignMode(true);
                Editor.NewScene();
                bool built = PlaceAt("belt_conveyor_4m", 0.0f, 0.0f) && SetParam(SceneTags.SpeedFromPlc, 1.0) && SetParam(SceneTags.TwoWay, 1.0)
                    && PlaceAt("emitter_gantry", -1.75f, 0.0f) && SetParam("highRatio", 0.0)
                    && PlaceAt("diffuse_sensor", -1.0f, -0.6f)
                    && PlaceAt("diffuse_sensor", 1.5f, -0.6f)
                    && PlaceAt("incremental_encoder", 0.0f, 0.0f)

                    // Row 2, as in the self-test "line": belt, bend and belt, now six metres further on.
                    && PlaceAt("belt_conveyor_2m", 0.0f, 6.0f) && SetParam(SceneTags.SpeedFromPlc, 1.0)
                    && PlaceAt("emitter_gantry", -0.5f, 6.0f) && SetParam("interval", 4.0) && SetParam("highRatio", 0.0)
                    && PlaceAt("belt_conveyor_curved", 1.0f, 5.0f, 270.0f) && SetParam(SceneTags.SpeedFromPlc, 1.0)
                    && PlaceAt("belt_conveyor_2m", 2.0f, 4.0f, 90.0f) && SetParam(SceneTags.SpeedFromPlc, 1.0)
                    && PlaceAt("remover_hood_1m0", 2.0f, 2.75f, 90.0f)

                    // Row 3: a belt with a ramp time.
                    && PlaceAt("belt_conveyor_4m", 0.0f, -6.0f) && SetParam(SceneTags.SpeedFromPlc, 1.0) && SetParam(SceneTags.RampTime, 2.0)
                    && PlaceAt("emitter_gantry", -1.75f, -6.0f) && SetParam("highRatio", 0.0);
                Editor.SetDesignMode(false);

                SceneItem[] items = Main.Scene.Items.ToArray();
                string NameOf(string asset, Func<SceneItem, bool> where) => items.FirstOrDefault(item => item.Asset == asset && where(item))?.Name ?? string.Empty;
                _spBelt = NameOf("belt_conveyor_4m", item => Math.Abs(item.Z) < 1.0);
                _spSpeed = SceneTags.ConveyorSpeed(_spBelt);
                _spNear = NameOf("diffuse_sensor", item => item.X < 0.0);
                _spFar = NameOf("diffuse_sensor", item => item.X > 0.0);
                _spEncoder = NameOf("incremental_encoder", _ => true);
                _spEmitter1 = NameOf("emitter_gantry", item => Math.Abs(item.Z) < 1.0);
                _spBeltA = NameOf("belt_conveyor_2m", item => item.Z > 5.5);
                _spBend = NameOf("belt_conveyor_curved", _ => true);
                _spBeltB = NameOf("belt_conveyor_2m", item => item.Z < 5.5);
                _spEmitter2 = NameOf("emitter_gantry", item => item.Z > 5.5);
                _spRemover = NameOf("remover_hood_1m0", _ => true);
                _spRamp = NameOf("belt_conveyor_4m", item => item.Z < -5.0);
                _spEmitter3 = NameOf("emitter_gantry", item => item.Z < -5.0);

                // The tags: the run bit, the reverse bit and the speed number on the first input register.
                TagMapEntry? speed = Main.TagMap.Entries.FirstOrDefault(tag => tag.Name == _spSpeed);
                IoPoint? point = IoList.Build(Main.Scene, Main.Catalog, Main.TagMap.Entries).FirstOrDefault(p => p.Tag.Name == _spSpeed);
                bool tags = Main.Tags.ActuatorNames.Contains(_spBelt) && Main.Tags.ActuatorNames.Contains(SceneTags.ConveyorReverse(_spBelt))
                    && Main.Tags.AnalogActuatorNames.Contains(_spSpeed)
                    && speed is { Area: ModbusArea.InputRegister, Offset: 0, IecAddress: "%QW0", Unit: "%", Max: 100 }
                    && point is { Signal: "speed" } && IoList.IecType(point.Tag) == "INT";
                GD.Print($"SELFTEST speed: actuators={string.Join(", ", Main.Tags.ActuatorNames)} analog={string.Join(", ", Main.Tags.AnalogActuatorNames)}");
                bool parts = Main.View.Find<Conveyor>(_spBelt) is not null && Main.View.Find<CurveConveyor>(_spBend) is not null
                    && Main.View.Find<Encoder>(_spEncoder) is not null && Main.View.Find<Remover>(_spRemover) is not null
                    && new[] { _spNear, _spFar, _spEmitter1, _spBeltA, _spBeltB, _spEmitter2, _spRamp, _spEmitter3 }.All(name => name.Length > 0);
                SpeedCheck("built", built && tags && parts);

                // The belt bits count in the production figures; the speed does not.
                SpeedCheck("production figures: run and reverse bit yes, speed no",
                    Main.View.DrivenTags.Contains(_spBelt) && Main.View.DrivenTags.Contains(SceneTags.ConveyorReverse(_spBelt))
                    && !Main.View.DrivenTags.Contains(_spSpeed));
                Main.Camera.Frame(new Vector3(0.5f, 0.8f, 0.0f), 16.0f);
                Main.Sim.Run();
                _spStart = Main.Sim.SimTime;
                NextSpeedPhase(1, Main.Sim.SimTime);
                break;
            }

            case 11:
            {
                // The trace holds the numbers the belt really had, the forced one too.
                IReadOnlyList<TagChange> changes = Main.Recorder.Changes(_spSpeed, 0.0, Main.Sim.SimTime);
                bool trace = new[] { 100, 50, 0, 25 }.All(number => changes.Any(change => change.Value == number))
                    && changes.Any(change => change.Value == 25 && change.Forced);
                SpeedCheck($"trace: {string.Join(" ", changes.Select(change => change.Value + (change.Forced ? "f" : string.Empty)))}", trace);
                SaveScreenshot(suffix: "_speed");
                Main.Sim.Reset();
                _spPhase = 12;
                break;
            }

            case 12:
            {
                if (++_spResetFrames < 10)
                {
                    break;
                }

                Conveyor? belt = Main.View.Find<Conveyor>(_spBelt);
                Conveyor? ramp = Main.View.Find<Conveyor>(_spRamp);
                CurveConveyor? bend = Main.View.Find<CurveConveyor>(_spBend);
                SpeedCheck($"reset: number {Main.Tags.GetActuatorNumber(_spSpeed)}, belt running={belt?.Running} fraction {belt?.SpeedFraction}, "
                    + $"ramp belt running={ramp?.Running}, bend fraction {bend?.SpeedFraction}, status \"{Main.Shell.StatusWarning.Text}\"",
                    Main.Tags.GetActuatorNumber(_spSpeed) == 0 && belt is { Running: false, SpeedFraction: 0.0f, Conflict: false }
                    && ramp is { Running: false, SpeedFraction: 0.0f } && bend is { SpeedFraction: 0.0f }
                    && Main.Shell.StatusWarning.Text.Length == 0);
                _reported = true;
                GD.Print(_spPass ? "SELFTEST RESULT: PASS" : "SELFTEST RESULT: FAIL");
                GetTree().Quit(_spPass ? 0 : 1);
                break;
            }
        }
    }
}

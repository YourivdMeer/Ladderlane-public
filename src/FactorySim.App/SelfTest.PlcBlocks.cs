using System;
using System.Collections.Generic;
using System.Diagnostics;
using FactorySim.Core;
using FactorySim.Core.Iec;
using FactorySim.Core.Plc;
using Godot;

namespace FactorySim.App;

/// <summary>
/// Self-test "plcfb" (plan 79): the acceptance program <c>codesys/acceptatie/PLC_PRG.st</c> runs in the built-in PLC on the sorting line, and its timer
/// <c>TON</c> is judged on simulation time, never on the clock of the pc. The test is a row of numbered phases, one after the other:
/// <list type="number">
/// <item>the line at ×1 and at ×4 sorts the same 10 boxes the same way;</item>
/// <item>with the sensor <c>Pusher front</c> forced FALSE the watchdog trips 3.000 s of simulation time after the push began (±1 tick), at ×4, and the belt stands still;</item>
/// <item>two seconds of real time in pause: <c>tonPush.ET</c>, the scans and the fault do not move;</item>
/// <item>after the pause the watchdog goes on where it stopped; then release and reset: the fault is gone and every variable has its start value.</item>
/// </list>
/// To add a phase (plans 80, 81 and 85): write a method that returns true when the phase is done (called every simulation tick; a second one for the frame side
/// when the phase must run while the simulation is paused), and add one line to <see cref="PlcFbPhases"/>. The next number is 5. A phase says what it saw with
/// <see cref="FbCheck"/>; <see cref="_fbSub"/> is its own state (0 at the start) and <see cref="_fbTicks"/> counts the ticks since <see cref="FbBegin"/>.
/// </summary>
public partial class SelfTest
{
    /// <summary>The program of the acceptance test, from the root of the repository.</summary>
    public const string AcceptancePlcPath = "codesys/acceptatie/PLC_PRG.st";

    private const int FbBoxes = 10;
    private const int FbPulseTicks = 36;            // 0.3 s on Start, like an operator
    private const int FbDrainTicks = 1200;
    private const int FbSettleTicks = 12;
    private const double FbPauseRealSeconds = 2.0;
    private const double FbWatchdogSeconds = 3.0;

    private readonly record struct FbResult(int Removed, int EndLow, int EndHigh, int LaneLow, int LaneHigh, long Sorted, int Fallen, double SimTime);

    private readonly Stopwatch _fbClock = new();
    private int _fbPhase;
    private int _fbSub;
    private int _fbTicks;
    private int _fbFrames;
    private bool _fbPass = true;
    private bool _fbStarted;
    private bool _fbFinished;
    private int _fbFallen;
    private int _fbRun;
    private readonly FbResult[] _fbResults = new FbResult[2];
    private double _fbPushAt = -1.0;
    private long _fbPushScans;
    private long _fbEtPaused;
    private long _fbScansPaused;
    private double _fbResumeAt;

    /// <summary>
    /// The phases of the test, in order; the number of a phase is its place in this row, counted from 1. Each phase has a method for every simulation tick and,
    /// when it must also run while the simulation does not, one for every frame. Both return true when the phase is done.
    /// </summary>
    private (string Name, Func<bool>? Tick, Func<bool>? Frame)[] PlcFbPhases => new (string, Func<bool>?, Func<bool>?)[]
    {
        ("scale", FbScaleTick, null),
        ("watchdog", FbWatchdogTick, null),
        ("pause", FbPauseTick, FbPauseFrame),
        ("reset", FbResetTick, FbResetFrame),
    };

    private void StartPlcFb()
    {
        Main.Sim.Run();
        _fbStarted = StartStPlcFrom(AcceptancePlcPath, "plcfb");
        if (!_fbStarted)
        {
            _fbPass = false;
        }
    }

    // ---------------------------------------------------------------- the runner

    /// <summary>Physics side: one call per simulation tick, only while the simulation runs.</summary>
    private void RunPlcFbPhysics()
    {
        if (!FbReady())
        {
            return;
        }

        _fbTicks++;
        (string Name, Func<bool>? Tick, Func<bool>? Frame)[] phases = PlcFbPhases;
        if (_fbPhase < phases.Length && phases[_fbPhase].Tick is { } tick && tick())
        {
            FbNext();
        }
    }

    /// <summary>Frame side: runs in every frame, also while the simulation is paused.</summary>
    private void RunPlcFbFrame()
    {
        if (!FbReady())
        {
            return;
        }

        _fbFrames++;
        (string Name, Func<bool>? Tick, Func<bool>? Frame)[] phases = PlcFbPhases;
        if (_fbPhase < phases.Length)
        {
            if (phases[_fbPhase].Frame is { } frame && frame())
            {
                FbNext();
            }
        }
        else
        {
            FbFinish();
        }
    }

    private bool FbReady()
    {
        if (_fbFinished)
        {
            return false;
        }

        if (!_fbStarted)
        {
            FbFinish();
            return false;
        }

        return Main.Link?.Status == LinkStatus.Connected && StLink is not null;
    }

    private void FbNext()
    {
        _fbPhase++;
        _fbSub = 0;
        _fbTicks = 0;
        _fbFrames = 0;
    }

    private void FbFinish()
    {
        if (_fbFinished)
        {
            return;
        }

        _fbFinished = true;
        _reported = true;
        Main.StartOverride = null;
        Main.StopOverride = null;
        Main.Tags.ReleaseAll();
        EmbeddedPlcLink? link = StLink;
        bool ran = link is { Program.IsFaulted: false };
        GD.Print($"SELFTEST plcfb: phases done={_fbPhase}/{PlcFbPhases.Length} faulted={link?.Program.IsFaulted} error={_stpError ?? "none"}");
        bool pass = _fbPass && ran && _stpError is null && _fbPhase == PlcFbPhases.Length;
        GD.Print(pass ? "SELFTEST RESULT: PASS" : "SELFTEST RESULT: FAIL");
        GetTree().Quit(pass ? 0 : 1);
    }

    /// <summary>What a phase saw: one line with the number and the name of the phase.</summary>
    private void FbCheck(bool ok, string detail)
    {
        string name = PlcFbPhases[Math.Min(_fbPhase, PlcFbPhases.Length - 1)].Name;
        GD.Print($"SELFTEST plcfb phase {_fbPhase + 1} {name}: {detail} -> {(ok ? "ok" : "FAILED")}");
        _fbPass &= ok;
    }

    /// <summary>True (and the phase has failed) when it is not done after <paramref name="seconds"/> of simulation time.</summary>
    private bool FbTimedOut(double seconds, string what)
    {
        if (_fbTicks <= seconds * 120.0)
        {
            return false;
        }

        FbCheck(false, $"timed out after {seconds:0} s of simulation time ({what})");
        return true;
    }

    /// <summary>A clean start of a phase: scene and PLC reset, a time scale, no forces, Start and Stop released, the simulation running.</summary>
    private void FbBegin(double scale)
    {
        Main.Sim.Reset();
        Main.Sim.SetTimeScale(scale);
        Main.StartOverride = false;
        Main.StopOverride = false;
        Main.Tags.ReleaseAll();
        _fbTicks = 0;
        _fbFallen = 0;
        Main.Sim.Run();
    }

    private int FbFallen()
    {
        (_, int fallen) = Main.CountBoxes();
        return fallen;
    }

    private static long FbNumber(PlcProgram program, string name) => Convert.ToInt64(program.Get(name));

    private static bool FbBool(PlcProgram program, string name) => program.Get(name) is true;

    // ---------------------------------------------------------------- phase 1: the same result at x1 and at x4

    private bool FbScaleTick()
    {
        PlcProgram program = StLink!.Program;
        int removed = EndRemover.Count + LaneRemover.Count;
        switch (_fbSub)
        {
            case 0:
                FbBegin(_fbRun == 0 ? 1.0 : 4.0);
                _fbSub = 1;
                return false;
            case 1:
                _fbFallen = Math.Max(_fbFallen, FbFallen());
                Main.StartOverride = _fbTicks < FbPulseTicks;       // a short pulse on Start
                if (removed >= FbBoxes)
                {
                    Main.StartOverride = false;
                    Main.StopOverride = true;
                    _fbTicks = 0;
                    _fbSub = 2;
                }
                else if (FbTimedOut(FbBoxes * 6.0 + 30.0, $"{removed} of {FbBoxes} boxes"))
                {
                    return true;
                }

                return false;
            default:
                // A box pushed just before Stop may still be on its way to the lane: wait until the PLC and the lane count the same.
                _fbFallen = Math.Max(_fbFallen, FbFallen());
                long sorted = FbNumber(program, "nSorted");
                if (sorted != LaneRemover.HighCount && _fbTicks <= FbDrainTicks)
                {
                    return false;
                }

                _fbResults[_fbRun] = new FbResult(
                    EndRemover.Count + LaneRemover.Count, EndRemover.LowCount, EndRemover.HighCount, LaneRemover.LowCount, LaneRemover.HighCount, sorted, _fbFallen, Main.Sim.SimTime);
                _fbRun++;
                if (_fbRun < _fbResults.Length)
                {
                    _fbSub = 0;
                    return false;
                }

                FbJudgeScale();
                return true;
        }
    }

    private void FbJudgeScale()
    {
        double[] scales = { 1.0, 4.0 };
        bool each = true;
        for (int i = 0; i < _fbResults.Length; i++)
        {
            FbResult r = _fbResults[i];
            bool sortedRight = r.Removed >= FbBoxes && r.EndHigh == 0 && r.LaneLow == 0 && r.Fallen == 0 && r.LaneHigh > 0 && r.Sorted == r.LaneHigh;
            GD.Print($"SELFTEST plcfb scale x{scales[i]:0.##}: removed={r.Removed} end low={r.EndLow} high={r.EndHigh} lane low={r.LaneLow} high={r.LaneHigh} "
                + $"PLC counter={r.Sorted} fallen={r.Fallen} sim={r.SimTime:0.00}s -> {(sortedRight ? "ok" : "FAILED")}");
            each &= sortedRight;
        }

        FbResult a = _fbResults[0];
        FbResult b = _fbResults[1];
        bool same = a.Removed == b.Removed && a.EndLow == b.EndLow && a.LaneHigh == b.LaneHigh && a.Sorted == b.Sorted;
        FbCheck(each && same, $"x1 and x4 sort {FbBoxes} boxes the same way: low {a.EndLow}/{b.EndLow}, high {a.LaneHigh}/{b.LaneHigh}, counter {a.Sorted}/{b.Sorted}");
    }

    // ---------------------------------------------------------------- phase 2: the watchdog trips after 3.000 s of simulation time

    private bool FbWatchdogTick()
    {
        PlcProgram program = StLink!.Program;
        switch (_fbSub)
        {
            case 0:
                FbBegin(4.0);
                Main.Tags.Force("Pusher front", false);      // the pusher never reaches its end position
                _fbPushAt = -1.0;
                _fbSub = 1;
                return false;
            case 1:
                Main.StartOverride = _fbTicks < FbPulseTicks;
                if (_fbPushAt < 0.0 && FbNumber(program, "nStep") == 10)
                {
                    _fbPushAt = Main.Sim.SimTime;            // the tick in which the push begins; the timer starts in the same scan
                    _fbPushScans = program.Scans;
                }

                if (FbBool(program, "bFault"))
                {
                    double seconds = Main.Sim.SimTime - _fbPushAt;
                    long scans = program.Scans - _fbPushScans;
                    bool exact = _fbPushAt >= 0.0 && Math.Abs(seconds - FbWatchdogSeconds) <= TickSeconds + 1e-6 && Math.Abs(scans - 360) <= 1;
                    FbCheck(exact, $"fault {seconds:0.000} s of simulation time and {scans} scans after the push began (expected {FbWatchdogSeconds:0.000} s, 360 scans, +-1 tick)");
                    _fbTicks = 0;
                    _fbSub = 2;
                }
                else if (FbTimedOut(60.0, "the watchdog did not trip"))
                {
                    return true;
                }

                return false;
            default:
                // The belt drops one scan after the fault, as in the test PLC (run is evaluated before the watchdog).
                if (_fbTicks < FbSettleTicks)
                {
                    return false;
                }

                bool still = !Main.Tags.GetActuator("Conveyor") && !Main.Tags.GetActuator("Emitter") && !FbBool(program, "bRun") && FbBool(program, "bFault");
                FbCheck(still, $"belt={Main.Tags.GetActuator("Conveyor")} emitter={Main.Tags.GetActuator("Emitter")} bRun={FbBool(program, "bRun")} bFault={FbBool(program, "bFault")}");
                return true;
        }
    }

    // ---------------------------------------------------------------- phase 3: two seconds of real time in pause

    private bool FbPauseTick()
    {
        PlcProgram program = StLink!.Program;
        switch (_fbSub)
        {
            case 0:
                // Start with Stop released clears the fault; the next high box at the pusher starts the push and the timer again (the sensor is still forced).
                _fbTicks = 0;
                _fbSub = 1;
                return false;
            case 1:
                Main.StartOverride = _fbTicks < FbPulseTicks;
                if (FbNumber(program, "nStep") == 10 && FbNumber(program, "tonPush.ET") >= 1000)
                {
                    Main.Sim.Pause();
                    _fbFrames = 0;
                    _fbSub = 2;
                }
                else if (FbTimedOut(60.0, "the timer did not run again"))
                {
                    return true;
                }

                return false;
            default:
                return false;
        }
    }

    private bool FbPauseFrame()
    {
        PlcProgram program = StLink!.Program;
        switch (_fbSub)
        {
            case 2 when _fbFrames >= 3:
                _fbEtPaused = FbNumber(program, "tonPush.ET");
                _fbScansPaused = program.Scans;
                _fbClock.Restart();
                _fbSub = 3;
                return false;
            case 3 when _fbClock.Elapsed.TotalSeconds >= FbPauseRealSeconds:
                long et = FbNumber(program, "tonPush.ET");
                bool ok = Main.Sim.State == SimState.Paused && et == _fbEtPaused && program.Scans == _fbScansPaused && !FbBool(program, "bFault") && et > 0;
                FbCheck(ok, $"after {_fbClock.Elapsed.TotalSeconds:0.0} s of real time in pause: tonPush.ET {_fbEtPaused} -> {et} ms, scans {_fbScansPaused} -> {program.Scans}, "
                    + $"bFault={FbBool(program, "bFault")}, state={Main.Sim.State}");
                return true;
            default:
                return false;
        }
    }

    // ---------------------------------------------------------------- phase 4: on after the pause, then release and reset

    private bool FbResetFrame()
    {
        if (_fbSub == 0)
        {
            _fbResumeAt = Main.Sim.SimTime;
            _fbTicks = 0;
            Main.Sim.Run();
            _fbSub = 1;
        }

        return false;
    }

    private bool FbResetTick()
    {
        PlcProgram program = StLink!.Program;
        switch (_fbSub)
        {
            case 1:
                Main.StartOverride = false;
                if (FbBool(program, "bFault"))
                {
                    // The time after the pause is what was left: 3 s minus what the timer had counted before it.
                    double left = FbWatchdogSeconds - _fbEtPaused / 1000.0;
                    double seconds = Main.Sim.SimTime - _fbResumeAt;
                    bool continued = Math.Abs(seconds - left) <= 2 * TickSeconds + 1e-6;
                    FbCheck(continued, $"the watchdog trips {seconds:0.000} s after the pause (expected {left:0.000} s: 3 s minus {_fbEtPaused} ms)");
                    _fbSub = 2;
                }
                else if (FbTimedOut(30.0, "the watchdog did not trip after the pause"))
                {
                    return true;
                }

                return false;
            case 2:
                Main.Tags.Release("Pusher front");
                Main.Sim.Reset();
                bool initial = FbAllInitial(program, out string detail);
                bool clean = !FbBool(program, "bFault") && program.Scans == 0 && !program.IsFaulted;
                FbCheck(initial && clean, $"released and reset: bFault={FbBool(program, "bFault")}, scans={program.Scans}, {detail}");
                return true;
            default:
                return false;
        }
    }

    /// <summary>True when every variable of the program (not the places of the blocks) has its start value; <paramref name="detail"/> lists the first that has not.</summary>
    private static bool FbAllInitial(PlcProgram program, out string detail)
    {
        var different = new List<string>();
        int count = 0;
        foreach (VariableSlot slot in program.Slots)
        {
            if (slot.Type.Kind == IecTypeKind.FunctionBlock)
            {
                continue;
            }

            count++;
            object? value = program.Get(slot.FullName);
            object expected = slot.Initial ?? (slot.Type.Kind == IecTypeKind.Bool ? false : slot.Type.Kind == IecTypeKind.Real ? 0.0 : 0L);
            bool same = value is bool b ? expected is bool eb && b == eb
                : value is double d ? Math.Abs(d - Convert.ToDouble(expected, System.Globalization.CultureInfo.InvariantCulture)) < 1e-12
                : Convert.ToInt64(value) == Convert.ToInt64(expected);
            if (!same)
            {
                different.Add($"{slot.FullName}={value} (start {expected})");
            }
        }

        detail = different.Count == 0 ? $"all {count} variables at their start value" : $"{different.Count} of {count} variables not at their start value: {string.Join(", ", different.GetRange(0, Math.Min(5, different.Count)))}";
        return different.Count == 0;
    }
}

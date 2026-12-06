using System;
using System.Linq;
using FactorySim.Core.Scenes;
using Godot;

namespace FactorySim.App;

/// <summary>
/// Self-test "sorterangle" (plan 72): the row of the wheel sorter of <c>snap</c> (belt, sorter, a belt clicked to the left exit) with
/// other angles and another length than the 45° and 1 m of the library, set in the params of the item. The exit of the sorter lies
/// where <c>ScenePorts.WheelExitAlong</c> says; three boxes run over it with the left wheels up. Two things must hold: the centre
/// of every box crosses the edge of the sorter within 3 cm of the exit, measured sideways to the belt (the distance along the edge
/// times sin(angle); measured between frames), and every box then runs within 5 cm of the centre line of the belt that clicked
/// onto the exit. Each case prints the measured turn point, so a new angle or length is measured here first.
/// </summary>
public partial class SelfTest
{
    /// <summary>Angle (degrees) and length (metres) of the sorter, one row each. 45° at 1 m is measured by <c>snap</c> and <c>bodyorder</c>.</summary>
    private static readonly (double Angle, double Length)[] SorterCases = { (30.0, 1.0), (60.0, 1.0), (75.0, 1.0), (45.0, 1.4) };

    /// <summary>How far, sideways to the exit belt, a box may cross the edge from the exit, in metres.</summary>
    private const double SorterExitReach = 0.03;

    private int _saIndex;
    private int _saStep;

    /// <summary>Physics side: the row runs until three boxes are out.</summary>
    private void RunSorterAnglePhysics()
    {
        if (_saStep == 1 && _snPhase == 6)
        {
            RunSnapRowPhysics();
        }
    }

    /// <summary>Frame side: builds the row for the next case, and reports after the last.</summary>
    private void RunSorterAngleFrame()
    {
        if (_saStep == 0)
        {
            if (!_snHooked)
            {
                _snHooked = true;
                Main.View.ItemEmitted += (_, _) => _snEmitted++;
                Main.View.ItemRemoved += (_, _) => _snRemoved++;
            }

            (_snAngle, _snSorterLength) = SorterCases[_saIndex];
            BuildSnapRow(chain: false);
            _snPhase = 6;
            _saStep = 1;
            return;
        }

        if (_saStep != 1 || _snPhase != 7)
        {
            return;
        }

        double exit = LeftSorterExit().X;
        double centre = 1.0 + _snSorterLength / 2.0;                    // the first belt ends at x = 1
        double angle = _snAngle * Math.PI / 180.0;
        bool crossed = _snCrossX.Count >= SnapRowBoxes;
        double cross = crossed ? _snCrossX.Average() : double.NaN;
        double turn = cross - centre - 0.4 / Math.Tan(angle);           // where the box starts to turn, from the middle of the deck
        GD.Print($"SELFTEST sorterangle {SorterRowLabel()}: edge crossed at x = {cross:0.000} (from {(crossed ? _snCrossX.Min() : double.NaN):0.000} to " +
            $"{(crossed ? _snCrossX.Max() : double.NaN):0.000}), exit at x = {exit:0.000}, the turn starts {turn + _snSorterLength / 2.0:0.000} m past the in end of the deck");
        double sideways = crossed ? _snCrossX.Max(x => Math.Abs(x - exit)) * Math.Sin(angle) : double.NaN;
        SorterAngleCheck($"{SorterRowLabel()}: the boxes cross the edge within {SorterExitReach * 100.0:0} cm of the exit, sideways to the belt (largest {sideways * 100.0:0.0} cm)",
            crossed && sideways < SorterExitReach);
        SorterAngleCheck($"{SorterRowLabel()}: the boxes run within 5 cm of the belt's centre line (largest {_snMaxOffAxis * 100.0:0.0} cm over {_snOffAxisSamples} samples)",
            _snOffAxisSamples >= 2 * SnapRowBoxes && _snMaxOffAxis < 0.05);
        _saIndex++;
        if (_saIndex < SorterCases.Length)
        {
            _saStep = 0;
            return;
        }

        _reported = true;
        GD.Print(_snPass ? "SELFTEST RESULT: PASS" : "SELFTEST RESULT: FAIL");
        GetTree().Quit(_snPass ? 0 : 1);
    }

    private void SorterAngleCheck(string what, bool ok)
    {
        GD.Print($"SELFTEST sorterangle {what}: {(ok ? "ok" : "FAILED")}");
        _snPass &= ok;
    }
}

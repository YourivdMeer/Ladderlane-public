using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace FactorySim.App;

/// <summary>
/// Self-test "bodyorder" (plan 71): the row of the 45° wheel sorter of <c>snap</c> (belt, sorter, a belt clicked to the left exit),
/// run five times, each after a different history: plain; one belt placed with the editor before the new scene; and one, two and
/// three bodies that are freed at the end of the frame. The history changes the order in which the physics engine solves the
/// contacts, and a box that straddles the belt and the diagonal deck turned 1 or 20 degrees (0.8 or 7.6 cm off the centre line).
/// The outcome must not depend on the history: every box stays within 5 cm of the centre line and the histories agree within 2 cm.
/// </summary>
public partial class SelfTest
{
    private static readonly string[] BodyOrderHistories =
    {
        "plain", "a belt placed before the new scene", "one body freed at the end of the frame",
        "two bodies freed at the end of the frame", "three bodies freed at the end of the frame",
    };

    private const double BodyOrderLimit = 0.05;
    private const double BodyOrderSpread = 0.02;

    private int _boHistory;
    private int _boStep;
    private readonly List<double> _boLargest = new();

    /// <summary>Physics side: the row of <c>snap</c> runs until three boxes are out.</summary>
    private void RunBodyOrderPhysics()
    {
        if (_boStep == 1 && _snPhase == 6)
        {
            RunSnapRowPhysics();
        }
    }

    /// <summary>Frame side: builds the next history, and reports after the last.</summary>
    private void RunBodyOrderFrame()
    {
        if (_boStep == 0)
        {
            PrepareBodyOrderHistory(_boHistory);
            BuildSnapRow(chain: false);
            _snPhase = 6;
            _boStep = 1;
            return;
        }

        if (_boStep != 1 || _snPhase != 7)
        {
            return;
        }

        bool measured = _snOffAxisSamples >= 2 * SnapRowBoxes;
        BodyOrderCheck($"{BodyOrderHistories[_boHistory]}: {_snOffAxisSamples} samples, largest {_snMaxOffAxis * 100.0:0.0} cm", measured);
        _boLargest.Add(measured ? _snMaxOffAxis : double.NaN);
        _boHistory++;
        if (_boHistory < BodyOrderHistories.Length)
        {
            _boStep = 0;
            return;
        }

        double high = _boLargest.Max();
        double low = _boLargest.Min();
        BodyOrderCheck($"every box within {BodyOrderLimit * 100.0:0} cm of the centre line (largest {high * 100.0:0.0} cm)", high < BodyOrderLimit);
        BodyOrderCheck($"the histories agree within {BodyOrderSpread * 100.0:0} cm ({low * 100.0:0.0} to {high * 100.0:0.0} cm)",
            high - low < BodyOrderSpread);
        _reported = true;
        GD.Print(_snPass ? "SELFTEST RESULT: PASS" : "SELFTEST RESULT: FAIL");
        GetTree().Quit(_snPass ? 0 : 1);
    }

    private void PrepareBodyOrderHistory(int history)
    {
        if (!_snHooked)
        {
            _snHooked = true;
            Main.View.ItemEmitted += (_, _) => _snEmitted++;
            Main.View.ItemRemoved += (_, _) => _snRemoved++;
        }

        Editor.SetDesignMode(true);
        if (history == 1)
        {
            // As the editor would: one more piece in the scene of the history before, then a new scene.
            Editor.Place("belt_conveyor_2m", 6.0f, -8.0f, 30.0f);
        }
        else if (history >= 2)
        {
            // Nothing to do with the editor: bodies that exist until the end of this frame, as the old pieces of a scene do.
            for (int i = 0; i < history - 1; i++)
            {
                var body = new RigidBody3D { Position = new Vector3(40.0f + i, 5.0f, 40.0f) };
                body.AddChild(new CollisionShape3D { Shape = new BoxShape3D() });
                AddChild(body);
                body.QueueFree();
            }
        }
    }

    private void BodyOrderCheck(string what, bool ok)
    {
        GD.Print($"SELFTEST bodyorder {what}: {(ok ? "ok" : "FAILED")}");
        _snPass &= ok;
    }
}

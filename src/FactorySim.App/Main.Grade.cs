using System;
using FactorySim.Core.Assignments;
using FactorySim.Core.Tags;
using Godot;

namespace FactorySim.App;

/// <summary>
/// Plan 84: what the run of an assignment needs from the simulation, for the grading run without a window (<see cref="GradeRunner"/>)
/// and for the tab of an assignment (plan 85), which runs the same way and judges with the same grader.
/// </summary>
/// <remarks>
/// The coupling is small: <see cref="NeverWatch"/> is set by whoever runs an assignment (<c>NeverWatch.For(assignment)</c>, or null for none), the simulation
/// shows it every tick that advanced, and it is cleared with the production figures (<see cref="ResetStats"/>, so with every reset and
/// every new scene). <see cref="CurrentOutcome"/> then gives what the grader takes, for a run in progress or a finished one.
/// </remarks>
public partial class Main
{
    /// <summary>
    /// The watch of the <c>never</c> goals of the assignment that is being run, or null. Set it before the run starts; it is shown every
    /// tick that advanced (after the outputs of the PLC were latched) and starts again from zero at every reset of the figures.
    /// </summary>
    public NeverWatch? NeverWatch { get; set; }

    /// <summary>Whether this bool tag is on in the tick that just ran: for an actuator what the parts act on, for a sensor what it showed. False for a tag that is not there.</summary>
    public bool IsTagOn(string tag)
    {
        TagDefinition? definition = _tags.Find(tag);
        if (definition is not { Kind: TagKind.Bool })
        {
            return false;
        }

        return definition.Direction == TagDirection.Actuator ? _tags.GetActuator(tag) : _tags.GetSensor(tag);
    }

    /// <summary>The code of the fault (<c>R001</c> and the like) when the built-in PLC went into FOUT, else null.</summary>
    public string? PlcFaultCode => _plcSession.Link is { } own && ReferenceEquals(_link, own) ? own.Program.Fault?.Code : null;

    /// <summary>What the run has come to so far, in the figures the grader takes: the production figures, the never goals and the fault of the PLC.</summary>
    public RunOutcome CurrentOutcome() => RunOutcome.From(_stats, NeverWatch, PlcFaultCode);

    /// <summary>
    /// Runs the engine <paramref name="speed"/> times faster than real time, each tick still 1/120 s of simulation time: the time scale and the
    /// tick rate go up together (see <see cref="ApplyTimeScale"/>). Not limited to the scales of the toolbar; for a run without a window.
    /// </summary>
    public void SetEngineSpeed(double speed)
    {
        Engine.TimeScale = speed;
        Engine.PhysicsTicksPerSecond = (int)Math.Round(_baseTicksPerSecond * speed);
        Engine.MaxPhysicsStepsPerFrame = speed > 1.0
            ? (int)Math.Ceiling(_baseMaxPhysicsSteps * speed)
            : _baseMaxPhysicsSteps;
    }

    /// <summary>Starts the grading run when the command line asks for it (<c>--grade</c>); a command line that cannot be used quits with exit code 1.</summary>
    private void StartGradeIfRequested()
    {
        string[] args = OS.GetCmdlineUserArgs();
        if (!GradeArguments.Requested(args))
        {
            return;
        }

        try
        {
            AddChild(new GradeRunner(this, GradeArguments.Parse(args)) { Name = "GradeRunner" });
        }
        catch (GradeArgumentException e)
        {
            GD.PrintErr(e.Text);
            GetTree().Quit(1);
        }
    }
}

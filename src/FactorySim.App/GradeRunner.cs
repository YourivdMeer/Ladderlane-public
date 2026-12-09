using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FactorySim.App.Parts;
using FactorySim.Core.Assignments;
using FactorySim.Core.Plc;
using FactorySim.Core.Scenes;
using Godot;

namespace FactorySim.App;

/// <summary>
/// Plan 84: grading without a window. <c>Ladderlane --headless -- --grade[=assignment] --submissions=folder --report=file.csv</c> loads the scene
/// of the assignment, takes every program (<c>.fsplc.json</c>) in the folder and runs it in every scenario to grade with, and writes one
/// row per program to the CSV. The exit code is 0 when the grading worked (also when students fail), 1 when it could not be done (no
/// assignment, no programs, the scene cannot run, the report cannot be written) and 2 when the assignment is not clear (more than one
/// next to the programs), so that a batch file can ask.
/// </summary>
/// <remarks>
/// <para>It runs the way the app runs a program of the built-in PLC (<see cref="Main.LoadAndStartPlc"/>, the same as <em>Laden en starten</em>),
/// in lockstep with the simulation: no second runner. Every run starts from nothing: the scene is read again from its text, the seeds
/// of the scenario are set, the scene is applied (new tags, new parts, the figures at zero), the program is read again, and
/// <em>Laden en starten</em> resets the simulation to time 0. The Start button is pressed from <see cref="AssignmentScenario.StartAt"/> for
/// <see cref="AssignmentScenario.StartPulse"/> seconds of simulation time, when the scenario asks for it.</para>
/// <para>The run ends in the physics tick in which the simulation time reaches the duration (the outcome is taken in that tick, before the
/// physics step, so it does not depend on how many ticks the engine runs per frame) or, earlier, when the PLC goes into FOUT.</para>
/// </remarks>
public partial class GradeRunner : Node
{
    private enum Phase
    {
        Start,
        Prepare,
        Running,
        Finish,
        Done,
    }

    /// <summary>Half a physics tick (1/120 s): a run of N seconds ends in tick N × 120 whatever the rounding of the sum of the ticks.</summary>
    private const double HalfTick = 0.5 / 120.0;

    private readonly Main _main;
    private readonly GradeArguments _arguments;
    private readonly List<SubmissionResult> _results = new();
    private readonly List<RunOutcome> _outcomes = new();

    private Phase _phase = Phase.Start;
    private Assignment _assignment = null!;
    private string _assignmentPath = string.Empty;
    private string _sceneText = string.Empty;
    private IReadOnlyList<GradeSubmission> _submissions = Array.Empty<GradeSubmission>();
    private IReadOnlyList<AssignmentScenario> _scenarios = Array.Empty<AssignmentScenario>();
    private string _programText = string.Empty;
    private int _submission;
    private int _scenario;
    private ulong _startedMs;
    private int _runs;
    private double _simulated;

    // The fingerprint of a run (--grade-trace): the same run gives the same hash, whatever the speed of the engine.
    private ulong _trace;
    private long _ticks;

    public GradeRunner(Main main, GradeArguments arguments)
    {
        _main = main;
        _arguments = arguments;
    }

    public override void _Process(double delta)
    {
        try
        {
            switch (_phase)
            {
                case Phase.Start:
                    StartRun();
                    break;
                case Phase.Prepare:
                    Prepare();
                    break;
                case Phase.Finish:
                    Finish();
                    break;
            }
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            Fail(1, e.ToString());
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_phase != Phase.Running)
        {
            return;
        }

        try
        {
            AfterTick();
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            Fail(1, e.ToString());
        }
    }

    /// <summary>Prints the problem and quits with this exit code.</summary>
    private void Fail(int exitCode, string message)
    {
        _phase = Phase.Done;
        GD.PrintErr(message);
        GetTree().Quit(exitCode);
    }

    private void StartRun()
    {
        _startedMs = Time.GetTicksMsec();
        _main.SetEngineSpeed(_arguments.Speed);

        string submissions = Path.GetFullPath(_arguments.Submissions);
        string? assignmentPath = _arguments.Assignment is null ? null : Path.GetFullPath(_arguments.Assignment);
        if (assignmentPath is null)
        {
            IReadOnlyList<string> found = AssignmentFinder.Find(submissions);
            if (found.Count == 0)
            {
                Fail(1, AssignmentTexts.Format(AssignmentTexts.RunNoAssignment, new object?[] { submissions }));
                return;
            }

            if (found.Count > 1)
            {
                // The names, one after the other: the batch file reads them to ask which one.
                Fail(2, AssignmentTexts.Format(AssignmentTexts.RunSeveralAssignments, new object?[] { string.Join(", ", found) }));
                return;
            }

            assignmentPath = found[0];
        }

        if (!File.Exists(assignmentPath))
        {
            Fail(1, AssignmentTexts.Format(AssignmentTexts.RunNoAssignment, new object?[] { assignmentPath }));
            return;
        }

        string? scenePath = AssignmentFile.FindScene(assignmentPath);
        if (scenePath is null)
        {
            Fail(1, AssignmentTexts.Format(AssignmentTexts.RunNoScene, new object?[] { AssignmentFile.SceneFor(assignmentPath) }));
            return;
        }

        try
        {
            _sceneText = File.ReadAllText(scenePath);
            Scene scene = Scene.FromJson(_sceneText);
            _assignment = AssignmentFile.Load(File.ReadAllText(assignmentPath), scene, _main.Catalog);
        }
        catch (SceneException e)
        {
            Fail(1, AssignmentTexts.Format(AssignmentTexts.RunSceneFails, new object?[] { e.Message }));
            return;
        }
        catch (AssignmentException e)
        {
            Fail(1, AssignmentTexts.Format(AssignmentTexts.RunAssignmentBroken, new object?[] { Path.GetFileName(assignmentPath), e.Message }));
            return;
        }

        _assignmentPath = assignmentPath;
        _submissions = Directory.Exists(submissions) ? GradeFiles.Submissions(submissions, assignmentPath) : Array.Empty<GradeSubmission>();
        if (_submissions.Count == 0)
        {
            Fail(1, AssignmentTexts.Format(AssignmentTexts.RunNoSubmissions, new object?[] { submissions }));
            return;
        }

        _scenarios = _assignment.ScenariosToGrade;
        _main.NeverWatch = NeverWatch.For(_assignment);
        _phase = Phase.Prepare;
    }

    /// <summary>Starts the next run: the scene and the program of the student from scratch, the PLC loaded and running, the simulation at 0.</summary>
    private void Prepare()
    {
        if (_submission >= _submissions.Count)
        {
            _phase = Phase.Finish;
            return;
        }

        GradeSubmission student = _submissions[_submission];
        AssignmentScenario scenario = _scenarios[_scenario];
        PlcProject project;
        if (_scenario == 0)
        {
            _outcomes.Clear();
            try
            {
                _programText = File.ReadAllText(student.Path);
                project = PlcProjectFile.FromJson(_programText);
            }
            catch (PlcProjectException e)
            {
                Record(SubmissionResult.Unreadable(student.Name, SubmissionChecks.UnreadableProblem(e)));
                return;
            }
            catch (IOException e)
            {
                Record(SubmissionResult.Unreadable(student.Name, AssignmentTexts.Format(AssignmentTexts.Unreadable, new object?[] { e.Message })));
                return;
            }
        }
        else
        {
            project = PlcProjectFile.FromJson(_programText);
        }

        // A new scene object every time: nothing of the run before is left in it, and the seeds are set on the copy of this run only.
        Scene scene = Scene.FromJson(_sceneText);
        ScenarioSeeds.Apply(scene, _main.Catalog, scenario.Seed);
        string? error = _main.ApplyScene(scene);
        if (error is not null)
        {
            Fail(1, AssignmentTexts.Format(AssignmentTexts.RunSceneFails, new object?[] { error }));
            return;
        }

        _main.InstallPlcProject(project);
        if (_scenario == 0)
        {
            // Before loading: Laden writes the I/O of the scene into the project, and what the student had in it is what the check is about.
            string? fit = SubmissionChecks.FitProblem(project.LoadedIo, _main.PlcIoVariables());
            if (fit is not null)
            {
                Record(SubmissionResult.DoesNotFit(student.Name, fit));
                return;
            }
        }

        PlcLoadResult loaded = _main.LoadAndStartPlc();
        if (!loaded.Loaded)
        {
            // The same program in the same scene compiles the same in every scenario, so this is the first one in practice.
            Record(SubmissionResult.DoesNotCompile(student.Name, SubmissionChecks.CompileProblem(loaded.Diagnostics)));
            return;
        }

        _trace = 14695981039346656037UL;
        _ticks = 0;
        _phase = Phase.Running;
    }

    /// <summary>Runs in the physics frame after the simulation's own tick: the Start button, the end of the run, the fault of the PLC.</summary>
    private void AfterTick()
    {
        AssignmentScenario scenario = _scenarios[_scenario];
        double time = _main.Sim.SimTime;
        _ticks++;
        if (_arguments.Trace)
        {
            Fingerprint();
        }

        bool pressed = scenario.Start && time >= AssignmentScenario.StartAt && time < AssignmentScenario.StartAt + AssignmentScenario.StartPulse;
        _main.StartOverride = pressed ? true : null;
        bool faulted = _main.PlcFaultCode is not null;
        if (!faulted && time < scenario.Duration - HalfTick)
        {
            return;
        }

        // The outcome is taken here, in the tick that ended the run; the simulation stops before the physics step of this tick.
        RunOutcome outcome = _main.CurrentOutcome();
        _main.StartOverride = null;
        _main.Sim.Pause();
        _outcomes.Add(outcome);
        _runs++;
        _simulated += time;
        if (_arguments.Trace)
        {
            GD.Print($"GRADE trace {_submissions[_submission].Name} / {scenario.Name ?? (_scenario + 1).ToString()}: ticks={_ticks} time={time:0.000} "
                + $"removed={outcome.Removed} fallen={outcome.Fallen} fault={outcome.PlcFault ?? "-"} hash={_trace:X16}");
        }

        _scenario++;
        if (_scenario >= _scenarios.Count)
        {
            Record(SubmissionResult.FromGrade(_submissions[_submission].Name, Grader.GradeAll(_assignment, _outcomes)));
            return;
        }

        _phase = Phase.Prepare;
    }

    /// <summary>The result of this student is known: say it, and go on to the next program.</summary>
    private void Record(SubmissionResult result)
    {
        _results.Add(result);
        string status = GradeCsv.StatusText(result);
        string line = result.Status == SubmissionStatus.Graded || result.Reason.Length == 0 ? status : $"{status} ({result.Reason})";
        GD.Print(AssignmentTexts.Format(AssignmentTexts.RunStudent, new object?[] { result.Name, line }));
        _submission++;
        _scenario = 0;
        _phase = Phase.Prepare;
    }

    private void Finish()
    {
        string report = Path.GetFullPath(_arguments.Report);
        try
        {
            GradeCsv.Save(report, GradeCsv.Write(_assignment, _results));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Fail(1, AssignmentTexts.Format(AssignmentTexts.RunReportFails, new object?[] { report, e.Message }));
            return;
        }

        if (_arguments.Trace)
        {
            double seconds = (Time.GetTicksMsec() - _startedMs) / 1000.0;
            GD.Print($"GRADE timing: {_runs} runs, {_simulated:0.0} s simulated in {seconds:0.0} s = {(seconds > 0.0 ? _simulated / seconds : 0.0):0.0} times real time");
        }

        GD.Print(AssignmentTexts.Format(AssignmentTexts.RunDone, new object?[] { _results.Count, _results.Count(result => result.Passed), report }));
        _phase = Phase.Done;
        GetTree().Quit(0);
    }

    // ------------------------------------------------------------ the fingerprint of a run

    /// <summary>
    /// Folds the state of this tick into the hash: the tick, the counts, and every 6th tick the places of the boxes in order of their spawn
    /// time, to 0.1 mm. Two runs that are the same tick by tick have the same hash; a run that drifted does not.
    /// </summary>
    private void Fingerprint()
    {
        Fold(_ticks);
        Fold(_main.Stats.RemovedCount);
        Fold(_main.Stats.FallenCount);
        if (_ticks % 6 != 0)
        {
            return;
        }

        foreach (Box box in GetTree().GetNodesInGroup(Box.Group).OfType<Box>()
            .Where(box => !box.IsQueuedForDeletion()).OrderBy(box => box.SpawnTime).ThenBy(box => box.GlobalPosition.X))
        {
            Fold((long)Math.Round(box.GlobalPosition.X * 10000.0));
            Fold((long)Math.Round(box.GlobalPosition.Y * 10000.0));
            Fold((long)Math.Round(box.GlobalPosition.Z * 10000.0));
        }
    }

    private void Fold(long value) => _trace = (_trace ^ (ulong)value) * 1099511628211UL;
}

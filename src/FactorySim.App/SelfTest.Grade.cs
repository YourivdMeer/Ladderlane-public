using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using FactorySim.Core.Assignments;
using FactorySim.Core.Settings;
using Godot;

namespace FactorySim.App;

/// <summary>
/// Self-test "grade" (plan 84): the command line <c>--grade</c> of the real app, as a teacher's batch file starts it. The test builds a lesson
/// folder in a temporary folder (the MVP scene as the scene of the test assignment, six programs and a copy of the good one), starts
/// the app itself as separate processes without a window and judges what they leave: the exit codes, the report, and the user folder.
/// <list type="bullet">
/// <item>Three runs on the same programs (one finds the assignment by itself, two are told which): the report is the same, byte for byte.</item>
/// <item>The six programs get what their names say: <c>goed</c> passes, <c>alles-duwen</c> fails a <em>wrong</em> goal with its reason, <c>niets</c>
/// a <em>removed</em> goal, <c>vergrendeling</c> the <em>never</em> goal, <c>past-niet</c> does not fit the scene, <c>fout</c> does not compile.</item>
/// <item>The copy of the good program gets the same row under another name.</item>
/// <item>A folder without programs, an assignment that is not there and a folder with two assignments are refused with exit code 1, 1 and 2.</item>
/// <item>The processes run with an APPDATA of their own that holds an old user folder and none of the new one: after the runs the files in
/// it are the same (a grading run copies nothing from the old folder, saves no settings and leaves no autosave).</item>
/// </list>
/// The processes get no flag for the speed: a grading run goes at its default speed (<see cref="GradeArguments.DefaultSpeed"/>), the same as the batch file.
/// </summary>
public partial class SelfTest
{
    private const string GradeTimeoutVariable = "FS_GRADE_TEST_TIMEOUT";
    private const double GradeDefaultTimeout = 300.0;

    private sealed class GradeJob
    {
        public required string Name { get; init; }

        public required string[] UserArguments { get; init; }

        public required string Report { get; init; }

        public required int ExpectedExit { get; init; }

        public int Pid { get; set; } = -1;

        public int ExitCode { get; set; } = -1;

        public bool Done { get; set; }

        public bool TimedOut { get; set; }

        public ulong StartedMs { get; set; }

        public ulong FinishedMs { get; set; }

        public string Log => Path.ChangeExtension(Report, ".log");
    }

    private int _gradePhase;
    private string _gradeRoot = string.Empty;
    private string _gradeAppData = string.Empty;
    private string _gradeBefore = string.Empty;
    private ulong _gradeStartedMs;
    private double _gradeTimeout = GradeDefaultTimeout;
    private readonly List<GradeJob> _gradeJobs = new();

    /// <summary>Frame side: builds the lesson folder and starts the processes, then waits for them and judges.</summary>
    private void RunGradeFrame()
    {
        if (_gradePhase == 0)
        {
            _gradePhase = StartGrade() ? 1 : 3;
        }

        if (_gradePhase == 1)
        {
            foreach (GradeJob job in _gradeJobs.Where(job => !job.Done))
            {
                PollGradeJob(job);
            }

            if (_gradeJobs.All(job => job.Done))
            {
                _gradePhase = 2;
            }
        }

        if (_gradePhase == 2)
        {
            JudgeGrade();
            _gradePhase = 3;
        }

        if (_gradePhase == 3 && !_reported)
        {
            _reported = true;
            GD.Print($"SELFTEST grade wall time {(Time.GetTicksMsec() - _gradeStartedMs) / 1000.0:0.0} s");
            GD.Print(_sortersOk ? "SELFTEST RESULT: PASS" : "SELFTEST RESULT: FAIL");
            if (_sortersOk && _gradeRoot.Length > 0 && Directory.Exists(_gradeRoot))
            {
                Directory.Delete(_gradeRoot, recursive: true);
            }

            GetTree().Quit(_sortersOk ? 0 : 1);
        }
    }

    private bool StartGrade()
    {
        _gradeStartedMs = Time.GetTicksMsec();
        string timeout = OS.GetEnvironment(GradeTimeoutVariable);
        if (double.TryParse(timeout, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double seconds) && seconds > 0.0)
        {
            _gradeTimeout = seconds;
        }

        // The test data are in the repository (testdata/grade), two folders above the Godot project.
        string project = ProjectSettings.GlobalizePath("res://");
        string source = Path.GetFullPath(Path.Combine(project, "..", "..", "testdata", "grade"));
        string scene = Path.Combine(project, "scenes", "mvp_sorting.fsscene.json");
        if (!File.Exists(Path.Combine(source, "sorteren.fsassignment.json")) || !File.Exists(scene))
        {
            SortersCheck($"test data found in {source}", false);
            return false;
        }

        _gradeRoot = Path.Combine(Path.GetTempPath(), "factorysim_grade_test");
        if (Directory.Exists(_gradeRoot))
        {
            Directory.Delete(_gradeRoot, recursive: true);
        }

        string lesson = Path.Combine(_gradeRoot, "les");
        string submissions = Path.Combine(lesson, "inleveren");
        Directory.CreateDirectory(submissions);
        File.Copy(Path.Combine(source, "sorteren.fsassignment.json"), Path.Combine(lesson, "sorteren.fsassignment.json"));
        File.Copy(scene, Path.Combine(lesson, "sorteren.fsscene.json"));
        foreach (string program in Directory.GetFiles(Path.Combine(source, "inleveren"), "*.fsplc.json"))
        {
            File.Copy(program, Path.Combine(submissions, Path.GetFileName(program)));
        }

        File.Copy(Path.Combine(source, "inleveren", "goed.fsplc.json"), Path.Combine(submissions, "zz-goed-kopie.fsplc.json"));
        Directory.CreateDirectory(Path.Combine(lesson, "leeg"));

        string two = Path.Combine(_gradeRoot, "twee");
        Directory.CreateDirectory(Path.Combine(two, "inleveren"));
        File.Copy(Path.Combine(source, "sorteren.fsassignment.json"), Path.Combine(two, "a.fsassignment.json"));
        File.Copy(Path.Combine(source, "sorteren.fsassignment.json"), Path.Combine(two, "b.fsassignment.json"));
        File.Copy(Path.Combine(source, "inleveren", "goed.fsplc.json"), Path.Combine(two, "inleveren", "goed.fsplc.json"));

        // The user folder of the processes: the old one is there (a normal start would copy it), the new one is not.
        _gradeAppData = Path.Combine(_gradeRoot, "appdata");
        string oldFolder = UserDataMigration.OldFolder(_gradeAppData);
        Directory.CreateDirectory(Path.Combine(oldFolder, "scenes"));
        File.WriteAllText(Path.Combine(oldFolder, "settings.cfg"), "[app]\nlanguage=\"en\"\n");
        File.WriteAllText(Path.Combine(oldFolder, "scenes", "oud.fsscene.json"), "{}");
        _gradeBefore = GradeSnapshot(_gradeAppData);

        string assignment = Path.Combine(lesson, "sorteren.fsassignment.json");
        _gradeJobs.Add(Job("automatisch", 0, "--grade", $"--submissions={submissions}"));
        _gradeJobs.Add(Job("expliciet", 0, $"--grade={assignment}", $"--submissions={submissions}"));
        _gradeJobs.Add(Job("nogmaals", 0, $"--grade={assignment}", $"--submissions={submissions}"));
        _gradeJobs.Add(Job("geen-programmas", 1, "--grade", $"--submissions={Path.Combine(lesson, "leeg")}"));
        _gradeJobs.Add(Job("geen-opdracht", 1, $"--grade={Path.Combine(lesson, "bestaat-niet.fsassignment.json")}", $"--submissions={submissions}"));
        _gradeJobs.Add(Job("twee-opdrachten", 2, "--grade", $"--submissions={Path.Combine(two, "inleveren")}"));

        string? before = OS.GetEnvironment("APPDATA");
        OS.SetEnvironment("APPDATA", _gradeAppData);
        try
        {
            foreach (GradeJob job in _gradeJobs)
            {
                var arguments = new List<string> { "--headless", "--path", project.TrimEnd('/', '\\'), "--log-file", job.Log };
                arguments.Add("--");
                arguments.AddRange(job.UserArguments);
                arguments.Add($"--report={job.Report}");
                job.StartedMs = Time.GetTicksMsec();
                job.Pid = OS.CreateProcess(OS.GetExecutablePath(), arguments.ToArray());
                GD.Print($"SELFTEST grade start {job.Name}: pid {job.Pid}");
            }
        }
        finally
        {
            OS.SetEnvironment("APPDATA", before);
        }

        bool started = _gradeJobs.All(job => job.Pid > 0);
        SortersCheck("the grading processes could be started", started);
        return started;

        GradeJob Job(string name, int expectedExit, params string[] arguments) => new()
        {
            Name = name,
            UserArguments = arguments,
            Report = Path.Combine(lesson, $"rapport-{name}.csv"),
            ExpectedExit = expectedExit,
        };
    }

    private void PollGradeJob(GradeJob job)
    {
        if (OS.IsProcessRunning(job.Pid))
        {
            if ((Time.GetTicksMsec() - job.StartedMs) / 1000.0 > _gradeTimeout)
            {
                OS.Kill(job.Pid);
                job.TimedOut = true;
                job.Done = true;
                job.FinishedMs = Time.GetTicksMsec();
            }

            return;
        }

        job.ExitCode = OS.GetProcessExitCode(job.Pid);
        job.Done = true;
        job.FinishedMs = Time.GetTicksMsec();
    }

    private void JudgeGrade()
    {
        foreach (GradeJob job in _gradeJobs)
        {
            string how = job.TimedOut ? $"no end within {_gradeTimeout:0} s (killed)" : $"exit code {job.ExitCode}";
            GD.Print($"SELFTEST grade {job.Name}: {how} after {(job.FinishedMs - job.StartedMs) / 1000.0:0.0} s");
            SortersCheck($"run {job.Name} ends with exit code {job.ExpectedExit}", !job.TimedOut && job.ExitCode == job.ExpectedExit);
            if (_mode == "grade" && (job.TimedOut || job.ExitCode != job.ExpectedExit) && File.Exists(job.Log))
            {
                GD.Print($"SELFTEST grade log of {job.Name} (last lines):");
                foreach (string line in File.ReadAllLines(job.Log).TakeLast(12))
                {
                    GD.Print("    " + line);
                }
            }
        }

        GradeJob first = _gradeJobs[0];
        byte[] bytes = File.Exists(first.Report) ? File.ReadAllBytes(first.Report) : Array.Empty<byte>();
        SortersCheck("the report starts with a byte order mark and ends with a line break",
            bytes.Length > 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF && bytes[^1] == (byte)'\n');
        bool same = true;
        foreach (GradeJob job in _gradeJobs.Take(3))
        {
            same &= File.Exists(job.Report) && File.ReadAllBytes(job.Report).AsSpan().SequenceEqual(bytes);
        }

        SortersCheck("the report of three runs is the same, byte for byte", same && bytes.Length > 0);
        foreach (GradeJob job in _gradeJobs.Skip(3))
        {
            SortersCheck($"run {job.Name} writes no report", !File.Exists(job.Report));
        }

        if (bytes.Length > 0)
        {
            JudgeGradeRows(GradeCsv.Read(new UTF8Encoding(false).GetString(bytes, 3, bytes.Length - 3)));
        }

        string after = GradeSnapshot(_gradeAppData);
        SortersCheck("the user folder is as it was: no copy of the old folder, no settings, no autosave", after == _gradeBefore);
        if (after != _gradeBefore)
        {
            GD.Print($"SELFTEST grade user folder before:\n{_gradeBefore}\nafter:\n{after}");
        }
    }

    private void JudgeGradeRows(List<List<string>> rows)
    {
        List<string> header = rows[0];
        int result = header.IndexOf("Uitslag");
        int reasonColumn = header.Count - 1;
        List<string> goals = header.Skip(2).Take(header.Count - 4).ToList();
        GD.Print($"SELFTEST grade columns: {string.Join(" | ", header)}");
        foreach (List<string> row in rows.Skip(1))
        {
            GD.Print($"SELFTEST grade row: {string.Join(" | ", row)}");
        }

        SortersCheck("the rows are sorted by name and there is one per program",
            rows.Skip(1).Select(row => row[0]).SequenceEqual(new[] { "alles-duwen", "fout", "goed", "niets", "past-niet", "vergrendeling", "zz-goed-kopie" }));

        List<string>? Row(string name) => rows.Skip(1).FirstOrDefault(row => row[0] == name);

        // The goals that failed, by id; empty when the program was not run.
        string Failed(List<string> row) => string.Join(",", goals.Where((goal, i) => row[2 + i] == GradeCsv.Cross));
        bool Ticks(List<string> row) => goals.Select((_, i) => row[2 + i]).All(cell => cell == GradeCsv.Tick);

        List<string>? good = Row("goed");
        SortersCheck("goed: geslaagd, every goal ticked, no reason", good is not null && good[result] == "Geslaagd" && Ticks(good) && good[reasonColumn].Length == 0);

        List<string>? copy = Row("zz-goed-kopie");
        SortersCheck("a copy of the good program gets the same row under another name", good is not null && copy is not null && copy.Skip(1).SequenceEqual(good.Skip(1)));

        List<string>? pushes = Row("alles-duwen");
        SortersCheck("alles-duwen: a wrong goal fails and the reason names it",
            pushes is not null && pushes[result] == "Niet geslaagd" && Failed(pushes).Contains("no-low-in-lane") && pushes[reasonColumn].Contains("no-low-in-lane"));

        List<string>? nothing = Row("niets");
        SortersCheck("niets: the removed goals fail, nothing else",
            nothing is not null && nothing[result] == "Niet geslaagd" && Failed(nothing) == "low-at-end,high-in-lane");

        List<string>? interlock = Row("vergrendeling");
        SortersCheck("vergrendeling: the never goal fails and the reason says when",
            interlock is not null && interlock[result] == "Niet geslaagd" && Failed(interlock).Contains("interlock") && interlock[reasonColumn].Contains("interlock"));

        List<string>? mismatch = Row("past-niet");
        SortersCheck("past-niet: past niet, no goals, the reason names the old and the new name",
            mismatch is not null && mismatch[result] == "Past niet" && Failed(mismatch).Length == 0 && !Ticks(mismatch)
            && mismatch[reasonColumn].Contains("IO.iGo") && mismatch[reasonColumn].Contains("IO.iStart"));

        List<string>? broken = Row("fout");
        SortersCheck("fout: compileert niet, no goals, the reason has the place",
            broken is not null && broken[result] == "Compileert niet" && Failed(broken).Length == 0 && broken[reasonColumn].StartsWith("PLC_PRG, regel ", StringComparison.Ordinal));
    }

    /// <summary>The files below the user folder with their size and hash, without the log files of the engine.</summary>
    private static string GradeSnapshot(string appData)
    {
        if (!Directory.Exists(appData))
        {
            return string.Empty;
        }

        var lines = new List<string>();
        foreach (string file in Directory.GetFiles(appData, "*", SearchOption.AllDirectories))
        {
            string relative = Path.GetRelativePath(appData, file).Replace('\\', '/');
            if (relative.StartsWith("Ladderlane/logs/", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            byte[] hash = SHA256.HashData(File.ReadAllBytes(file));
            lines.Add($"{relative}|{new FileInfo(file).Length}|{Convert.ToHexString(hash)[..12]}");
        }

        lines.Sort(StringComparer.Ordinal);
        return string.Join("\n", lines);
    }
}

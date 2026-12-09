using FactorySim.Core.Iec;
using FactorySim.Core.Plc;
using FactorySim.Core.Plc.TestPlc;
using FactorySim.Core.Scenes;
using Xunit;

namespace FactorySim.Core.Tests.Iec;

/// <summary>
/// Plan 79: the test PLC (<see cref="SorterProgram"/>, the scan of <c>tools/fake_plc/fake_plc.py</c>) and the acceptance program <c>codesys/acceptatie/PLC_PRG.st</c> in the
/// built-in PLC are the same sorter: the same outputs and the same state in every scan, with the 3 s watchdog and a pause. The program is read from the disk, as it is.
/// </summary>
public class SorterEquivalenceTests
{
    private const int Start = 0, Stop = 1, AtPusher = 2, HighBox = 3, Back = 4, Front = 5, Sim = 6;

    private static readonly string[] InputNames = { "iStart", "iStop", "iAtPusher", "iHighBox", "iPusherBack", "iPusherFront", "iSimRunning" };

    private static readonly string[] OutputNames = { "oConveyor", "oPusher", "oEmitter", "oRunLamp" };

    private static string RepoFile(string relative)
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "FactorySim.sln")))
        {
            directory = directory.Parent;
        }

        Assert.NotNull(directory);
        return Path.Combine(directory!.FullName, relative.Replace('/', Path.DirectorySeparatorChar));
    }

    private static bool[] In(bool start = false, bool stop = false, bool atPusher = false, bool highBox = false, bool back = false, bool front = false, bool sim = true) =>
        new[] { start, stop, atPusher, highBox, back, front, sim };

    /// <summary>The two programs side by side. Every scan is one tick of 1/120 s and goes to both; the outputs and the state are compared after it.</summary>
    private sealed class Pair
    {
        private readonly SorterProgram _sorter = new();
        private readonly PlcProgram _plc;
        private bool _wasFault;

        public Pair()
        {
            var catalog = AssetCatalog.FromJson(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "catalog.json")));
            Scene scene = Scene.FromJson(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "mvp_sorting.fsscene.json")));
            IReadOnlyList<IoVariable> variables = IoVariables.Build(IoList.Build(scene, catalog, SceneTags.Build(scene, catalog)));
            IReadOnlyList<ExternalSymbol> symbols = IoVariables.ToSymbols(variables, new List<IecDiagnostic>());

            StFileContent content = StFile.Import(File.ReadAllText(RepoFile("codesys/acceptatie/PLC_PRG.st")));
            var project = new PlcProject();
            project.Main.Declaration = content.Declaration;
            project.Main.Body = content.Body;
            PlcCompileResult result = PlcCheck.Compile(project, symbols);
            Assert.True(result.Program is not null, string.Join("; ", result.Diagnostics.Select(d => d.Code + " " + d.Text)));
            Assert.DoesNotContain(result.Diagnostics, d => d.Severity == IecSeverity.Error);
            _plc = result.Program!;
        }

        public int Scans { get; private set; }

        public int Trips { get; private set; }

        public int Clears { get; private set; }

        public int Sorted => _sorter.SortedCount;

        public bool Fault => _sorter.Fault;

        public int Step => _sorter.Step;

        /// <summary>One scan with these inputs; the two programs must say the same.</summary>
        public void Scan(bool[] inputs)
        {
            Scans++;
            for (int i = 0; i < InputNames.Length; i++)
            {
                _plc.Set("IO." + InputNames[i], inputs[i]);
            }

            bool[] expected = _sorter.Scan(inputs, Scans / (double)PlcClock.TicksPerSecond);
            ScanResult result = _plc.Scan();
            Assert.True(result.Completed, result.Error?.Text);

            string where = "scan " + Scans + ", inputs " + string.Join("", inputs.Select(b => b ? '1' : '0'));
            for (int i = 0; i < OutputNames.Length; i++)
            {
                Assert.True(expected[i] == (bool)_plc.Get("IO." + OutputNames[i])!, OutputNames[i] + " differs at " + where);
            }

            Assert.True(_sorter.Run == (bool)_plc.Get("bRun")!, "bRun differs at " + where);
            Assert.True(_sorter.Fault == (bool)_plc.Get("bFault")!, "bFault differs at " + where);
            Assert.True(_sorter.Step == Convert.ToInt64(_plc.Get("nStep")), "nStep differs at " + where);
            Assert.True(_sorter.SortedCount == Convert.ToInt64(_plc.Get("nSorted")), "nSorted differs at " + where);

            if (_sorter.Fault && !_wasFault)
            {
                Trips++;
            }
            else if (!_sorter.Fault && _wasFault)
            {
                Clears++;
            }

            _wasFault = _sorter.Fault;
        }

        public void Hold(bool[] inputs, int scans)
        {
            for (int i = 0; i < scans; i++)
            {
                Scan(inputs);
            }
        }
    }

    [Fact]
    public void The_acceptance_program_is_read_from_the_disk_and_has_the_variables_this_test_compares()
    {
        var pair = new Pair();
        pair.Scan(In());
        Assert.Equal(1, pair.Scans);
    }

    [Fact]
    public void A_high_box_is_pushed_aside_and_a_low_box_drives_on_the_same_in_both()
    {
        var pair = new Pair();
        pair.Hold(In(start: true, back: true), 2);
        pair.Hold(In(back: true), 5);
        pair.Hold(In(back: true, atPusher: true), 5);                       // a low box
        Assert.Equal(0, pair.Step);
        pair.Hold(In(back: true, atPusher: true, highBox: true), 1);        // a high box: push
        Assert.Equal(10, pair.Step);
        pair.Hold(In(atPusher: true, highBox: true), 30);
        pair.Hold(In(front: true, atPusher: true, highBox: true), 5);
        Assert.Equal(20, pair.Step);
        pair.Hold(In(back: true), 5);
        Assert.Equal(0, pair.Step);
        Assert.Equal(1, pair.Sorted);
        Assert.False(pair.Fault);
    }

    [Fact]
    public void The_watchdog_trips_in_the_same_scan_in_both_after_exactly_three_seconds_of_ticks()
    {
        var pair = new Pair();
        pair.Hold(In(start: true, back: true), 3);
        pair.Hold(In(back: true, atPusher: true, highBox: true), 1);
        int pushStart = pair.Scans;
        Assert.Equal(10, pair.Step);

        int trip = 0;
        for (int i = 0; i < 400; i++)
        {
            pair.Scan(In(atPusher: true, highBox: true));                   // the pusher never reaches its end position
            if (trip == 0 && pair.Fault)
            {
                trip = pair.Scans;
            }
        }

        Assert.Equal(1, pair.Trips);
        Assert.Equal(pushStart + 3 * PlcClock.TicksPerSecond, trip);        // the scan that starts the push, and 360 ticks later it trips
        Assert.Equal(0, pair.Step);
    }

    [Fact]
    public void A_fault_is_cleared_by_Start_with_Stop_released_in_both()
    {
        var pair = new Pair();
        pair.Hold(In(start: true, back: true), 3);
        pair.Hold(In(back: true, atPusher: true, highBox: true), 1);
        pair.Hold(In(atPusher: true, highBox: true), 400);
        Assert.True(pair.Fault);
        pair.Hold(In(start: true, stop: true, back: true), 3);              // Stop held: the fault stays
        Assert.True(pair.Fault);
        pair.Hold(In(start: true, back: true), 3);
        Assert.False(pair.Fault);
        Assert.Equal(1, pair.Clears);
    }

    [Fact]
    public void A_pause_does_not_trip_the_watchdog_and_the_time_starts_again_afterwards_in_both()
    {
        var pair = new Pair();
        pair.Hold(In(start: true, back: true), 3);
        pair.Hold(In(back: true, atPusher: true, highBox: true), 1);
        pair.Hold(In(atPusher: true, highBox: true), 200);
        Assert.False(pair.Fault);

        pair.Hold(In(atPusher: true, highBox: true, sim: false), 720);      // six seconds of ticks with the simulation not running
        Assert.False(pair.Fault);
        Assert.Equal(10, pair.Step);

        int resume = pair.Scans;
        int trip = 0;
        for (int i = 0; i < 400; i++)
        {
            pair.Scan(In(atPusher: true, highBox: true));
            if (trip == 0 && pair.Fault)
            {
                trip = pair.Scans;
            }
        }

        Assert.Equal(resume + 1 + 3 * PlcClock.TicksPerSecond, trip);      // the first scan after the pause starts the time again
    }

    [Fact]
    public void Stop_wins_over_Start_and_a_stopped_line_does_not_start_a_push_in_both()
    {
        var pair = new Pair();
        pair.Hold(In(start: true, stop: true, back: true), 3);
        pair.Hold(In(back: true, atPusher: true, highBox: true), 5);
        Assert.Equal(0, pair.Step);
        pair.Hold(In(start: true, back: true), 2);
        pair.Hold(In(stop: true, back: true), 2);
        pair.Hold(In(back: true, atPusher: true, highBox: true), 5);
        Assert.Equal(0, pair.Step);
    }

    [Fact]
    public void A_long_random_run_gives_the_same_outputs_and_state_in_every_scan()
    {
        // inputs that keep their value for a while: (chance to go TRUE, chance to go FALSE) per scan
        double[][] chance =
        {
            new[] { 0.01, 0.05 },      // Start
            new[] { 0.002, 0.1 },      // Stop
            new[] { 0.03, 0.03 },      // At pusher
            new[] { 0.05, 0.02 },      // High box
            new[] { 0.05, 0.02 },      // Pusher back
            new[] { 0.003, 0.03 },     // Pusher front
            new[] { 0.05, 0.002 },     // Sim running
        };
        var random = new Random(79);
        var pair = new Pair();
        bool[] state = In(sim: false);
        for (int scan = 0; scan < 200_000; scan++)
        {
            for (int i = 0; i < state.Length; i++)
            {
                if (random.NextDouble() < chance[i][state[i] ? 1 : 0])
                {
                    state[i] = !state[i];
                }
            }

            pair.Scan((bool[])state.Clone());
        }

        // the stream must have reached the interesting places, or it proves nothing
        Assert.True(pair.Sorted >= 50, "sorted: " + pair.Sorted);
        Assert.True(pair.Trips >= 5, "watchdog trips: " + pair.Trips);
        Assert.True(pair.Clears >= 3, "faults cleared: " + pair.Clears);
    }
}

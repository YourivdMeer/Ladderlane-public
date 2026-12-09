using FactorySim.Core.Iec;
using FactorySim.Core.Plc;
using FactorySim.Core.Scenes;
using FactorySim.Core.Tags;

namespace FactorySim.Core.Tests.Iec;

/// <summary>
/// Plan 79: a timer in lockstep with the simulation. The clock of the PLC is the number of ticks that were scanned, so a pause (no tick, so no scan) stops every timer
/// and a reset of the scene starts them again from zero.
/// </summary>
public class StandardBlockLockstepTests
{
    private sealed class Rig
    {
        public required TagStore Store { get; init; }
        public required EmbeddedPlcLink Link { get; init; }
        public required PlcProgram Program { get; init; }

        public bool Tick(bool start, bool ticked = true)
        {
            Store.SetSensor("Start", start);
            TickOrder.EndTick(Store, Link, ticked);
            return Store.GetActuator("Lamp");
        }
    }

    private static Rig Build()
    {
        var entries = new[]
        {
            new TagMapEntry("Start", TagDirection.Sensor, ModbusArea.Coil, 0, Variable: "IO.iStart"),
            new TagMapEntry("Lamp", TagDirection.Actuator, ModbusArea.DiscreteInput, 0, Variable: "IO.oLamp"),
        };
        var store = new TagStore(entries.Select(e => e.ToDefinition()));
        IReadOnlyList<IoPoint> points = entries.Select(e => new IoPoint(e, null, IoList.SimulatorPart, e.Name, null)).ToArray();
        IReadOnlyList<IoVariable> variables = IoVariables.Build(points);
        StParseResult<StUnit> parsed = StParser.ParseUnit("PROGRAM P\nVAR tonPush : TON; END_VAR\ntonPush(IN := IO.iStart, PT := T#3S);\nIO.oLamp := tonPush.Q;\nEND_PROGRAM");
        Assert.Empty(parsed.Diagnostics);
        BindResult bound = IecBinder.Bind(parsed.Value, IoVariables.ToSymbols(variables, new List<IecDiagnostic>()));
        Assert.Empty(bound.Diagnostics);
        PlcProgram program = PlcProgram.From(bound);
        var link = new EmbeddedPlcLink(program, new IoProcessImage(store, variables, program.Slots));
        link.Start();
        return new Rig { Store = store, Link = link, Program = program };
    }

    [Fact]
    public void A_timer_of_three_seconds_is_over_after_360_ticks_of_the_simulation()
    {
        Rig rig = Build();
        for (int i = 0; i < 360; i++)
        {
            Assert.False(rig.Tick(true), "tick " + (i + 1));
        }

        Assert.True(rig.Tick(true));                    // the 361st scan: the rise and then 360 ticks
        Assert.Equal(3000L, rig.Program.Number("tonPush.ET"));
    }

    [Fact]
    public void A_pause_stops_the_timer_without_a_fault()
    {
        Rig rig = Build();
        for (int i = 0; i < 100; i++)
        {
            rig.Tick(true);
        }

        long before = rig.Program.Number("tonPush.ET");
        Assert.Equal(825L, before);                     // 99 ticks

        // two seconds of real time with the simulation paused: the app does not tick, so nothing is scanned
        for (int i = 0; i < 600; i++)
        {
            Assert.False(rig.Tick(true, ticked: false));
        }

        Assert.Equal(before, rig.Program.Number("tonPush.ET"));
        Assert.Equal(100, rig.Program.Scans);
        Assert.Null(rig.Program.Fault);

        for (int i = 0; i < 260; i++)
        {
            Assert.False(rig.Tick(true), "260 more ticks after the pause: tick " + (i + 1));
        }

        Assert.True(rig.Tick(true));                    // 360 ticks of simulation time in all
    }

    [Fact]
    public void A_reset_of_the_scene_starts_a_running_timer_again_from_zero()
    {
        Rig rig = Build();
        for (int i = 0; i < 200; i++)
        {
            rig.Tick(true);
        }

        Assert.True(rig.Program.Number("tonPush.ET") > 1000);
        rig.Link.ColdStart();
        Assert.Equal(0L, rig.Program.Number("tonPush.ET"));
        Assert.False(rig.Program.Bool("tonPush.Q"));
        for (int i = 0; i < 360; i++)
        {
            Assert.False(rig.Tick(true), "tick " + (i + 1));
        }

        Assert.True(rig.Tick(true));
    }
}

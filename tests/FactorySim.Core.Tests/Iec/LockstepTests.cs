using FactorySim.Core.Iec;
using FactorySim.Core.Plc;
using FactorySim.Core.Scenes;
using FactorySim.Core.Tags;
using Xunit;

namespace FactorySim.Core.Tests.Iec;

/// <summary>Plan 59: the built-in PLC as a link that the simulation scans, once per tick, in lockstep.</summary>
public class LockstepTests
{
    private sealed class Rig
    {
        public required TagStore Store { get; init; }
        public required EmbeddedPlcLink Link { get; init; }
        public required PlcProgram Program { get; init; }

        /// <summary>One tick as the app plays it: write the sensor, end the tick, read the actuator in the same tick.</summary>
        public (bool Lamp, int Speed) Tick(bool start, int level, bool ticked = true)
        {
            Store.SetSensor("Start", start);
            Store.SetSensorNumber("Level", level);
            TickOrder.EndTick(Store, Link, ticked);
            return (Store.GetActuator("Lamp"), Store.GetActuatorNumber("Speed"));
        }
    }

    private static Rig Build(string body, bool started = true)
    {
        var entries = new[]
        {
            new TagMapEntry("Start", TagDirection.Sensor, ModbusArea.Coil, 0, Variable: "IO.iStart"),
            new TagMapEntry("Level", TagDirection.Sensor, ModbusArea.HoldingRegister, 0, Variable: "IO.iLevel", Kind: TagKind.Int),
            new TagMapEntry("Lamp", TagDirection.Actuator, ModbusArea.DiscreteInput, 0, Variable: "IO.oLamp"),
            new TagMapEntry("Speed", TagDirection.Actuator, ModbusArea.InputRegister, 0, Variable: "IO.oSpeed", Kind: TagKind.Int, Min: 0, Max: 100),
        };
        var store = new TagStore(entries.Select(e => e.ToDefinition()));
        IReadOnlyList<IoPoint> points = entries.Select(e => new IoPoint(e, null, IoList.SimulatorPart, e.Name, null)).ToArray();
        IReadOnlyList<IoVariable> variables = IoVariables.Build(points);
        StParseResult<StUnit> parsed = StParser.ParseUnit("PROGRAM P\nVAR\n  nCount : INT;\nEND_VAR\n" + body + "\nEND_PROGRAM");
        Assert.Empty(parsed.Diagnostics);
        BindResult bound = IecBinder.Bind(parsed.Value, IoVariables.ToSymbols(variables, new List<IecDiagnostic>()));
        PlcProgram program = PlcProgram.From(bound);
        var link = new EmbeddedPlcLink(program, new IoProcessImage(store, variables, program.Slots));
        if (started)
        {
            link.Start();
        }

        return new Rig { Store = store, Link = link, Program = program };
    }

    [Fact]
    public void An_edge_of_a_sensor_in_tick_n_gives_the_actuator_in_tick_n()
    {
        Rig rig = Build("IO.oLamp := IO.iStart;");

        Assert.False(rig.Tick(false, 0).Lamp);
        Assert.True(rig.Tick(true, 0).Lamp);    // same tick, not one later
        Assert.False(rig.Tick(false, 0).Lamp);
    }

    [Fact]
    public void Nothing_is_scanned_when_simulation_time_did_not_move()
    {
        Rig rig = Build("IO.oLamp := IO.iStart;");

        Assert.False(rig.Tick(true, 0, ticked: false).Lamp);
        Assert.Equal(0, rig.Link.Statistics.Exchanges);
        Assert.Equal(0, rig.Program.Scans);

        Assert.True(rig.Tick(true, 0, ticked: true).Lamp);   // one step is exactly one scan
        Assert.Equal(1, rig.Link.Statistics.Exchanges);
    }

    [Fact]
    public void A_link_that_was_not_started_does_not_scan()
    {
        Rig rig = Build("IO.oLamp := IO.iStart;", started: false);

        Assert.False(rig.Tick(true, 0).Lamp);
        Assert.Equal(0, rig.Program.Scans);
    }

    [Fact]
    public void A_scene_reset_is_a_cold_start_and_the_plc_stays_in_run()
    {
        Rig rig = Build("nCount := nCount + 1;\nIO.oSpeed := nCount;");
        for (int i = 0; i < 5; i++)
        {
            rig.Tick(false, 0);
        }

        Assert.Equal(5, rig.Store.GetActuatorNumber("Speed"));
        Assert.Equal(5, rig.Program.Clock.Ticks);

        rig.Store.ResetValues();
        rig.Link.ColdStart();

        Assert.Equal(LinkStatus.Connected, rig.Link.Status);
        Assert.Equal(0, rig.Program.Clock.Ticks);
        Assert.Equal(1, rig.Tick(false, 0).Speed);
    }

    [Fact]
    public void An_int_output_outside_its_range_is_clipped_and_reported_but_is_not_an_error()
    {
        Rig rig = Build("IO.oSpeed := IO.iLevel * 10;");

        Assert.Equal(100, rig.Tick(false, 25).Speed);
        Assert.Contains("IO.oSpeed", rig.Link.Clipped);
        Assert.Equal(0, rig.Link.Statistics.Errors);

        Assert.Equal(30, rig.Tick(false, 3).Speed);
        Assert.Empty(rig.Link.Clipped);
    }

    [Fact]
    public void A_runtime_fault_is_counted_once_and_a_cold_start_brings_the_plc_back()
    {
        Rig rig = Build("nCount := 10 / IO.iLevel;\nIO.oSpeed := nCount;");

        rig.Tick(false, 2);
        Assert.Equal(5, rig.Store.GetActuatorNumber("Speed"));
        rig.Tick(false, 0);
        rig.Tick(false, 0);
        rig.Tick(false, 0);

        Assert.True(rig.Program.IsFaulted);
        Assert.Equal(1, rig.Link.Statistics.Errors);
        Assert.NotNull(rig.Link.Statistics.LastError);

        rig.Link.ColdStart();
        rig.Tick(false, 2);
        Assert.False(rig.Program.IsFaulted);
        Assert.Equal(5, rig.Store.GetActuatorNumber("Speed"));
    }

    [Fact]
    public void A_stopped_link_drops_out_without_a_thread_or_a_port()
    {
        Rig rig = Build("IO.oLamp := TRUE;");
        rig.Link.Stop();

        Assert.Equal(LinkStatus.Disconnected, rig.Link.Status);
        Assert.False(rig.Tick(false, 0).Lamp);
    }

    [Fact]
    public void Latching_the_actuators_does_not_publish_the_sensors_again()
    {
        var store = new TagStore(new[]
        {
            new TagMapEntry("S", TagDirection.Sensor, ModbusArea.Coil, 0).ToDefinition(),
            new TagMapEntry("A", TagDirection.Actuator, ModbusArea.DiscreteInput, 0).ToDefinition(),
        });
        store.SetSensor("S", true);
        store.ApplyActuators(new[] { true });

        store.LatchActuators();

        Assert.True(store.GetActuator("A"));
        Assert.False(store.SnapshotSensors()[0]);   // published only by EndTick
        store.EndTick();
        Assert.True(store.SnapshotSensors()[0]);
    }
}

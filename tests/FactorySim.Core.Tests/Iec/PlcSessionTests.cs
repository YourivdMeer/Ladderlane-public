using FactorySim.Core.Iec;
using FactorySim.Core.Plc;
using FactorySim.Core.Scenes;
using FactorySim.Core.Tags;
using Xunit;

namespace FactorySim.Core.Tests.Iec;

/// <summary>Plan 64: loading, starting and stopping the program of the built-in PLC, and the state that follows from it.</summary>
public class PlcSessionTests
{
    private const string Declaration = "VAR\n    nCount : INT;\nEND_VAR";

    private sealed class Rig
    {
        public required TagStore Store { get; init; }
        public required IReadOnlyList<IoVariable> Variables { get; init; }
        public required IReadOnlyList<ExternalSymbol> Symbols { get; init; }

        public PlcLoadResult Load(PlcSession session, IReadOnlyList<IecDiagnostic>? io = null) =>
            session.Load(Symbols, io ?? Array.Empty<IecDiagnostic>(), Variables, Store);
    }

    private static Rig MakeRig(string startVariable = "IO.iStart")
    {
        var entries = new[]
        {
            new TagMapEntry("Start", TagDirection.Sensor, ModbusArea.Coil, 0, Variable: startVariable),
            new TagMapEntry("Lamp", TagDirection.Actuator, ModbusArea.DiscreteInput, 0, Variable: "IO.oLamp"),
            new TagMapEntry("Speed", TagDirection.Actuator, ModbusArea.InputRegister, 0, Variable: "IO.oSpeed", Kind: TagKind.Int, Min: 0, Max: 100),
        };
        var store = new TagStore(entries.Select(e => e.ToDefinition()));
        IReadOnlyList<IoPoint> points = entries.Select(e => new IoPoint(e, null, IoList.SimulatorPart, e.Name, null)).ToArray();
        IReadOnlyList<IoVariable> variables = IoVariables.Build(points);
        return new Rig { Store = store, Variables = variables, Symbols = IoVariables.ToSymbols(variables, new List<IecDiagnostic>()) };
    }

    private static PlcProject Project(string body)
    {
        var project = new PlcProject();
        project.Main.Declaration = Declaration;
        project.Main.Body = body;
        return project;
    }

    private static void Tick(Rig rig, PlcSession session, bool start)
    {
        rig.Store.SetSensor("Start", start);
        TickOrder.EndTick(rig.Store, session.Link, true);
    }

    [Fact]
    public void A_new_session_is_in_STOP_and_nothing_is_loaded()
    {
        var session = new PlcSession(new PlcProject());
        Assert.Equal(PlcRunState.Stop, session.StateOf(null));
        Assert.Null(session.Link);
        Assert.False(session.IsChangedSinceLoad);
    }

    [Fact]
    public void Loading_a_program_with_errors_changes_nothing()
    {
        Rig rig = MakeRig();
        var session = new PlcSession(Project("IO.oLamp := IO.iStart;"));
        Assert.True(rig.Load(session).Loaded);
        EmbeddedPlcLink running = session.Link!;

        session.Project.Main.Body = "IO.oLamp := nUnknown;";
        PlcLoadResult result = rig.Load(session);

        Assert.False(result.Loaded);
        Assert.Contains(result.Diagnostics, d => d.Severity == IecSeverity.Error);
        Assert.Same(running, session.Link);                       // the old program runs on
        Assert.Equal(PlcRunState.Run, session.StateOf(running));
        Assert.True(session.IsChangedSinceLoad);                  // the text is not the loaded one
    }

    [Fact]
    public void An_error_in_the_io_messages_also_stops_the_load()
    {
        Rig rig = MakeRig();
        var session = new PlcSession(Project("IO.oLamp := IO.iStart;"));
        var io = new[] { new IecDiagnostic(IecCodes.Expected, IecSeverity.Error, IecOrigin.At(1, 1, 1), Array.Empty<object?>()) };
        Assert.False(rig.Load(session, io).Loaded);
        Assert.Null(session.Link);
    }

    [Fact]
    public void Loading_starts_the_program_in_RUN_with_a_cold_start()
    {
        Rig rig = MakeRig();
        var session = new PlcSession(Project("nCount := nCount + 1;\nIO.oLamp := IO.iStart;"));

        PlcLoadResult result = rig.Load(session);

        Assert.True(result.Loaded);
        Assert.Equal(PlcRunState.Run, session.StateOf(session.Link));
        Assert.Equal(0L, session.Link!.Program.Get("nCount"));
        Tick(rig, session, true);
        Tick(rig, session, true);
        Assert.Equal(2L, session.Link.Program.Get("nCount"));
        Assert.True(rig.Store.GetActuator("Lamp"));

        // Loading again is a cold start of the new version: the old values are gone.
        rig.Load(session);
        Assert.Equal(0L, session.Link.Program.Get("nCount"));
        Assert.Equal(0, session.Link.Statistics.Exchanges);
    }

    [Fact]
    public void Stopping_puts_the_state_in_STOP_and_switches_the_outputs_off()
    {
        Rig rig = MakeRig();
        var session = new PlcSession(Project("IO.oLamp := TRUE;\nIO.oSpeed := 70;"));
        rig.Load(session);
        Tick(rig, session, false);
        Assert.True(rig.Store.GetActuator("Lamp"));
        Assert.Equal(70, rig.Store.GetActuatorNumber("Speed"));

        EmbeddedPlcLink link = session.Link!;
        session.Stop(rig.Store);

        Assert.Equal(PlcRunState.Stop, session.StateOf(link));
        Assert.Null(session.Link);
        Assert.False(rig.Store.GetActuator("Lamp"));
        Assert.Equal(0, rig.Store.GetActuatorNumber("Speed"));
        Tick(rig, session, false);                                // nothing scans any more
        Assert.False(rig.Store.GetActuator("Lamp"));
    }

    [Fact]
    public void A_runtime_fault_is_the_state_FAULT_until_the_program_is_loaded_again()
    {
        Rig rig = MakeRig();
        var session = new PlcSession(Project("nCount := 1 / nCount;"));
        rig.Load(session);
        Tick(rig, session, false);
        Assert.Equal(PlcRunState.Fault, session.StateOf(session.Link));
        Assert.NotNull(session.Link!.Program.Fault);

        session.Project.Main.Body = "nCount := 1;";
        Assert.True(rig.Load(session).Loaded);
        Assert.Equal(PlcRunState.Run, session.StateOf(session.Link));
    }

    [Fact]
    public void A_link_that_is_not_ours_means_STOP()
    {
        Rig rig = MakeRig();
        var session = new PlcSession(Project("nCount := 1;"));
        rig.Load(session);
        var other = new EmbeddedPlcLink(session.Link!.Program, new IoProcessImage(rig.Store, rig.Variables, session.Link.Program.Slots));
        other.Start();
        Assert.Equal(PlcRunState.Stop, session.StateOf(other));     // something else took over the link
        Assert.Equal(PlcRunState.Stop, session.StateOf(null));      // or the link was dropped (a scene change)
    }

    [Fact]
    public void Typing_after_a_load_marks_the_program_as_changed_and_typing_it_back_does_not()
    {
        Rig rig = MakeRig();
        var session = new PlcSession(Project("nCount := 1;"));
        Assert.False(session.IsChangedSinceLoad);
        rig.Load(session);
        Assert.False(session.IsChangedSinceLoad);

        session.Project.Main.Body = "nCount := 2;";
        Assert.True(session.IsChangedSinceLoad);
        session.Project.Main.Body = "nCount := 1;";
        Assert.False(session.IsChangedSinceLoad);

        session.Project.Main.Declaration = "VAR\n    nCount : INT := 5;\nEND_VAR";
        Assert.True(session.IsChangedSinceLoad);
        rig.Load(session);
        Assert.False(session.IsChangedSinceLoad);
    }

    [Fact]
    public void Binding_another_project_forgets_what_was_loaded()
    {
        Rig rig = MakeRig();
        var session = new PlcSession(Project("nCount := 1;"));
        rig.Load(session);
        session.Bind(new PlcProject());
        Assert.False(session.IsChangedSinceLoad);
        Assert.Equal(PlcRunState.Stop, session.StateOf(session.Link));
    }

    // ---- Plan 65: opnieuw binden na een wijziging van de scène

    [Fact]
    public void Rebind_keeps_the_PLC_in_RUN_with_a_cold_start_on_the_new_store()
    {
        Rig before = MakeRig();
        var session = new PlcSession(Project("nCount := nCount + 1;\nIO.oLamp := IO.iStart;"));
        before.Load(session);
        Tick(before, session, true);
        Tick(before, session, true);
        EmbeddedPlcLink old = session.Link!;
        Assert.Equal(2L, old.Program.Get("nCount"));

        Rig after = MakeRig();                                    // the scene changed: a new store, the same names
        PlcLoadResult result = session.Rebind(after.Symbols, Array.Empty<IecDiagnostic>(), after.Variables, after.Store);

        Assert.True(result.Loaded);
        Assert.NotSame(old, session.Link);
        Assert.Equal(PlcRunState.Run, session.StateOf(session.Link));
        Assert.Equal(LinkStatus.Disconnected, old.Status);
        Assert.Equal(0L, session.Link!.Program.Get("nCount"));    // a cold start
        Tick(after, session, true);
        Assert.True(after.Store.GetActuator("Lamp"));              // it works on the new store
    }

    [Fact]
    public void Rebind_goes_to_STOP_when_a_variable_the_program_uses_is_gone()
    {
        Rig before = MakeRig();
        var session = new PlcSession(Project("IO.oLamp := IO.iStart;"));
        before.Load(session);
        EmbeddedPlcLink old = session.Link!;

        Rig after = MakeRig("IO.iStart2");                         // renamed: IO.iStart does not exist now
        PlcLoadResult result = session.Rebind(after.Symbols, Array.Empty<IecDiagnostic>(), after.Variables, after.Store);

        Assert.False(result.Loaded);
        Assert.Null(session.Link);
        Assert.Equal(PlcRunState.Stop, session.StateOf(old));
        IecDiagnostic error = Assert.Single(result.Diagnostics, d => d.Severity == IecSeverity.Error);
        Assert.Equal(IecCodes.UnknownName, error.Code);
        Assert.Contains("iStart", error.Text);
    }

    [Fact]
    public void Rebind_compiles_what_was_loaded_and_not_what_was_typed_since()
    {
        Rig before = MakeRig();
        var session = new PlcSession(Project("IO.oLamp := TRUE;"));
        before.Load(session);
        session.Project.Main.Body = "IO.oLamp := nGone;";          // typed, never loaded

        Rig after = MakeRig();
        Assert.True(session.Rebind(after.Symbols, Array.Empty<IecDiagnostic>(), after.Variables, after.Store).Loaded);
        Assert.True(session.IsChangedSinceLoad);                   // still "changed, not loaded"
        Tick(after, session, false);
        Assert.True(after.Store.GetActuator("Lamp"));
    }

    [Fact]
    public void Rebind_does_nothing_when_no_program_runs()
    {
        Rig rig = MakeRig();
        var session = new PlcSession(Project("IO.oLamp := TRUE;"));
        PlcLoadResult result = session.Rebind(rig.Symbols, Array.Empty<IecDiagnostic>(), rig.Variables, rig.Store);
        Assert.False(result.Loaded);
        Assert.Empty(result.Diagnostics);
        Assert.Null(session.Link);
    }

    [Fact]
    public void The_io_of_the_last_load_is_kept_and_a_rebind_does_not_change_it()
    {
        Rig before = MakeRig();
        var session = new PlcSession(Project("IO.oLamp := TRUE;"));
        Assert.Null(session.Project.LoadedIo);                     // before the first load nothing is marked
        before.Load(session);
        Assert.Same(before.Variables, session.Project.LoadedIo);

        Rig after = MakeRig("IO.iStart2");
        session.Rebind(after.Symbols, Array.Empty<IecDiagnostic>(), after.Variables, after.Store);
        Assert.Same(before.Variables, session.Project.LoadedIo);
        Assert.Single(IoVariables.Diff(session.Project.LoadedIo!, after.Variables).Renamed);
    }
}

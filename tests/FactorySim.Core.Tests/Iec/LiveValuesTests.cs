using FactorySim.Core.Iec;
using FactorySim.Core.Plc;
using FactorySim.Core.Scenes;
using FactorySim.Core.Tags;

namespace FactorySim.Core.Tests.Iec;

/// <summary>Plan 66: the lines of the table <em>Live waarden</em> and the labels after a declaration, on a real tag store and a real link.</summary>
public class LiveValuesTests
{
    private sealed class Rig
    {
        public required TagStore Store { get; init; }
        public required PlcSession Session { get; init; }

        public EmbeddedPlcLink Link => Session.Link!;

        public void Tick(bool start = false)
        {
            Store.SetSensor("Start", start);
            TickOrder.EndTick(Store, Session.Link, true);
        }

        public IReadOnlyList<LiveRow> Rows() => LiveValues.Build(Link, Store.Snapshot());

        public LiveRow Row(string name) => Rows().Single(r => r.Name == name);
    }

    private static Rig MakeRig(string declaration, string body)
    {
        var entries = new[]
        {
            new TagMapEntry("Start", TagDirection.Sensor, ModbusArea.Coil, 0, Variable: "IO.iStart"),
            new TagMapEntry("Level", TagDirection.Sensor, ModbusArea.HoldingRegister, 0, Variable: "IO.iLevel", Kind: TagKind.Int, Min: 0, Max: 1000),
            new TagMapEntry("Lamp", TagDirection.Actuator, ModbusArea.DiscreteInput, 0, Variable: "IO.oLamp"),
            new TagMapEntry("Speed", TagDirection.Actuator, ModbusArea.InputRegister, 0, Variable: "IO.oSpeed", Kind: TagKind.Int, Min: 0, Max: 100),
        };
        var store = new TagStore(entries.Select(e => e.ToDefinition()));
        IReadOnlyList<IoVariable> variables = IoVariables.Build(entries.Select(e => new IoPoint(e, null, IoList.SimulatorPart, e.Name, null)).ToArray());
        var project = new PlcProject();
        project.Main.Declaration = declaration;
        project.Main.Body = body;
        var session = new PlcSession(project);
        PlcLoadResult result = session.Load(IoVariables.ToSymbols(variables, new List<IecDiagnostic>()), Array.Empty<IecDiagnostic>(), variables, store);
        Assert.True(result.Loaded, string.Join("; ", result.Diagnostics.Select(d => d.Code + " " + d.Text)));
        return new Rig { Store = store, Session = session };
    }

    private const string Declaration = "VAR\n    nCount : INT;\n    bOn : BOOL;\nEND_VAR";

    [Fact]
    public void The_table_has_the_variables_of_the_program_first_and_then_the_io_variables_with_their_kind_and_tag()
    {
        Rig rig = MakeRig(Declaration, "nCount := nCount + 1;\nbOn := IO.iStart;\nIO.oLamp := bOn;");
        rig.Tick(start: true);
        rig.Tick(start: true);
        rig.Tick(start: true);

        IReadOnlyList<LiveRow> rows = rig.Rows();

        Assert.Equal(new[] { "nCount", "bOn", "IO.iStart", "IO.iLevel", "IO.oLamp", "IO.oSpeed" }, rows.Select(r => r.Name).ToArray());
        Assert.Equal(new[] { LiveKind.Local, LiveKind.Local, LiveKind.Input, LiveKind.Input, LiveKind.Output, LiveKind.Output }, rows.Select(r => r.Kind).ToArray());
        Assert.Equal(new[] { "INT", "BOOL", "BOOL", "INT", "BOOL", "INT" }, rows.Select(r => r.Type.Name).ToArray());
        Assert.Equal("3", rows[0].Value);
        Assert.Equal("TRUE", rows[1].Value);
        Assert.True(rows[1].IsOn);
        Assert.False(rows[0].IsOn);
        Assert.All(rows.Take(2), r => Assert.False(r.IsIo));
        Assert.All(rows.Skip(2), r => Assert.True(r.IsIo));
        Assert.All(rows.Take(2), r => Assert.Null(r.Tag));
        Assert.Equal(new[] { "Start", "Level", "Lamp", "Speed" }, rows.Skip(2).Select(r => r.Tag).ToArray());
    }

    [Fact]
    public void An_output_shows_the_value_of_its_tag_too_and_an_INT_the_tag_cut_off_says_where()
    {
        Rig rig = MakeRig("VAR\n    nWanted : INT := 150;\nEND_VAR", "IO.oSpeed := nWanted;");
        rig.Tick();

        LiveRow speed = rig.Row("IO.oSpeed");
        Assert.Equal("150", speed.Value);
        Assert.Equal("100", speed.TagValue);
        Assert.True(speed.Clipped);
        Assert.Equal("100", speed.ClippedTo);

        rig.Session.Link!.Program.Write(rig.Session.Link.Program.Slots.Single(s => s.Name == "nWanted").Index, -5L);
        rig.Tick();
        speed = rig.Row("IO.oSpeed");
        Assert.Equal("-5", speed.Value);
        Assert.True(speed.Clipped);
        Assert.Equal("0", speed.ClippedTo);

        rig.Session.Link.Program.Write(rig.Session.Link.Program.Slots.Single(s => s.Name == "nWanted").Index, 50L);
        rig.Tick();
        speed = rig.Row("IO.oSpeed");
        Assert.Equal("50", speed.Value);
        Assert.Equal("50", speed.TagValue);
        Assert.False(speed.Clipped);
        Assert.Null(speed.ClippedTo);

        Assert.Equal("FALSE", rig.Row("IO.oLamp").TagValue);
        Assert.False(rig.Row("IO.oLamp").Clipped);
    }

    [Fact]
    public void A_forced_output_has_the_value_of_the_program_and_another_value_in_the_tag()
    {
        Rig rig = MakeRig(Declaration, "IO.oLamp := TRUE;");
        rig.Tick();
        Assert.Equal("TRUE", rig.Row("IO.oLamp").TagValue);
        Assert.False(rig.Row("IO.oLamp").Forced);

        rig.Store.Force("Lamp", false);
        rig.Tick();
        LiveRow lamp = rig.Row("IO.oLamp");
        Assert.Equal("TRUE", lamp.Value);                // what the program writes
        Assert.Equal("FALSE", lamp.TagValue);            // what the simulation gets
        Assert.True(lamp.Forced);

        rig.Store.Release("Lamp");
        rig.Tick();
        Assert.False(rig.Row("IO.oLamp").Forced);
        Assert.Equal("TRUE", rig.Row("IO.oLamp").TagValue);
    }

    [Fact]
    public void A_forced_input_is_what_the_program_reads()
    {
        Rig rig = MakeRig(Declaration, "bOn := IO.iStart;");
        rig.Store.Force("Start", true);
        rig.Tick(start: false);                           // the sensor says no, the force says yes

        LiveRow start = rig.Row("IO.iStart");
        Assert.Equal("TRUE", start.Value);
        Assert.Equal("TRUE", start.TagValue);
        Assert.True(start.Forced);
        Assert.Equal("TRUE", rig.Row("bOn").Value);

        rig.Store.Force("Level", 77);
        rig.Tick();
        LiveRow level = rig.Row("IO.iLevel");
        Assert.Equal("77", level.Value);
        Assert.True(level.Forced);
        Assert.Equal("77", level.TagValue);
    }

    [Fact]
    public void A_value_that_was_written_and_waits_for_the_scan_shows_next_to_the_old_one()
    {
        Rig rig = MakeRig(Declaration, "bOn := bOn;");
        PlcProgram program = rig.Link.Program;
        int slot = program.Slots.Single(s => s.Name == "nCount").Index;
        rig.Tick();

        program.Write(slot, 5L);
        LiveRow waiting = rig.Row("nCount");
        Assert.Equal("0", waiting.Value);
        Assert.Equal("5", waiting.Pending);
        Assert.Null(rig.Row("bOn").Pending);

        rig.Tick();
        Assert.Equal("5", rig.Row("nCount").Value);
        Assert.Null(rig.Row("nCount").Pending);
    }

    [Fact]
    public void The_other_types_are_shown_in_the_notation_of_the_code()
    {
        Rig rig = MakeRig(
            "VAR\n    rLevel : REAL := 1.5;\n    tWait : TIME := T#2s300ms;\n    wMask : WORD := 16#00FF;\nEND_VAR",
            "rLevel := rLevel;");
        rig.Tick();

        Assert.Equal("1.5", rig.Row("rLevel").Value);
        Assert.Equal("T#2s300ms", rig.Row("tWait").Value);
        Assert.Equal("16#FF", rig.Row("wMask").Value);
    }

    [Fact]
    public void A_line_of_the_declaration_gets_a_label_with_the_value_and_a_line_with_two_variables_names_them()
    {
        Rig rig = MakeRig("VAR\n    nCount : INT;\n    bOn, bOff : BOOL;\n    bLamp : BOOL;\nEND_VAR", "nCount := nCount + 1;\nbOn := TRUE;\nbLamp := bOn;");
        rig.Tick();
        rig.Tick();

        IReadOnlyDictionary<int, LiveLabel> labels = LiveValues.DeclarationLabels(rig.Link.Program);

        Assert.Equal(new[] { 1, 2, 3 }, labels.Keys.OrderBy(k => k).ToArray());
        Assert.Equal(new LiveLabel("= 2", LiveTone.Neutral), labels[1]);
        Assert.Equal(new LiveLabel("bOn = TRUE, bOff = FALSE", LiveTone.Neutral), labels[2]);
        Assert.Equal(new LiveLabel("= TRUE", LiveTone.On), labels[3]);
    }

    [Fact]
    public void A_FALSE_label_is_off_and_a_declaration_without_variables_has_no_labels()
    {
        Rig rig = MakeRig("VAR\n    bOff : BOOL;\nEND_VAR", string.Empty);
        rig.Tick();
        Assert.Equal(new LiveLabel("= FALSE", LiveTone.Off), LiveValues.DeclarationLabels(rig.Link.Program)[1]);

        Rig empty = MakeRig("VAR\n\nEND_VAR", "IO.oLamp := TRUE;");
        empty.Tick();
        Assert.Empty(LiveValues.DeclarationLabels(empty.Link.Program));
    }

    [Fact]
    public void A_program_that_stopped_itself_still_shows_its_values_and_names_the_line()
    {
        Rig rig = MakeRig("VAR\n    nZero : INT;\n    nX : INT := 7;\nEND_VAR", "nX := nX + 1;\nnX := 10 / nZero;");
        rig.Tick();

        PlcProgram program = rig.Link.Program;
        Assert.True(program.IsFaulted);
        Assert.Equal(PlcRunState.Fault, rig.Session.StateOf(rig.Link));
        Assert.Equal("8", rig.Row("nX").Value);          // what it had when it stopped
        IecDiagnostic fault = program.Fault!;
        Assert.Equal(IecCodes.DivisionByZero, fault.Code);
        Assert.Equal(IecSeverity.Error, fault.Severity);
        Assert.True(PlcCheck.HasPlace(fault));
        Assert.Equal("PLC_PRG", fault.Origin.Pou);
        Assert.Equal(IecPart.Body, fault.Origin.Part);
        Assert.Equal(2, fault.Origin.Line);
    }
}

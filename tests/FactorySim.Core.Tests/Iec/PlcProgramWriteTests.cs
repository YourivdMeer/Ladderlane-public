using FactorySim.Core.Iec;
using FactorySim.Core.Plc;
using FactorySim.Core.Scenes;
using FactorySim.Core.Tags;

namespace FactorySim.Core.Tests.Iec;

/// <summary>Plan 66: a value written in the live values applies at the start of the next scan, and only to a variable of the program itself.</summary>
public class PlcProgramWriteTests
{
    private static readonly ExternalSymbol[] Io =
    {
        new("IO", "iStart", IecType.Bool, IsInput: true),
        new("IO", "oLamp", IecType.Bool),
    };

    private static PlcProgram Compile(string declarations, string body)
    {
        StParseResult<IReadOnlyList<VariableBlock>> d = StParser.ParseDeclarations(declarations, "PLC_PRG");
        StParseResult<IReadOnlyList<Statement>> b = StParser.ParseBody(body, "PLC_PRG");
        Assert.Empty(d.Diagnostics);
        Assert.Empty(b.Diagnostics);
        BindResult result = IecBinder.BindPou("PLC_PRG", d.Value, b.Value, Io);
        Assert.False(result.HasErrors, string.Join("; ", result.Diagnostics.Select(m => m.Code + " " + m.Text)));
        return PlcProgram.From(result);
    }

    private static int Slot(PlcProgram program, string name) => program.Slots.Single(s => s.FullName == name).Index;

    private const string Counter = "VAR\n    nX : INT;\n    nSeen : INT;\nEND_VAR";

    [Fact]
    public void A_written_value_is_read_by_the_first_statement_of_the_next_scan_and_not_before()
    {
        PlcProgram program = Compile(Counter, "nSeen := nX;\nnX := nX + 1;");
        int x = Slot(program, "nX");

        Assert.True(program.Write(x, 10L));

        Assert.Equal(0L, program.Get("nX"));                         // nothing changed yet
        Assert.Equal(0L, program.ValueAt(x).I);
        Assert.Equal(10L, program.Pending[x].I);
        program.Scan();
        Assert.Equal(10L, program.Get("nSeen"));                     // the scan saw the written value from its first statement
        Assert.Equal(11L, program.Get("nX"));
        Assert.Empty(program.Pending);
        program.Scan();
        Assert.Equal(11L, program.Get("nSeen"));                     // and it applies once: the next scan counts on
    }

    [Fact]
    public void The_last_write_before_a_scan_wins_and_each_variable_has_its_own()
    {
        PlcProgram program = Compile(Counter, "nSeen := nX;");
        int x = Slot(program, "nX");
        int seen = Slot(program, "nSeen");

        program.Write(x, 5L);
        program.Write(x, 7L);
        program.Write(seen, 99L);

        Assert.Equal(2, program.Pending.Count);
        Assert.Equal(7L, program.Pending[x].I);
        program.Scan();
        Assert.Equal(7L, program.Get("nX"));
        Assert.Equal(7L, program.Get("nSeen"));                      // the body overwrote the 99, which was written first in the same scan
    }

    [Fact]
    public void A_cold_start_throws_the_waiting_writes_away()
    {
        PlcProgram program = Compile(Counter, "nSeen := nX;");
        program.Write(Slot(program, "nX"), 5L);

        program.ColdStart();

        Assert.Empty(program.Pending);
        program.Scan();
        Assert.Equal(0L, program.Get("nSeen"));
    }

    [Fact]
    public void A_stopped_program_keeps_the_write_waiting_and_a_cold_start_clears_it()
    {
        PlcProgram program = Compile("VAR\n    nZero : INT;\n    nX : INT;\nEND_VAR", "nX := 10 / nZero;");
        Assert.False(program.Scan().Completed);
        Assert.True(program.IsFaulted);

        program.Write(Slot(program, "nZero"), 2L);
        program.Scan();

        Assert.True(program.IsFaulted);                              // still stopped
        Assert.Single(program.Pending);
        program.ColdStart();
        Assert.Empty(program.Pending);
        Assert.False(program.IsFaulted);
    }

    [Fact]
    public void Each_kind_of_variable_takes_a_value_of_its_own_kind_and_refuses_another()
    {
        PlcProgram program = Compile("VAR\n    bOn : BOOL;\n    nCount : INT;\n    rLevel : REAL;\n    rExact : LREAL;\n    tWait : TIME;\nEND_VAR", string.Empty);
        int bOn = Slot(program, "bOn");
        int nCount = Slot(program, "nCount");
        int rLevel = Slot(program, "rLevel");
        int rExact = Slot(program, "rExact");
        int tWait = Slot(program, "tWait");

        Assert.True(program.Write(bOn, true));
        Assert.True(program.Write(nCount, -12L));
        Assert.True(program.Write(rLevel, 1.1));
        Assert.True(program.Write(rExact, 1.1));
        Assert.True(program.Write(tWait, 2300L));
        program.Scan();

        Assert.Equal(true, program.Get("bOn"));
        Assert.Equal(-12L, program.Get("nCount"));
        Assert.Equal((double)(float)1.1, program.Get("rLevel"));     // a REAL has the digits of 32 bits, as in the program
        Assert.Equal(1.1, program.Get("rExact"));
        Assert.Equal(2300L, program.ValueAt(tWait).I);

        Assert.False(program.Write(bOn, 1L));                        // a number is no BOOL
        Assert.False(program.Write(nCount, true));                   // a BOOL is no number
        Assert.False(program.Write(nCount, 1.5));                    // a real is no whole number
        Assert.False(program.Write(tWait, "T#1s"));
        Assert.True(program.Write(rLevel, 3L));                      // a whole number does go into a real
        program.Scan();
        Assert.Equal(3.0, program.Get("rLevel"));
    }

    [Fact]
    public void A_whole_number_is_brought_into_the_range_of_its_type_the_way_a_PLC_does()
    {
        PlcProgram program = Compile("VAR\n    nCount : INT;\nEND_VAR", string.Empty);
        program.Write(Slot(program, "nCount"), 40000L);
        program.Scan();
        Assert.Equal(-25536L, program.Get("nCount"));
    }

    [Fact]
    public void An_io_variable_a_constant_and_a_slot_that_does_not_exist_cannot_be_written()
    {
        PlcProgram program = Compile("VAR CONSTANT\n    cMax : INT := 5;\nEND_VAR\nVAR\n    nX : INT;\nEND_VAR", "nX := cMax;");
        int constant = Slot(program, "cMax");
        int lamp = Slot(program, "IO.oLamp");
        int input = Slot(program, "IO.iStart");
        int x = Slot(program, "nX");

        Assert.True(program.CanWrite(x));
        Assert.False(program.CanWrite(constant));
        Assert.False(program.CanWrite(lamp));
        Assert.False(program.CanWrite(input));
        Assert.False(program.CanWrite(-1));
        Assert.False(program.CanWrite(program.Slots.Count));
        Assert.False(program.Write(constant, 6L));
        Assert.False(program.Write(lamp, true));
        Assert.False(program.Write(input, true));
        Assert.False(program.Write(program.Slots.Count, 1L));
        Assert.Empty(program.Pending);
    }

    // ---------------------------------------------------------------- what the live values need from the link and the session

    [Fact]
    public void The_link_knows_the_io_variables_it_was_made_with()
    {
        var entries = new[]
        {
            new TagMapEntry("Start", TagDirection.Sensor, ModbusArea.Coil, 0, Variable: "IO.iStart"),
            new TagMapEntry("Lamp", TagDirection.Actuator, ModbusArea.DiscreteInput, 0, Variable: "IO.oLamp"),
        };
        var store = new TagStore(entries.Select(e => e.ToDefinition()));
        IReadOnlyList<IoVariable> variables = IoVariables.Build(entries.Select(e => new IoPoint(e, null, IoList.SimulatorPart, e.Name, null)).ToArray());
        PlcProgram program = Compile(Counter, string.Empty);

        var link = new EmbeddedPlcLink(program, new IoProcessImage(store, variables, program.Slots));

        Assert.Equal(variables.Select(v => v.FullName), link.Variables.Select(v => v.FullName));
        Assert.Equal(new[] { "Start", "Lamp" }, link.Variables.Select(v => v.TagName).ToArray());
    }

    [Fact]
    public void The_session_keeps_a_copy_of_what_was_loaded_while_the_text_goes_on_changing()
    {
        var entries = new[] { new TagMapEntry("Lamp", TagDirection.Actuator, ModbusArea.DiscreteInput, 0, Variable: "IO.oLamp") };
        var store = new TagStore(entries.Select(e => e.ToDefinition()));
        IReadOnlyList<IoVariable> variables = IoVariables.Build(entries.Select(e => new IoPoint(e, null, IoList.SimulatorPart, e.Name, null)).ToArray());
        var symbols = IoVariables.ToSymbols(variables, new List<IecDiagnostic>());
        var project = new PlcProject();
        project.Main.Declaration = "VAR\n    nX : INT;\nEND_VAR";
        project.Main.Body = "IO.oLamp := TRUE;";
        var session = new PlcSession(project);
        Assert.Null(session.Loaded);

        Assert.True(session.Load(symbols, Array.Empty<IecDiagnostic>(), variables, store).Loaded);
        project.Main.Body = "IO.oLamp := FALSE;";
        project.Main.Declaration = "VAR\n    nX : INT;\n    nY : INT;\nEND_VAR";

        Assert.NotNull(session.Loaded);
        Assert.Equal("IO.oLamp := TRUE;", session.Loaded!.Main.Body);
        Assert.Equal("VAR\n    nX : INT;\nEND_VAR", session.Loaded.Main.Declaration);
        Assert.True(session.IsChangedSinceLoad);

        session.Bind(new PlcProject());
        Assert.Null(session.Loaded);
    }
}

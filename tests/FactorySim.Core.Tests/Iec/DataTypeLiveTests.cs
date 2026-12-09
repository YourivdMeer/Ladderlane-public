using FactorySim.Core.Iec;
using FactorySim.Core.Plc;
using FactorySim.Core.Scenes;
using FactorySim.Core.Tags;

namespace FactorySim.Core.Tests.Iec;

/// <summary>Plan 77: the live values of a program with a structure, an enumeration and a function: the place of a structure has no value, its fields are rows, an enumeration shows the name of its member.</summary>
public class DataTypeLiveTests
{
    private const string Declaration = "VAR\n    st : Pair;\n    e : Mode;\n    n : INT;\nEND_VAR";
    private const string Body = "st.lo := Twice(3);\ne := Fast;\nn := st.lo + st.hi;\nIO.oLamp := e = Fast;";

    private static (PlcSession Session, TagStore Store) MakeRig()
    {
        var entries = new[]
        {
            new TagMapEntry("Lamp", TagDirection.Actuator, ModbusArea.DiscreteInput, 0, Variable: "IO.oLamp"),
        };
        var store = new TagStore(entries.Select(e => e.ToDefinition()));
        IReadOnlyList<IoVariable> variables = IoVariables.Build(entries.Select(e => new IoPoint(e, null, IoList.SimulatorPart, e.Name, null)).ToArray());
        var main = new PlcPou(PlcProject.MainName, PlcPouKind.Program, PlcLanguage.St, Declaration, Body);
        var pair = new PlcPou("Pair", PlcPouKind.DataType, PlcLanguage.St, "STRUCT\n    lo : INT;\n    hi : INT := 9;\nEND_STRUCT", string.Empty);
        var mode = new PlcPou("Mode", PlcPouKind.DataType, PlcLanguage.St, "(Slow, Fast := 5)", string.Empty);
        var twice = new PlcPou("Twice", PlcPouKind.Function, PlcLanguage.St, "VAR_INPUT\n    x : INT;\nEND_VAR", "Twice := x * 2;", "INT");
        var session = new PlcSession(PlcProject.FromPous(new[] { main, pair, mode, twice }, null));
        PlcLoadResult result = session.Load(IoVariables.ToSymbols(variables, new List<IecDiagnostic>()), Array.Empty<IecDiagnostic>(), variables, store);
        Assert.True(result.Loaded, string.Join("; ", result.Diagnostics.Select(d => d.Code + " " + d.Text)));
        return (session, store);
    }

    [Fact]
    public void The_table_has_no_row_for_the_place_of_a_structure_a_row_for_every_field_and_the_member_name_for_an_enumeration()
    {
        (PlcSession session, TagStore store) = MakeRig();
        TickOrder.EndTick(store, session.Link, true);
        TickOrder.EndTick(store, session.Link, true);

        IReadOnlyList<LiveRow> rows = LiveValues.Build(session.Link!, store.Snapshot());

        Assert.Equal(new[] { "st.lo", "st.hi", "e", "n", "IO.oLamp" }, rows.Select(r => r.Name).ToArray());
        Assert.Equal(new[] { "6", "9", "Fast", "15" }, rows.Take(4).Select(r => r.Value).ToArray());
        Assert.Equal("TRUE", rows[4].Value);
    }

    [Fact]
    public void The_labels_of_the_declaration_skip_the_structure_and_show_the_member_of_an_enumeration()
    {
        (PlcSession session, TagStore store) = MakeRig();
        TickOrder.EndTick(store, session.Link, true);

        IReadOnlyDictionary<int, LiveLabel> labels = LiveValues.DeclarationLabels(session.Link!.Program);

        Assert.False(labels.ContainsKey(1));              // "st : Pair;"
        Assert.Equal("= Fast", labels[2].Text);           // "e : Mode;"
        Assert.Equal("= 15", labels[3].Text);             // "n : INT;"
    }

    [Fact]
    public void The_labels_of_the_body_show_what_has_a_value_and_nothing_for_the_place_of_a_structure()
    {
        (PlcSession session, TagStore store) = MakeRig();
        TickOrder.EndTick(store, session.Link, true);

        IReadOnlyDictionary<int, LiveLabel> labels = LiveValues.BodyLabels(session.Link!.Program, StWatch.VariablesPerLine(Body));

        Assert.Contains("e = Fast", labels[1].Text);
        Assert.DoesNotContain("st = ", string.Join(" ", labels.Values.Select(l => l.Text)), StringComparison.Ordinal);
    }

    [Fact]
    public void A_value_can_be_written_to_a_field_and_to_an_enumeration_but_not_to_the_place_of_a_structure()
    {
        (PlcSession session, TagStore store) = MakeRig();
        PlcProgram program = session.Link!.Program;
        int place = program.Slots.Single(s => s.Name == "st").Index;
        int field = program.Slots.Single(s => s.Name == "st.hi").Index;
        int mode = program.Slots.Single(s => s.Name == "e").Index;
        Assert.False(program.CanWrite(place));
        Assert.True(program.CanWrite(field));
        Assert.True(program.Write(mode, 0L));
        Assert.True(program.Write(field, 20L));
        TickOrder.EndTick(store, session.Link, true);
        Assert.Equal("Fast", IecLiteral.Format(program.Slots[mode].Type, program.ValueAt(mode)));   // the program set it again
        Assert.Equal(26L, program.Get("n"));
    }
}

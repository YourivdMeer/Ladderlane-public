using FactorySim.Core.Iec;
using FactorySim.Core.Plc;
using FactorySim.Core.Scenes;
using FactorySim.Core.Tags;

namespace FactorySim.Core.Tests.Iec;

/// <summary>Plan 76: the live values of a program with function blocks: the place of an instance has no value, the variables of an instance are rows.</summary>
public class FunctionBlockLiveTests
{
    private const string Declaration = "VAR\n    a : Counter;\n    nX : INT;\nEND_VAR";
    private const string Body = "a(nStep := 2);\nnX := a.nValue;\nIO.oLamp := nX > 3;";

    private static (PlcSession Session, TagStore Store) MakeRig()
    {
        var entries = new[]
        {
            new TagMapEntry("Lamp", TagDirection.Actuator, ModbusArea.DiscreteInput, 0, Variable: "IO.oLamp"),
        };
        var store = new TagStore(entries.Select(e => e.ToDefinition()));
        IReadOnlyList<IoVariable> variables = IoVariables.Build(entries.Select(e => new IoPoint(e, null, IoList.SimulatorPart, e.Name, null)).ToArray());
        var counter = new PlcPou(
            "Counter", PlcPouKind.FunctionBlock, PlcLanguage.St,
            "VAR_INPUT\n    nStep : INT := 1;\nEND_VAR\nVAR_OUTPUT\n    nValue : INT;\nEND_VAR\nVAR\n    nTotal : INT;\nEND_VAR",
            "nTotal := nTotal + nStep;\nnValue := nTotal;");
        var main = new PlcPou(PlcProject.MainName, PlcPouKind.Program, PlcLanguage.St, Declaration, Body);
        var session = new PlcSession(PlcProject.FromPous(new[] { main, counter }, null));
        PlcLoadResult result = session.Load(IoVariables.ToSymbols(variables, new List<IecDiagnostic>()), Array.Empty<IecDiagnostic>(), variables, store);
        Assert.True(result.Loaded, string.Join("; ", result.Diagnostics.Select(d => d.Code + " " + d.Text)));
        return (session, store);
    }

    [Fact]
    public void The_table_has_no_row_for_the_place_of_an_instance_and_a_row_for_every_variable_in_it()
    {
        (PlcSession session, TagStore store) = MakeRig();
        TickOrder.EndTick(store, session.Link, true);
        TickOrder.EndTick(store, session.Link, true);

        IReadOnlyList<LiveRow> rows = LiveValues.Build(session.Link!, store.Snapshot());

        Assert.Equal(new[] { "a.nStep", "a.nValue", "a.nTotal", "nX", "IO.oLamp" }, rows.Select(r => r.Name).ToArray());
        Assert.Equal(new[] { "2", "4", "4", "4" }, rows.Take(4).Select(r => r.Value).ToArray());
        Assert.Equal(LiveKind.Output, rows[4].Kind);
    }

    [Fact]
    public void The_labels_of_the_declaration_skip_the_instance_and_show_the_variable_of_the_program()
    {
        (PlcSession session, TagStore store) = MakeRig();
        TickOrder.EndTick(store, session.Link, true);

        IReadOnlyDictionary<int, LiveLabel> labels = LiveValues.DeclarationLabels(session.Link!.Program);

        Assert.False(labels.ContainsKey(1));              // "a : Counter;"
        Assert.Equal("= 2", labels[2].Text);              // "nX : INT;"
    }

    [Fact]
    public void The_labels_of_the_body_skip_the_instance_and_show_what_has_a_value()
    {
        (PlcSession session, TagStore store) = MakeRig();
        TickOrder.EndTick(store, session.Link, true);
        TickOrder.EndTick(store, session.Link, true);

        IReadOnlyDictionary<int, LiveLabel> labels = LiveValues.BodyLabels(session.Link!.Program, StWatch.VariablesPerLine(Body));

        Assert.False(labels.ContainsKey(0) && labels[0].Text.Contains("a = ", StringComparison.Ordinal));
        Assert.Contains("nX = 4", labels[1].Text);
    }
}

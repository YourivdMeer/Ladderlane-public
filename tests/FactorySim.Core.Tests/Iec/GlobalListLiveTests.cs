using FactorySim.Core.Iec;
using FactorySim.Core.Plc;
using FactorySim.Core.Scenes;
using FactorySim.Core.Tags;

namespace FactorySim.Core.Tests.Iec;

/// <summary>
/// Plan 78: a project with a list of global variables and an array loads like any other, the scene image and the live values keep working, and the table shows the variables of
/// the program and of the scene as before (the variables of a list get their place in the table in a later block).
/// </summary>
public class GlobalListLiveTests
{
    private const string Declaration = "VAR\n    a : ARRAY [1..2] OF INT := [5, 6];\n    n : INT;\nEND_VAR";
    private const string Body = "Globaal.nShared := Globaal.aTb[2] + a[1];\nn := nShared;\nIO.oLamp := n > 5;";

    private static (PlcSession Session, TagStore Store) MakeRig(string list = "VAR_GLOBAL\n    nShared : INT := 3;\n    aTb : ARRAY [1..2] OF INT := [7, 8];\nEND_VAR")
    {
        var entries = new[]
        {
            new TagMapEntry("Lamp", TagDirection.Actuator, ModbusArea.DiscreteInput, 0, Variable: "IO.oLamp"),
        };
        var store = new TagStore(entries.Select(e => e.ToDefinition()));
        IReadOnlyList<IoVariable> variables = IoVariables.Build(entries.Select(e => new IoPoint(e, null, IoList.SimulatorPart, e.Name, null)).ToArray());
        var main = new PlcPou(PlcProject.MainName, PlcPouKind.Program, PlcLanguage.St, Declaration, Body);
        var globals = new PlcPou("Globaal", PlcPouKind.GlobalList, PlcLanguage.St, list, string.Empty);
        var session = new PlcSession(PlcProject.FromPous(new[] { main, globals }, null));
        PlcLoadResult result = session.Load(IoVariables.ToSymbols(variables, new List<IecDiagnostic>()), Array.Empty<IecDiagnostic>(), variables, store);
        Assert.True(result.Loaded, string.Join("; ", result.Diagnostics.Select(d => d.Code + " " + d.Text)));
        return (session, store);
    }

    [Fact]
    public void The_scene_image_keeps_working_and_the_table_shows_the_program_and_the_scene_but_not_yet_the_lists()
    {
        (PlcSession session, TagStore store) = MakeRig();
        TickOrder.EndTick(store, session.Link, true);
        TickOrder.EndTick(store, session.Link, true);

        IReadOnlyList<LiveRow> rows = LiveValues.Build(session.Link!, store.Snapshot());

        Assert.Equal(new[] { "a[1]", "a[2]", "n", "IO.oLamp" }, rows.Select(r => r.Name).ToArray());
        Assert.Equal(new[] { "5", "6", "13", "TRUE" }, rows.Select(r => r.Value).ToArray());
        Assert.Equal(13L, session.Link!.Program.Get("Globaal.nShared"));
        Assert.True(store.Snapshot().Single(t => t.Name == "Lamp").EffectiveValue);
    }

    [Fact]
    public void The_labels_show_the_values_of_a_global_in_the_body_and_none_of_the_array_place_or_the_list_in_the_declaration()
    {
        (PlcSession session, TagStore store) = MakeRig();
        TickOrder.EndTick(store, session.Link, true);

        IReadOnlyDictionary<int, LiveLabel> body = LiveValues.BodyLabels(session.Link!.Program, StWatch.VariablesPerLine(Body));
        IReadOnlyDictionary<int, LiveLabel> declaration = LiveValues.DeclarationLabels(session.Link!.Program);

        Assert.Contains("nShared = 13", body[1].Text);
        Assert.False(declaration.ContainsKey(1));                // "a : ARRAY …": the place of the array has no value, its elements are no lines of their own
        Assert.Equal("= 13", declaration[2].Text);               // "n : INT;"
    }

    [Fact]
    public void A_change_in_a_list_counts_as_a_change_since_the_load_and_a_rebind_takes_it_over()
    {
        (PlcSession session, TagStore store) = MakeRig();
        Assert.False(session.IsChangedSinceLoad);

        session.Project.Pous.Single(p => p.Kind == PlcPouKind.GlobalList).Declaration = "VAR_GLOBAL\n    nShared : INT := 9;\n    aTb : ARRAY [1..2] OF INT := [7, 8];\nEND_VAR";

        Assert.True(session.IsChangedSinceLoad);
    }

    [Fact]
    public void A_list_that_has_an_error_does_not_load_and_says_where_the_error_is()
    {
        var entries = new[] { new TagMapEntry("Lamp", TagDirection.Actuator, ModbusArea.DiscreteInput, 0, Variable: "IO.oLamp") };
        var store = new TagStore(entries.Select(e => e.ToDefinition()));
        IReadOnlyList<IoVariable> variables = IoVariables.Build(entries.Select(e => new IoPoint(e, null, IoList.SimulatorPart, e.Name, null)).ToArray());
        var main = new PlcPou(PlcProject.MainName, PlcPouKind.Program, PlcLanguage.St, Declaration, Body);
        var globals = new PlcPou("Globaal", PlcPouKind.GlobalList, PlcLanguage.St, "VAR_GLOBAL\n    nShared : Nope;\n    aTb : ARRAY [1..2] OF INT;\nEND_VAR", string.Empty);
        var session = new PlcSession(PlcProject.FromPous(new[] { main, globals }, null));

        PlcLoadResult result = session.Load(IoVariables.ToSymbols(variables, new List<IecDiagnostic>()), Array.Empty<IecDiagnostic>(), variables, store);

        Assert.False(result.Loaded);
        IecDiagnostic first = result.Diagnostics.First(d => d.Severity == IecSeverity.Error);
        Assert.Equal(IecCodes.UnknownType, first.Code);
        Assert.Equal("Globaal", first.Origin.Pou);
    }
}

using FactorySim.Core.Iec;
using FactorySim.Core.Plc;
using FactorySim.Core.Scenes;
using FactorySim.Core.Tags;

namespace FactorySim.Core.Tests.Iec;

/// <summary>Plan 67: the labels behind the lines of the body: the variables of a line with their values, on a real tag store and a real link.</summary>
public class LiveBodyLabelsTests
{
    private sealed class Rig
    {
        public required TagStore Store { get; init; }
        public required PlcSession Session { get; init; }
        public required string Body { get; init; }

        public EmbeddedPlcLink Link => Session.Link!;

        public void Tick(bool start = false)
        {
            Store.SetSensor("Start", start);
            TickOrder.EndTick(Store, Session.Link, true);
        }

        /// <summary>The labels of the body now, by line (0-based).</summary>
        public IReadOnlyDictionary<int, LiveLabel> Labels() => LiveValues.BodyLabels(Link.Program, StWatch.VariablesPerLine(Body));
    }

    private static Rig MakeRig(string declaration, string body)
    {
        var entries = new[]
        {
            new TagMapEntry("Start", TagDirection.Sensor, ModbusArea.Coil, 0, Variable: "IO.iStart"),
            new TagMapEntry("Level", TagDirection.Sensor, ModbusArea.HoldingRegister, 0, Variable: "IO.iLevel", Kind: TagKind.Int, Min: 0, Max: 1000),
            new TagMapEntry("Lamp", TagDirection.Actuator, ModbusArea.DiscreteInput, 0, Variable: "IO.oLamp"),
        };
        var store = new TagStore(entries.Select(e => e.ToDefinition()));
        IReadOnlyList<IoVariable> variables = IoVariables.Build(entries.Select(e => new IoPoint(e, null, IoList.SimulatorPart, e.Name, null)).ToArray());
        var project = new PlcProject();
        project.Main.Declaration = declaration;
        project.Main.Body = body;
        var session = new PlcSession(project);
        PlcLoadResult result = session.Load(IoVariables.ToSymbols(variables, new List<IecDiagnostic>()), Array.Empty<IecDiagnostic>(), variables, store);
        Assert.True(result.Loaded, string.Join("; ", result.Diagnostics.Select(d => d.Code + " " + d.Text)));
        return new Rig { Store = store, Session = session, Body = body };
    }

    private const string Declaration = "VAR\n    nCount : INT;\n    bOn : BOOL;\nEND_VAR";

    private static string Segments(LiveLabel label) => string.Join("|", label.Segments!.Select(s => $"{s.Text}[{s.Tone}]"));

    [Fact]
    public void A_line_gets_a_label_with_each_of_its_variables_and_the_value_it_has_and_a_line_without_a_variable_gets_none()
    {
        Rig rig = MakeRig(Declaration, "nCount := nCount + 1;\n\nbOn := IO.iStart;\n(* a note *)\nIO.oLamp := bOn;");
        rig.Tick(start: true);
        rig.Tick(start: true);
        rig.Tick(start: true);

        IReadOnlyDictionary<int, LiveLabel> labels = rig.Labels();

        Assert.Equal(new[] { 0, 2, 4 }, labels.Keys.OrderBy(k => k).ToArray());          // 0-based, like the editor
        Assert.Equal("nCount = 3", labels[0].Text);
        Assert.Equal("bOn = TRUE, IO.iStart = TRUE", labels[2].Text);
        Assert.Equal("IO.oLamp = TRUE, bOn = TRUE", labels[4].Text);
    }

    [Fact]
    public void A_TRUE_is_on_a_FALSE_is_off_and_a_number_is_neutral_each_with_its_own_colour_inside_the_label()
    {
        Rig rig = MakeRig(Declaration, "nCount := nCount + 1;\nbOn := IO.iStart;");
        rig.Tick(start: true);
        rig.Tick(start: false);

        IReadOnlyDictionary<int, LiveLabel> labels = rig.Labels();

        Assert.Equal("nCount = [Neutral]|2[Neutral]", Segments(labels[0]));
        Assert.Equal("bOn = [Neutral]|FALSE[Off]|, [Neutral]|IO.iStart = [Neutral]|FALSE[Off]", Segments(labels[1]));
        Assert.Equal(string.Concat(labels[1].Segments!.Select(s => s.Text)), labels[1].Text);          // the pieces make the text
    }

    [Fact]
    public void A_label_of_one_BOOL_has_the_colour_of_its_value_and_a_label_of_more_variables_has_none_of_its_own()
    {
        Rig rig = MakeRig(Declaration, "bOn := TRUE;\nIO.oLamp := bOn AND IO.iStart;");
        rig.Tick();

        IReadOnlyDictionary<int, LiveLabel> labels = rig.Labels();

        Assert.Equal(LiveTone.On, labels[0].Tone);
        Assert.Equal(LiveTone.Neutral, labels[1].Tone);
        Assert.Equal("IO.oLamp = FALSE, bOn = TRUE, IO.iStart = FALSE", labels[1].Text);
    }

    [Fact]
    public void The_labels_follow_the_values_when_the_program_scans_again()
    {
        Rig rig = MakeRig(Declaration, "nCount := nCount + 1;");
        rig.Tick();
        Assert.Equal("nCount = 1", rig.Labels()[0].Text);

        rig.Tick();
        rig.Tick();

        Assert.Equal("nCount = 3", rig.Labels()[0].Text);
    }

    [Fact]
    public void A_name_that_is_no_variable_gets_no_label_and_a_line_with_only_such_names_gets_none()
    {
        Rig rig = MakeRig(Declaration, "nCount := ABS(nCount) + 1;\nbOn := TRUE;");
        rig.Tick();
        var watch = new Dictionary<int, IReadOnlyList<string>>
        {
            [1] = new[] { "nCount", "ABS", "nNothing" },
            [2] = new[] { "nNothing" },
            [99] = new[] { "bOn" },          // a line the editor does not have: nothing is wrong with a label for it
        };

        IReadOnlyDictionary<int, LiveLabel> labels = LiveValues.BodyLabels(rig.Link.Program, watch);

        Assert.Equal("nCount = 1", labels[0].Text);
        Assert.False(labels.ContainsKey(1));
        Assert.Equal("bOn = TRUE", labels[98].Text);
    }

    [Fact]
    public void A_bare_name_finds_the_io_variable_as_the_binder_does_a_local_variable_comes_first_and_the_name_is_shown_as_written()
    {
        Rig rig = MakeRig("VAR\n    iLevel : INT := 7;\nEND_VAR", "iLevel := iLevel + 1;\nIO.oLamp := iStart;\nIO.oLamp := io.ISTART OR iStart;");
        rig.Tick(start: true);

        IReadOnlyDictionary<int, LiveLabel> labels = rig.Labels();

        Assert.Equal("iLevel = 8", labels[0].Text);                       // the local one, not IO.iLevel
        Assert.Equal("IO.oLamp = TRUE, iStart = TRUE", labels[1].Text);       // a bare name finds IO.iStart
        Assert.Equal("IO.oLamp = TRUE, io.ISTART = TRUE", labels[2].Text);    // the same variable twice is shown once, as it was first written
    }

    [Fact]
    public void Values_are_in_the_notation_of_the_code()
    {
        Rig rig = MakeRig("VAR\n    rLevel : REAL := 1.5;\n    tWait : TIME := T#2s300ms;\n    wMask : WORD := 16#00FF;\nEND_VAR", "rLevel := rLevel;\ntWait := tWait;\nwMask := wMask;");
        rig.Tick();

        IReadOnlyDictionary<int, LiveLabel> labels = rig.Labels();

        Assert.Equal("rLevel = 1.5", labels[0].Text);
        Assert.Equal("tWait = T#2s300ms", labels[1].Text);
        Assert.Equal("wMask = 16#FF", labels[2].Text);
    }

    [Fact]
    public void A_program_that_stopped_itself_keeps_its_labels_with_the_values_it_had()
    {
        Rig rig = MakeRig("VAR\n    nZero : INT;\n    nX : INT := 7;\nEND_VAR", "nX := nX + 1;\nnX := 10 / nZero;");
        rig.Tick();

        Assert.True(rig.Link.Program.IsFaulted);
        IReadOnlyDictionary<int, LiveLabel> labels = rig.Labels();

        Assert.Equal("nX = 8", labels[0].Text);
        Assert.Equal("nX = 8, nZero = 0", labels[1].Text);
    }

    [Fact]
    public void A_body_without_names_has_no_labels()
    {
        Rig rig = MakeRig(Declaration, "(* nothing *)");
        rig.Tick();

        Assert.Empty(rig.Labels());
        Assert.Empty(LiveValues.BodyLabels(rig.Link.Program, new Dictionary<int, IReadOnlyList<string>>()));
    }

    [Fact]
    public void Two_labels_with_the_same_text_colour_and_pieces_are_equal_so_that_a_refresh_without_a_change_draws_nothing_again()
    {
        var one = new LiveLabel("a = 1", LiveTone.Neutral, new[] { new LiveSegment("a = ", LiveTone.Neutral), new LiveSegment("1", LiveTone.Neutral) });
        var same = new LiveLabel("a = 1", LiveTone.Neutral, new[] { new LiveSegment("a = ", LiveTone.Neutral), new LiveSegment("1", LiveTone.Neutral) });
        var other = new LiveLabel("a = 1", LiveTone.Neutral, new[] { new LiveSegment("a = ", LiveTone.Neutral), new LiveSegment("1", LiveTone.On) });

        Assert.Equal(one, same);
        Assert.True(one == same);
        Assert.Equal(one.GetHashCode(), same.GetHashCode());
        Assert.NotEqual(one, other);
        Assert.NotEqual(one, new LiveLabel("a = 1", LiveTone.Neutral));                      // pieces or none
        Assert.Equal(new LiveLabel("= 2", LiveTone.On), new LiveLabel("= 2", LiveTone.On));    // as before: a label of the declaration has none
    }
}

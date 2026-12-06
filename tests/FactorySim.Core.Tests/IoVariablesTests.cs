using FactorySim.Core.Iec;
using FactorySim.Core.Scenes;
using FactorySim.Core.Tags;
using Xunit;

namespace FactorySim.Core.Tests;

/// <summary>Plan 58: the tags of a scene as I/O variables for the built-in PLC.</summary>
public class IoVariablesTests
{
    private static readonly AssetCatalog Catalog =
        AssetCatalog.FromJson(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "catalog.json")));

    private static IReadOnlyList<IoPoint> MvpPoints(out Scene scene)
    {
        scene = Scene.FromJson(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "mvp_sorting.fsscene.json")));
        return IoList.Build(scene, Catalog, SceneTags.Build(scene, Catalog));
    }

    private static IoPoint Point(string name, TagDirection direction, string? variable, TagKind? kind = null, string? itemId = null, string signal = "")
    {
        var entry = new TagMapEntry(name, direction, direction == TagDirection.Sensor ? ModbusArea.Coil : ModbusArea.DiscreteInput, 0, Variable: variable, Kind: kind);
        return new IoPoint(entry, itemId, itemId ?? IoList.SimulatorPart, signal, null);
    }

    [Fact]
    public void Build_gives_one_variable_per_tag_with_the_names_of_the_tag_map_and_the_gvl_export()
    {
        IReadOnlyList<IoPoint> points = MvpPoints(out Scene scene);

        IReadOnlyList<IoVariable> variables = IoVariables.Build(points);

        Assert.Equal(points.Count, variables.Count);
        Assert.All(variables, v => Assert.Equal("IO", v.Gvl));
        Assert.All(variables, v => Assert.Null(v.Error));
        string text = GvlExport.ToSt(points, scene.Name);
        foreach (IoVariable v in variables)
        {
            Assert.Contains("    " + v.Name + " ", text);
        }

        // Inputs of the PLC (sensors) first, as in the export.
        int firstActuator = variables.ToList().FindIndex(v => !v.IsInput);
        Assert.True(variables.Take(firstActuator).All(v => v.IsInput));
        Assert.True(variables.Skip(firstActuator).All(v => !v.IsInput));
    }

    [Fact]
    public void A_name_from_the_tag_map_stays_as_it_is_with_or_without_the_list_name()
    {
        IReadOnlyList<IoVariable> variables = IoVariables.Build(new[]
        {
            Point("Start", TagDirection.Sensor, "IO.iStart"),
            Point("Lamp", TagDirection.Actuator, "oLamp"),
        });

        Assert.Equal("iStart", variables[0].Name);
        Assert.Equal("IO", variables[0].Gvl);
        Assert.Equal("oLamp", variables[1].Name);
        Assert.Equal("IO.oLamp", variables[1].FullName);
    }

    [Fact]
    public void A_name_in_another_list_keeps_that_list()
    {
        IoVariable variable = IoVariables.Build(new[] { Point("Start", TagDirection.Sensor, "Cell.iStart") }).Single();

        Assert.Equal("Cell", variable.Gvl);
        Assert.Equal("iStart", variable.Name);
    }

    [Fact]
    public void A_tag_without_a_variable_gets_a_name_from_its_tag_name_and_a_clash_gets_a_number()
    {
        IReadOnlyList<IoVariable> variables = IoVariables.Build(new[]
        {
            Point("belt back", TagDirection.Sensor, null),
            Point("Belt-Back", TagDirection.Sensor, "IO.IBeltBack"),
        });

        Assert.Equal("iBeltBack", variables[0].Name);
        Assert.Equal("IBeltBack2", variables[1].Name);
    }

    [Theory]
    [InlineData("IO.IF")]
    [InlineData("IO.1abc")]
    [InlineData("IO.a b")]
    public void A_name_that_is_no_iec_name_or_is_a_keyword_gives_an_error_on_that_variable(string variable)
    {
        IoVariable result = IoVariables.Build(new[] { Point("X", TagDirection.Sensor, variable) }).Single();

        Assert.False(string.IsNullOrEmpty(result.Error));
    }

    [Fact]
    public void An_invalid_variable_is_reported_by_the_symbols_and_left_out()
    {
        IReadOnlyList<IoVariable> variables = IoVariables.Build(new[]
        {
            Point("X", TagDirection.Sensor, "IO.IF"),
            Point("Y", TagDirection.Actuator, "IO.oY"),
        });
        var diagnostics = new List<IecDiagnostic>();

        IReadOnlyList<ExternalSymbol> symbols = IoVariables.ToSymbols(variables, diagnostics);

        Assert.Single(symbols);
        Assert.Equal("IO.oY", symbols[0].FullName);
        Assert.Equal(IecCodes.IoVariableInvalid, Assert.Single(diagnostics).Code);
    }

    [Fact]
    public void An_int_tag_is_an_int_variable_and_a_bool_tag_a_bool()
    {
        IReadOnlyList<IoVariable> variables = IoVariables.Build(new[]
        {
            Point("Speed", TagDirection.Actuator, "IO.oSpeed", TagKind.Int),
            Point("Lamp", TagDirection.Actuator, "IO.oLamp"),
        });
        IReadOnlyList<ExternalSymbol> symbols = IoVariables.ToSymbols(variables, new List<IecDiagnostic>());

        Assert.Equal("INT", variables.Single(v => v.Name == "oSpeed").Type);
        Assert.Equal("BOOL", variables.Single(v => v.Name == "oLamp").Type);
        Assert.Equal(IecType.Int, symbols.Single(s => s.Name == "oSpeed").Type);
        Assert.Equal(IecType.Bool, symbols.Single(s => s.Name == "oLamp").Type);
    }

    private static BindResult BindWith(IReadOnlyList<ExternalSymbol> symbols, string body)
    {
        StParseResult<StUnit> parsed = StParser.ParseUnit("PROGRAM P\n" + body + "\nEND_PROGRAM");
        Assert.Empty(parsed.Diagnostics);
        return IecBinder.Bind(parsed.Value, symbols);
    }

    private static IReadOnlyList<ExternalSymbol> Symbols() => IoVariables.ToSymbols(
        IoVariables.Build(new[]
        {
            Point("Start", TagDirection.Sensor, "IO.iStart"),
            Point("Lamp", TagDirection.Actuator, "IO.oLamp"),
            Point("Speed", TagDirection.Actuator, "IO.oSpeed", TagKind.Int),
        }),
        new List<IecDiagnostic>());

    [Fact]
    public void A_program_binds_on_the_io_variables_with_and_without_the_list_name()
    {
        BindResult result = BindWith(Symbols(), "IO.oLamp := IO.iStart;\noLamp := iStart;\nIO.oSpeed := 5;");

        Assert.DoesNotContain(result.Diagnostics, d => d.Severity == IecSeverity.Error);
    }

    [Fact]
    public void Writing_an_input_is_an_error()
    {
        BindResult result = BindWith(Symbols(), "IO.iStart := TRUE;");
        BindResult bare = BindWith(Symbols(), "iStart := TRUE;");

        Assert.Contains(result.Diagnostics, d => d.Code == IecCodes.InputWritten);
        Assert.Contains(bare.Diagnostics, d => d.Code == IecCodes.InputWritten);
        Assert.True(result.HasErrors);
    }

    [Fact]
    public void The_image_moves_values_between_the_tag_store_and_the_program_and_remembers_what_was_clipped()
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
        BindResult bound = BindWith(
            IoVariables.ToSymbols(variables, new List<IecDiagnostic>()),
            "IO.oLamp := IO.iStart;\nIO.oSpeed := IO.iLevel * 10;");
        PlcProgram program = PlcProgram.From(bound);
        var image = new IoProcessImage(store, variables, program.Slots);

        store.SetSensor("Start", true);
        store.SetSensorNumber("Level", 25);
        store.EndTick();
        program.Scan(image);
        store.EndTick();

        Assert.True(store.GetActuator("Lamp"));
        Assert.Equal(100, store.GetActuatorNumber("Speed"));
        Assert.Contains("IO.oSpeed", image.Clipped);
        Assert.DoesNotContain("IO.oLamp", image.Clipped);

        store.SetSensorNumber("Level", 3);
        store.EndTick();
        program.Scan(image);
        store.EndTick();

        Assert.Equal(30, store.GetActuatorNumber("Speed"));
        Assert.DoesNotContain("IO.oSpeed", image.Clipped);
    }

    // ---- Diff ----

    private static IoPoint Owned(string name, string itemId, string signal, TagKind? kind = null, TagDirection direction = TagDirection.Sensor) =>
        Point(name, direction, "IO." + name, kind, itemId, signal);

    [Fact]
    public void Diff_finds_a_new_a_removed_and_an_unchanged_variable()
    {
        IReadOnlyList<IoVariable> old = IoVariables.Build(new[] { Owned("iA", "a", "back"), Owned("iB", "b", "back") });
        IReadOnlyList<IoVariable> now = IoVariables.Build(new[] { Owned("iA", "a", "back"), Owned("iC", "c", "back") });

        IoDiff diff = IoVariables.Diff(old, now);

        Assert.Equal(new[] { "iC" }, diff.Added.Select(v => v.Name));
        Assert.Equal(new[] { "iB" }, diff.Removed.Select(v => v.Name));
        Assert.Empty(diff.Renamed);
        Assert.Empty(diff.TypeChanged);
    }

    [Fact]
    public void Diff_finds_a_rename_by_item_and_signal()
    {
        IReadOnlyList<IoVariable> old = IoVariables.Build(new[] { Owned("iA", "a", "back") });
        IReadOnlyList<IoVariable> now = IoVariables.Build(new[] { Point("iA2", TagDirection.Sensor, "IO.iNew", null, "a", "back") });

        IoDiff diff = IoVariables.Diff(old, now);

        (IoVariable from, IoVariable to) = Assert.Single(diff.Renamed);
        Assert.Equal("iA", from.Name);
        Assert.Equal("iNew", to.Name);
        Assert.Empty(diff.Added);
        Assert.Empty(diff.Removed);
    }

    [Fact]
    public void Diff_finds_a_tag_that_goes_from_bool_to_int()
    {
        IReadOnlyList<IoVariable> old = IoVariables.Build(new[] { Owned("oV", "a", "speed", null, TagDirection.Actuator) });
        IReadOnlyList<IoVariable> now = IoVariables.Build(new[] { Owned("oV", "a", "speed", TagKind.Int, TagDirection.Actuator) });

        IoDiff diff = IoVariables.Diff(old, now);

        (IoVariable from, IoVariable to) = Assert.Single(diff.TypeChanged);
        Assert.Equal("BOOL", from.Type);
        Assert.Equal("INT", to.Type);
        Assert.Empty(diff.Added);
        Assert.Empty(diff.Removed);
        Assert.Empty(diff.Renamed);
    }

    [Fact]
    public void Diff_matches_tags_without_an_item_by_name_only()
    {
        IReadOnlyList<IoVariable> old = IoVariables.Build(new[] { Point("Run", TagDirection.Sensor, "IO.iRun"), Point("Gone", TagDirection.Sensor, "IO.iGone") });
        IReadOnlyList<IoVariable> now = IoVariables.Build(new[] { Point("Run", TagDirection.Sensor, "IO.iRun"), Point("Fresh", TagDirection.Sensor, "IO.iFresh") });

        IoDiff diff = IoVariables.Diff(old, now);

        Assert.Equal(new[] { "iFresh" }, diff.Added.Select(v => v.Name));
        Assert.Equal(new[] { "iGone" }, diff.Removed.Select(v => v.Name));
        Assert.Empty(diff.Renamed);
    }
}

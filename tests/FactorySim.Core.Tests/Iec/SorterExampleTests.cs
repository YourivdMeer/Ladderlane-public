using FactorySim.Core.Iec;
using FactorySim.Core.Plc;
using FactorySim.Core.Scenes;
using FactorySim.Core.Tags;
using Xunit;

namespace FactorySim.Core.Tests.Iec;

/// <summary>Plan 60: the example program <c>sorteren.st</c>, and its English twin <c>sorting.st</c>, bind on the tags of the MVP scene and sort like the test PLC.</summary>
public class SorterExampleTests
{
    private static string RepoFile(params string[] parts)
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "FactorySim.sln")))
        {
            directory = directory.Parent;
        }

        Assert.NotNull(directory);
        return Path.Combine(new[] { directory!.FullName }.Concat(parts).ToArray());
    }

    public static TheoryData<string> Sorters => new() { "nl/sorteren.st", "en/sorting.st" };

    private static (TagStore Store, EmbeddedPlcLink Link, PlcProgram Program) Build(string sorter)
    {
        var catalog = AssetCatalog.FromJson(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "catalog.json")));
        Scene scene = Scene.FromJson(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "mvp_sorting.fsscene.json")));
        IReadOnlyList<TagMapEntry> entries = SceneTags.Build(scene, catalog);
        var store = new TagStore(new TagMap(entries).ToDefinitions());
        IReadOnlyList<IoVariable> variables = IoVariables.Build(IoList.Build(scene, catalog, entries));
        var diagnostics = new List<IecDiagnostic>();
        var symbols = IoVariables.ToSymbols(variables, diagnostics);
        string source = File.ReadAllText(RepoFile("src", "FactorySim.App", "plc", "voorbeelden", sorter));
        StParseResult<StUnit> parsed = StParser.ParseUnit(source);
        Assert.Empty(parsed.Diagnostics);
        BindResult bound = IecBinder.Bind(parsed.Value, symbols);
        Assert.Empty(diagnostics);
        Assert.Empty(bound.Diagnostics);
        PlcProgram program = PlcProgram.From(bound);
        var link = new EmbeddedPlcLink(program, new IoProcessImage(store, variables, program.Slots));
        link.Start();
        return (store, link, program);
    }

    [Theory]
    [InlineData("nl/sorteren.st", "Sorteren")]
    [InlineData("en/sorting.st", "Sorting")]
    public void The_example_binds_without_a_message_on_the_tags_of_the_mvp_scene(string sorter, string name)
    {
        (_, _, PlcProgram program) = Build(sorter);

        Assert.Equal(name, program.Name);
    }

    [Theory]
    [MemberData(nameof(Sorters))]
    public void Start_runs_the_line_and_stop_halts_the_belt_in_the_same_tick(string sorter)
    {
        (TagStore store, EmbeddedPlcLink link, _) = Build(sorter);
        store.SetSensor("Sim running", true);

        store.SetSensor("Start button", true);
        TickOrder.EndTick(store, link, true);
        Assert.True(store.GetActuator("Conveyor"));
        Assert.True(store.GetActuator("Emitter"));
        Assert.True(store.GetActuator("Run lamp"));

        store.SetSensor("Start button", false);
        store.SetSensor("Stop button", true);
        TickOrder.EndTick(store, link, true);
        Assert.False(store.GetActuator("Conveyor"));
        Assert.False(store.GetActuator("Run lamp"));
    }

    [Theory]
    [MemberData(nameof(Sorters))]
    public void A_high_box_is_pushed_once_and_counted(string sorter)
    {
        (TagStore store, EmbeddedPlcLink link, PlcProgram program) = Build(sorter);
        store.SetSensor("Sim running", true);
        store.SetSensor("Pusher back", true);
        store.SetSensor("Start button", true);
        TickOrder.EndTick(store, link, true);
        store.SetSensor("Start button", false);

        store.SetSensor("At pusher", true);
        store.SetSensor("High box", true);
        TickOrder.EndTick(store, link, true);
        Assert.True(store.GetActuator("Pusher"));
        Assert.False(store.GetActuator("Conveyor"));

        store.SetSensor("Pusher back", false);
        store.SetSensor("Pusher front", true);
        TickOrder.EndTick(store, link, true);
        Assert.False(store.GetActuator("Pusher"));
        Assert.Equal(1L, program.Get("nSorted"));

        store.SetSensor("Pusher front", false);
        store.SetSensor("Pusher back", true);
        store.SetSensor("At pusher", false);
        store.SetSensor("High box", false);
        TickOrder.EndTick(store, link, true);
        Assert.True(store.GetActuator("Conveyor"));
        Assert.Equal(1L, program.Get("nSorted"));
    }
}

using FactorySim.Core.Scenes;
using FactorySim.Core.Tags;

namespace FactorySim.Core.Tests;

/// <summary>Plan 42: the three fixed simulator tags (Start button, Stop button, Run lamp) are optional per scene.</summary>
public class PanelFixedTests
{
    private static readonly AssetCatalog Catalog =
        AssetCatalog.FromJson(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "catalog.json")));

    private static string SceneText(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, name + ".fsscene.json"));

    private static readonly string[] Fixed = { SceneTags.StartButton, SceneTags.StopButton, SceneTags.RunLamp };

    [Theory]
    [InlineData("mvp_sorting")]
    [InlineData("assembly_line")]
    public void Shipped_scenes_keep_the_fixed_tags_and_their_addresses(string name)
    {
        Scene scene = Scene.FromJson(SceneText(name));

        Assert.True(scene.PanelFixed);
        IReadOnlyList<TagMapEntry> built = SceneTags.Build(scene, Catalog);
        Assert.Equal(scene.Tags, built);
        Assert.All(Fixed, tag => Assert.Contains(built, entry => entry.Name == tag));
    }

    [Theory]
    [InlineData("mvp_sorting")]
    [InlineData("assembly_line")]
    public void A_file_without_a_panel_field_saves_without_one(string name)
    {
        Scene scene = Scene.FromJson(SceneText(name));

        Assert.DoesNotContain("\"panel\"", SceneSerializer.ToJson(scene));
        string saved = SceneSerializer.ToJson(scene);
        Assert.Equal(saved, SceneSerializer.ToJson(Scene.FromJson(saved)));
    }

    [Fact]
    public void A_scene_starts_with_the_fixed_tags_on()
    {
        var scene = new Scene();

        Assert.True(scene.PanelFixed);
        Assert.Contains(SceneTags.Build(scene, Catalog), entry => entry.Name == SceneTags.StartButton);
    }

    [Fact]
    public void With_the_box_off_the_three_tags_are_gone_and_nothing_else_moves()
    {
        Scene scene = Scene.FromJson(SceneText("mvp_sorting"));
        scene.Tags.Clear();
        scene.Tags.AddRange(SceneTags.Build(scene, Catalog));
        var before = scene.Tags.Where(tag => !Fixed.Contains(tag.Name)).ToDictionary(tag => tag.Name);

        Assert.Null(scene.SetPanelFixed(false, Catalog));
        IReadOnlyList<TagMapEntry> after = SceneTags.Build(scene, Catalog);

        Assert.DoesNotContain(after, entry => Fixed.Contains(entry.Name));
        Assert.Contains(after, entry => entry.Name == SceneTags.SimRunning);
        foreach (TagMapEntry entry in after)
        {
            Assert.Equal(before[entry.Name], entry);
        }
    }

    [Fact]
    public void A_freed_name_is_usable_and_gets_the_lowest_free_address()
    {
        Scene scene = Scene.FromJson(SceneText("mvp_sorting"));
        Assert.Null(scene.SetPanelFixed(false, Catalog));
        SceneItem button = scene.Add(Catalog.Get("push_button_green"), 0, 3);
        scene.Rename(button.Id, "Start button");
        scene.Tags.Clear();
        scene.Tags.AddRange(SceneTags.Build(scene, Catalog));

        TagMapEntry entry = scene.Tags.Single(tag => tag.Name == "Start button");
        Assert.Equal("IO.iStartButton", entry.Variable);
    }

    [Fact]
    public void With_the_box_on_a_part_may_not_take_a_fixed_name()
    {
        Scene scene = Scene.FromJson(SceneText("mvp_sorting"));
        SceneItem button = scene.Add(Catalog.Get("push_button_green"), 0, 3);
        scene.Rename(button.Id, "Run lamp");

        Assert.Throws<SceneException>(() => SceneTags.Build(scene, Catalog));
    }

    [Fact]
    public void Switching_the_box_on_refuses_while_a_part_has_a_fixed_name()
    {
        Scene scene = new Scene();
        Assert.Null(scene.SetPanelFixed(false, Catalog));
        SceneItem lamp = scene.Add(Catalog.Get("push_button_green"), 0, 0);
        scene.Rename(lamp.Id, "Run lamp");

        string? error = scene.SetPanelFixed(true, Catalog);

        Assert.NotNull(error);
        Assert.Contains("Run lamp", error);
        Assert.False(scene.PanelFixed);
    }

    [Fact]
    public void The_box_survives_saving_and_opening()
    {
        var scene = new Scene();
        Assert.Null(scene.SetPanelFixed(false, Catalog));

        string json = SceneSerializer.ToJson(scene);
        Scene again = Scene.FromJson(json);

        Assert.Contains("\"fixed\": false", json);
        Assert.False(again.PanelFixed);
        Assert.Null(again.SetPanelFixed(true, Catalog));
        Assert.DoesNotContain("\"panel\"", SceneSerializer.ToJson(again));
    }

    [Fact]
    public void Problems_does_not_reserve_the_fixed_names_when_the_box_is_off()
    {
        var scene = new Scene();
        Assert.Null(scene.SetPanelFixed(false, Catalog));
        SceneItem button = scene.Add(Catalog.Get("push_button_green"), 0, 0);
        scene.Rename(button.Id, "Start button");

        Assert.DoesNotContain(SceneTags.Problems(scene, Catalog), problem => problem.Contains("Start button"));
    }
}

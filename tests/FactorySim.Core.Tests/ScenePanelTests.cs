using FactorySim.Core.Scenes;
using FactorySim.Core.Tags;

namespace FactorySim.Core.Tests;

/// <summary>Plan 42: the elements of the operator panel.</summary>
public class ScenePanelTests
{
    private static readonly AssetCatalog Catalog =
        AssetCatalog.FromJson(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "catalog.json")));

    private static string SceneText(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, name + ".fsscene.json"));

    private static Scene Empty()
    {
        var scene = new Scene();
        Assert.Null(scene.SetPanelFixed(false, Catalog));
        return scene;
    }

    private static PanelElement Add(Scene scene, PanelElementKind kind, int row = 0, int index = 99)
    {
        Assert.Null(scene.AddPanelElement(row, index, kind, Catalog, out PanelElement? added));
        return added!;
    }

    private static TagMapEntry Tag(Scene scene, string name) =>
        SceneTags.Build(scene, Catalog).Single(entry => entry.Name == name);

    [Theory]
    [InlineData(PanelElementKind.Button, TagDirection.Sensor, false)]
    [InlineData(PanelElementKind.Switch, TagDirection.Sensor, false)]
    [InlineData(PanelElementKind.Estop, TagDirection.Sensor, false)]
    [InlineData(PanelElementKind.Lamp, TagDirection.Actuator, false)]
    [InlineData(PanelElementKind.Knob, TagDirection.Sensor, true)]
    [InlineData(PanelElementKind.Display, TagDirection.Actuator, true)]
    public void Each_kind_gives_its_tag(PanelElementKind kind, TagDirection direction, bool analog)
    {
        Scene scene = Empty();
        PanelElement element = Add(scene, kind, 0, 0);

        TagMapEntry entry = Tag(scene, element.Name);

        Assert.Equal(direction, entry.Direction);
        Assert.Equal(analog, entry.IsAnalog);
        if (kind == PanelElementKind.Knob)
        {
            Assert.Equal(0, entry.Min ?? 0);
            Assert.Equal(KnobLogic.Maximum, entry.Max);
        }
    }

    [Fact]
    public void New_elements_get_free_names_and_the_lowest_free_address()
    {
        Scene scene = Empty();
        PanelElement a = Add(scene, PanelElementKind.Button);
        PanelElement b = Add(scene, PanelElementKind.Button);
        scene.Tags.AddRange(SceneTags.Build(scene, Catalog));
        var before = scene.Tags.ToDictionary(tag => tag.Name);

        PanelElement c = Add(scene, PanelElementKind.Switch);

        Assert.Equal(new[] { "Knop 1", "Knop 2", "Schakelaar 1" }, new[] { a.Name, b.Name, c.Name });
        IReadOnlyList<TagMapEntry> after = SceneTags.Build(scene, Catalog);
        foreach ((string name, TagMapEntry entry) in before)
        {
            Assert.Equal(entry, after.Single(tag => tag.Name == name));
        }
    }

    [Fact]
    public void Moving_to_another_row_changes_no_tag_and_no_address()
    {
        Scene scene = Empty();
        Add(scene, PanelElementKind.Button, 0, 0);
        PanelElement second = Add(scene, PanelElementKind.Switch, 1, 0);
        scene.Tags.AddRange(SceneTags.Build(scene, Catalog));
        IReadOnlyList<TagMapEntry> before = SceneTags.Build(scene, Catalog);

        Assert.Null(scene.MovePanelElement(second.Id, 0, 0, Catalog));

        Assert.Equal(before, SceneTags.Build(scene, Catalog));
        Assert.Single(scene.Panel.Rows);
        Assert.Equal(second.Id, scene.Panel.Rows[0][0].Id);
    }

    [Fact]
    public void Moving_inside_one_row_counts_the_index_after_the_element_left()
    {
        Scene scene = Empty();
        PanelElement a = Add(scene, PanelElementKind.Button);
        PanelElement b = Add(scene, PanelElementKind.Button);
        PanelElement c = Add(scene, PanelElementKind.Button);

        Assert.Null(scene.MovePanelElement(a.Id, 0, 2, Catalog));

        Assert.Equal(new[] { b.Id, c.Id, a.Id }, scene.Panel.Rows[0].Select(element => element.Id));
    }

    [Fact]
    public void A_row_that_becomes_empty_disappears()
    {
        Scene scene = Empty();
        PanelElement a = Add(scene, PanelElementKind.Button, 0, 0);
        Add(scene, PanelElementKind.Button, 1, 0);

        Assert.Null(scene.RemovePanelElement(a.Id, Catalog));

        Assert.Single(scene.Panel.Rows);
    }

    [Fact]
    public void Names_must_be_unique_and_not_empty()
    {
        Scene scene = Empty();
        SceneItem part = scene.Add(Catalog.Get("push_button_green"), 0, 0);
        scene.Rename(part.Id, "Pomp");
        PanelElement a = Add(scene, PanelElementKind.Button);
        PanelElement b = Add(scene, PanelElementKind.Switch);

        Assert.NotNull(scene.RenamePanelElement(b.Id, a.Name, Catalog));
        Assert.NotNull(scene.RenamePanelElement(b.Id, "Pomp", Catalog));
        Assert.NotNull(scene.RenamePanelElement(b.Id, "  ", Catalog));
        Assert.NotNull(scene.RenamePanelElement(b.Id, SceneTags.SimRunning, Catalog));
        Assert.Equal("Schakelaar 1", scene.Panel.Find(b.Id)!.Name);
        Assert.Null(scene.RenamePanelElement(b.Id, "Auto", Catalog));
        Assert.Equal("Auto", scene.Panel.Find(b.Id)!.Name);
    }

    [Fact]
    public void A_part_may_not_take_the_name_of_an_element()
    {
        Scene scene = Empty();
        PanelElement a = Add(scene, PanelElementKind.Button);
        SceneItem part = scene.Add(Catalog.Get("push_button_green"), 0, 0);
        scene.Rename(part.Id, a.Name);

        Assert.Throws<SceneException>(() => SceneTags.Build(scene, Catalog));
        Assert.Contains(SceneTags.Problems(scene, Catalog), problem => problem.Contains(a.Name));
    }

    [Fact]
    public void The_limits_are_8_rows_and_12_elements_per_row()
    {
        Scene scene = Empty();
        for (int i = 0; i < ScenePanel.MaxPerRow; i++)
        {
            Add(scene, PanelElementKind.Lamp, 0, i);
        }

        Assert.NotNull(scene.AddPanelElement(0, 0, PanelElementKind.Lamp, Catalog, out PanelElement? none));
        Assert.Null(none);
        Assert.Equal(ScenePanel.MaxPerRow, scene.Panel.Rows[0].Count);

        for (int row = 1; row < ScenePanel.MaxRows; row++)
        {
            Add(scene, PanelElementKind.Lamp, row, 0);
        }

        Assert.NotNull(scene.AddPanelElement(ScenePanel.MaxRows, 0, PanelElementKind.Lamp, Catalog, out _));
        Assert.NotNull(scene.AddPanelRow());
        Assert.Equal(ScenePanel.MaxRows, scene.Panel.Rows.Count);
    }

    [Fact]
    public void A_full_row_refuses_a_move_into_it_and_changes_nothing()
    {
        Scene scene = Empty();
        for (int i = 0; i < ScenePanel.MaxPerRow; i++)
        {
            Add(scene, PanelElementKind.Lamp, 0, i);
        }

        PanelElement other = Add(scene, PanelElementKind.Button, 1, 0);

        Assert.NotNull(scene.MovePanelElement(other.Id, 0, 0, Catalog));
        Assert.Equal(2, scene.Panel.Rows.Count);
        Assert.Equal(other.Id, scene.Panel.Rows[1][0].Id);
    }

    [Fact]
    public void Settings_follow_the_kind()
    {
        Scene scene = Empty();
        PanelElement button = Add(scene, PanelElementKind.Button);
        PanelElement knob = Add(scene, PanelElementKind.Knob);
        PanelElement display = Add(scene, PanelElementKind.Display);
        PanelElement estop = Add(scene, PanelElementKind.Estop);

        Assert.Null(scene.SetPanelElementColor(button.Id, PanelColors.Red, Catalog));
        Assert.NotNull(scene.SetPanelElementColor(button.Id, "pink", Catalog));
        Assert.NotNull(scene.SetPanelElementColor(estop.Id, PanelColors.Blue, Catalog));
        Assert.Null(scene.SetPanelElementStart(knob.Id, 5000, Catalog));
        Assert.NotNull(scene.SetPanelElementStart(button.Id, 5, Catalog));
        Assert.Null(scene.SetPanelElementDecimals(display.Id, 2, Catalog));
        Assert.NotNull(scene.SetPanelElementDecimals(knob.Id, 2, Catalog));

        Assert.Equal(PanelColors.Red, scene.Panel.Find(button.Id)!.EffectiveColor);
        Assert.Equal(KnobLogic.Maximum, scene.Panel.Find(knob.Id)!.Start);
        Assert.Equal(2, scene.Panel.Find(display.Id)!.Decimals);
        Assert.Equal(PanelColors.Red, scene.Panel.Find(estop.Id)!.EffectiveColor);
    }

    [Fact]
    public void A_label_follows_the_name_until_it_is_set()
    {
        Scene scene = Empty();
        PanelElement a = Add(scene, PanelElementKind.Button);
        Assert.Equal("Knop 1", a.DisplayLabel);

        Assert.Null(scene.RenamePanelElement(a.Id, "Start", Catalog));
        Assert.Equal("Start", scene.Panel.Find(a.Id)!.DisplayLabel);
        Assert.Null(scene.SetPanelElementLabel(a.Id, "Aan", Catalog));
        Assert.Equal("Aan", scene.Panel.Find(a.Id)!.DisplayLabel);
    }

    [Fact]
    public void Switching_the_fixed_tags_on_refuses_while_an_element_has_one_of_the_names()
    {
        Scene scene = Empty();
        PanelElement lamp = Add(scene, PanelElementKind.Lamp);
        Assert.Null(scene.RenamePanelElement(lamp.Id, "Run lamp", Catalog));

        string? error = scene.SetPanelFixed(true, Catalog);

        Assert.NotNull(error);
        Assert.Contains("Run lamp", error);
        Assert.False(scene.PanelFixed);
        Assert.Equal("Run lamp", scene.Panel.Find(lamp.Id)!.Name);
    }

    [Fact]
    public void An_element_cannot_take_a_fixed_name_while_the_fixed_tags_are_on()
    {
        var scene = new Scene();
        PanelElement lamp = Add(scene, PanelElementKind.Lamp);

        Assert.NotNull(scene.RenamePanelElement(lamp.Id, "Start button", Catalog));
        Assert.Equal("Lamp 1", scene.Panel.Find(lamp.Id)!.Name);
    }

    [Fact]
    public void The_panel_survives_saving_and_opening_without_default_fields()
    {
        Scene scene = Empty();
        Add(scene, PanelElementKind.Button, 0, 0);
        PanelElement knob = Add(scene, PanelElementKind.Knob, 1, 0);
        Assert.Null(scene.SetPanelElementStart(knob.Id, 500, Catalog));
        PanelElement lamp = Add(scene, PanelElementKind.Lamp, 1, 1);
        Assert.Null(scene.SetPanelElementColor(lamp.Id, PanelColors.Yellow, Catalog));
        Assert.Null(scene.AddPanelRow());

        string json = SceneSerializer.ToJson(scene);
        Scene again = Scene.FromJson(json);

        Assert.Equal(json, SceneSerializer.ToJson(again));
        Assert.Equal(2, again.Panel.Rows.Count);
        Assert.Equal(500, again.Panel.Find(knob.Id)!.Start);
        Assert.Equal(PanelColors.Yellow, again.Panel.Find(lamp.Id)!.EffectiveColor);
        Assert.DoesNotContain("\"decimals\"", json);
        Assert.DoesNotContain("\"label\"", json);
    }

    [Fact]
    public void A_scene_with_the_fixed_tags_and_a_panel_writes_only_the_rows()
    {
        var scene = new Scene();
        Add(scene, PanelElementKind.Button);

        string json = SceneSerializer.ToJson(scene);

        Assert.Contains("\"panel\"", json);
        Assert.DoesNotContain("\"fixed\"", json);
    }

    [Fact]
    public void An_unknown_kind_or_a_double_name_is_an_error()
    {
        string unknown = "{\"format\":\"factorysim-scene\",\"version\":1,\"name\":\"x\",\"items\":[],\"tags\":[],"
            + "\"panel\":{\"rows\":[[{\"id\":\"p1\",\"kind\":\"wheel\",\"name\":\"A\"}]]}}";
        string twice = "{\"format\":\"factorysim-scene\",\"version\":1,\"name\":\"x\",\"items\":[],\"tags\":[],"
            + "\"panel\":{\"rows\":[[{\"id\":\"p1\",\"kind\":\"lamp\",\"name\":\"A\"},{\"id\":\"p2\",\"kind\":\"lamp\",\"name\":\"A\"}]]}}";

        Assert.Throws<SceneException>(() => Scene.FromJson(unknown));
        Assert.Throws<SceneException>(() => Scene.FromJson(twice));
    }

    [Fact]
    public void The_io_list_and_the_gvl_name_the_elements()
    {
        Scene scene = Empty();
        PanelElement button = Add(scene, PanelElementKind.Button);
        scene.Tags.AddRange(SceneTags.Build(scene, Catalog));

        IReadOnlyList<IoPoint> points = IoList.Build(scene, Catalog, scene.Tags);

        IoPoint point = points.Single(p => p.Tag.Name == button.Name);
        Assert.Equal(IoList.PanelPart, point.Part);
        Assert.Contains(button.Name, GvlExport.ToSt(points, scene.Name));
    }

    [Fact]
    public void The_shipped_scenes_have_no_panel_elements()
    {
        foreach (string name in new[] { "mvp_sorting", "assembly_line" })
        {
            Scene scene = Scene.FromJson(SceneText(name));
            Assert.True(scene.Panel.IsEmpty);
            Assert.Equal(scene.Tags, SceneTags.Build(scene, Catalog));
        }
    }
}

using FactorySim.Core.Plc.TestPlc;
using FactorySim.Core.Scenes;
using FactorySim.Core.Tags;

namespace FactorySim.Core.Tests;

/// <summary>Plan 40: the setting <c>speedFromPlc</c> gives a belt a second, analog tag "&lt;name&gt; speed".</summary>
public class ConveyorSpeedTagTests
{
    private static readonly AssetCatalog Catalog =
        AssetCatalog.FromJson(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "catalog.json")));

    private static string[] Names(SceneItem item, CatalogAsset asset) =>
        SceneTags.TagsOf(item, asset).Select(tag => tag.Name).ToArray();

    private static IEnumerable<CatalogAsset> Conveyors => Catalog.Assets.Where(asset => asset.Behaviour == AssetBehaviours.Conveyor);

    public static TheoryData<string> ConveyorIds()
    {
        var data = new TheoryData<string>();
        foreach (CatalogAsset asset in Catalog.Assets.Where(asset => asset.Behaviour == AssetBehaviours.Conveyor))
        {
            data.Add(asset.Id);
        }

        return data;
    }

    [Fact]
    public void The_name_of_the_speed_tag_is_the_name_of_the_belt_and_speed()
    {
        Assert.Equal("Conveyor speed", SceneTags.ConveyorSpeed("Conveyor"));
    }

    [Theory]
    [MemberData(nameof(ConveyorIds))]
    public void Without_the_setting_a_belt_has_the_tags_it_had_before(string assetId)
    {
        var scene = new Scene();
        CatalogAsset asset = Catalog.Get(assetId);
        SceneItem belt = scene.Add(asset, 0, 0);

        string[] names = Names(belt, asset);

        Assert.DoesNotContain(names, name => name.EndsWith(" speed", StringComparison.Ordinal));
        Assert.Equal(belt.Name, names[0]);
        Assert.Contains(ItemParams.Editable(asset), field => field.Name == SceneTags.SpeedFromPlc && field.IsToggle && field.Default == 0.0);
    }

    [Fact]
    public void With_the_setting_a_belt_gets_a_run_bit_and_a_speed_number()
    {
        var scene = new Scene();
        CatalogAsset asset = Catalog.Get("belt_conveyor_4m");
        SceneItem belt = scene.Add(asset, 0, 0);
        scene.SetParam(belt.Id, SceneTags.SpeedFromPlc, 1);

        IReadOnlyList<TagMapEntry> tags = SceneTags.Build(scene, Catalog);

        TagMapEntry run = tags.Single(tag => tag.Name == belt.Name);
        TagMapEntry speed = tags.Single(tag => tag.Name == belt.Name + " speed");
        Assert.False(run.IsAnalog);
        Assert.Equal(ModbusArea.DiscreteInput, run.Area);
        Assert.Equal(TagDirection.Actuator, speed.Direction);
        Assert.Equal(TagKind.Int, speed.Kind);
        Assert.Equal(ModbusArea.InputRegister, speed.Area);
        Assert.Equal(0, speed.Offset);
        Assert.Equal("%QW0", speed.IecAddress);
        Assert.Equal("%", speed.Unit);
        Assert.Equal(1.0, speed.Scale ?? 1.0);
        Assert.Equal(0, speed.Min);
        Assert.Equal(100, speed.Max);
        Assert.Equal("IO.o" + belt.Name.Replace(" ", string.Empty) + "Speed", speed.Variable);
    }

    [Fact]
    public void Two_way_and_speed_together_give_three_tags_and_the_two_bits_keep_their_addresses()
    {
        var scene = new Scene();
        CatalogAsset asset = Catalog.Get("belt_conveyor_4m");
        SceneItem belt = scene.Add(asset, 0, 0);
        belt = scene.SetParam(belt.Id, SceneTags.TwoWay, 1);
        scene.Tags.AddRange(SceneTags.Build(scene, Catalog));
        TagMapEntry[] before = scene.Tags.ToArray();

        belt = scene.SetParam(belt.Id, SceneTags.SpeedFromPlc, 1);
        IReadOnlyList<TagMapEntry> after = SceneTags.Build(scene, Catalog);

        Assert.Equal(new[] { belt.Name, belt.Name + " reverse", belt.Name + " speed" },
            SceneTags.TagsOf(belt, asset).Select(tag => tag.Name));
        Assert.All(before, tag => Assert.Contains(tag, after));
        Assert.Equal(new[] { belt.Name + " speed" }, after.Except(before).Select(tag => tag.Name));
    }

    [Fact]
    public void Always_on_goes_first_and_leaves_no_tags()
    {
        var scene = new Scene();
        CatalogAsset asset = Catalog.Get("belt_conveyor_4m");
        SceneItem belt = scene.Add(asset, 0, 0);
        scene.SetParam(belt.Id, SceneTags.SpeedFromPlc, 1);
        scene.SetParam(belt.Id, SceneTags.TwoWay, 1);
        belt = scene.SetParam(belt.Id, SceneTags.AlwaysOn, 1);

        Assert.Empty(Names(belt, asset));
    }

    [Fact]
    public void A_weighing_belt_with_the_setting_has_the_weight_in_a_holding_and_the_speed_in_an_input_register()
    {
        var scene = new Scene();
        CatalogAsset asset = Catalog.Get("conveyor_scale");
        SceneItem belt = scene.Add(asset, 0, 0);
        scene.SetParam(belt.Id, SceneTags.SpeedFromPlc, 1);

        IReadOnlyList<TagMapEntry> tags = SceneTags.Build(scene, Catalog);

        TagMapEntry weight = tags.Single(tag => tag.Name == belt.Name + " weight");
        TagMapEntry speed = tags.Single(tag => tag.Name == belt.Name + " speed");
        Assert.Equal((ModbusArea.HoldingRegister, 0), (weight.Area, weight.Offset));
        Assert.Equal((ModbusArea.InputRegister, 0), (speed.Area, speed.Offset));
    }

    [Fact]
    public void Turning_the_setting_on_and_off_adds_only_the_speed_tag_and_moves_no_other_address()
    {
        var scene = new Scene();
        SceneItem belt = scene.Add(Catalog.Get("belt_conveyor_2m"), 0, 0);
        scene.Add(Catalog.Get("pusher"), 2, 0);
        scene.Add(Catalog.Get("diffuse_sensor"), 4, 0);
        scene.Add(Catalog.Get("emitter_gantry"), 6, 0);
        scene.Add(Catalog.Get("digital_display"), 8, 0);
        scene.Tags.AddRange(SceneTags.Build(scene, Catalog));
        TagMapEntry[] before = scene.Tags.ToArray();

        scene.SetParam(belt.Id, SceneTags.SpeedFromPlc, 1);
        IReadOnlyList<TagMapEntry> after = SceneTags.Build(scene, Catalog);

        Assert.All(before, tag => Assert.Contains(tag, after));
        Assert.Equal(new[] { "Conveyor speed" }, after.Except(before).Select(tag => tag.Name));
        Assert.Equal(after.Count, after.Select(tag => (tag.Area, tag.Offset)).Distinct().Count());

        // And off again: the same tags as at the start.
        scene.SetParam(belt.Id, SceneTags.SpeedFromPlc, 0);
        Assert.Equal(before.Select(tag => tag.Name), SceneTags.Build(scene, Catalog).Select(tag => tag.Name));
    }

    [Fact]
    public void The_gvl_declares_the_speed_as_an_INT_after_the_bits()
    {
        var scene = new Scene();
        SceneItem belt = scene.Add(Catalog.Get("belt_conveyor_4m"), 0, 0);
        scene.SetParam(belt.Id, SceneTags.SpeedFromPlc, 1);
        IReadOnlyList<IoPoint> points = IoList.Build(scene, Catalog, SceneTags.Build(scene, Catalog));

        string gvl = GvlExport.ToSt(points, "Test").Replace("  ", string.Empty);

        Assert.Contains("oConveyorSpeed : INT;", gvl);
        Assert.True(gvl.IndexOf("oConveyor : BOOL;", StringComparison.Ordinal) < gvl.IndexOf("oConveyorSpeed : INT;", StringComparison.Ordinal));
    }

    [Fact]
    public void The_io_list_says_speed_INT_percent_on_input_register_0()
    {
        var scene = new Scene();
        SceneItem belt = scene.Add(Catalog.Get("belt_conveyor_4m"), 0, 0);
        scene.SetParam(belt.Id, SceneTags.SpeedFromPlc, 1);
        IReadOnlyList<IoPoint> points = IoList.Build(scene, Catalog, SceneTags.Build(scene, Catalog));

        IoPoint speed = points.Single(point => point.Tag.Name == belt.Name + " speed");

        Assert.Equal("speed", speed.Signal);
        Assert.Equal("INT", IoList.IecType(speed.Tag));
        Assert.Equal("%", speed.Tag.Unit);
        Assert.Equal("Input register 0", IoList.ModbusText(speed.Tag));
        string row = IoList.ToCsv(points).Split("\r\n").Single(line => line.Contains(";speed;", StringComparison.Ordinal));
        Assert.StartsWith("Output;%QW0;Input register 0;IO.o", row);
        Assert.EndsWith(";INT;%", row);
    }

    [Theory]
    [InlineData("belt_conveyor_curved")]
    [InlineData("roller_conveyor_curved")]
    public void A_bend_with_the_setting_gets_a_run_bit_and_a_speed_but_no_reverse(string assetId)
    {
        var scene = new Scene();
        CatalogAsset asset = Catalog.Get(assetId);
        SceneItem bend = scene.Add(asset, 0, 0);
        Assert.Equal(new[] { bend.Name }, Names(bend, asset));
        Assert.Contains(ItemParams.Editable(asset), field => field.Name == SceneTags.SpeedFromPlc && field.IsToggle);
        Assert.DoesNotContain(ItemParams.Editable(asset), field => field.Name == SceneTags.TwoWay);

        bend = scene.SetParam(bend.Id, SceneTags.SpeedFromPlc, 1);
        TagDefinition[] tags = SceneTags.TagsOf(bend, asset).ToArray();

        Assert.Equal(new[] { bend.Name, bend.Name + " speed" }, tags.Select(tag => tag.Name));
        Assert.Equal((TagKind.Int, "%", 0, 100), (tags[1].Kind, tags[1].Unit, tags[1].Min, tags[1].Max));
        bend = scene.SetParam(bend.Id, SceneTags.AlwaysOn, 1);
        Assert.Empty(Names(bend, asset));
    }

    [Theory]
    [InlineData("belt_conveyor_4m")]
    [InlineData("roller_conveyor_2m")]
    [InlineData("belt_conveyor_curved")]
    public void The_ramp_time_is_a_number_from_0_to_10_and_changes_no_tag(string assetId)
    {
        var scene = new Scene();
        CatalogAsset asset = Catalog.Get(assetId);
        SceneItem belt = scene.Add(asset, 0, 0);
        scene.SetParam(belt.Id, SceneTags.SpeedFromPlc, 1);
        scene.Tags.AddRange(SceneTags.Build(scene, Catalog));
        TagMapEntry[] before = scene.Tags.ToArray();

        ParamField field = Assert.Single(ItemParams.Editable(asset), f => f.Name == SceneTags.RampTime);
        scene.SetParam(belt.Id, SceneTags.RampTime, 2.5);

        Assert.False(field.IsToggle);
        Assert.Equal((0.0, 10.0, 0.1, 0.0), (field.Min, field.Max, field.Step, field.Default));
        Assert.Equal(before, SceneTags.Build(scene, Catalog));
    }

    [Theory]
    [InlineData("pusher")]
    [InlineData("emitter_gantry")]
    [InlineData("diffuse_sensor")]
    public void Only_belts_have_the_setting(string assetId)
    {
        Assert.DoesNotContain(ItemParams.Editable(Catalog.Get(assetId)), field => field.Name == SceneTags.SpeedFromPlc);
    }

    [Fact]
    public void The_mvp_scene_plus_a_speed_tag_on_the_conveyor_does_not_fit_the_test_plc()
    {
        Scene scene = Scene.FromJson(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "mvp_sorting.fsscene.json")));
        var tags = SceneTags.Build(scene, Catalog).ToList();
        Assert.True(TestPlcFit.Check(tags).Fits);

        tags.Add(new TagMapEntry("Conveyor speed", TagDirection.Actuator, ModbusArea.InputRegister, 0, Kind: TagKind.Int));
        TestPlcFit fit = TestPlcFit.Check(tags);

        Assert.False(fit.Fits);
        Assert.Contains(fit.Problems, problem => problem.Contains("Conveyor"));
        Assert.Contains("Snelheid via PLC", fit.Reason);
    }

    [Fact]
    public void The_speed_tag_is_found_without_regard_to_case()
    {
        Scene scene = Scene.FromJson(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "mvp_sorting.fsscene.json")));
        var tags = SceneTags.Build(scene, Catalog).ToList();

        tags.Add(new TagMapEntry("CONVEYOR SPEED", TagDirection.Actuator, ModbusArea.InputRegister, 0, Kind: TagKind.Int));

        Assert.False(TestPlcFit.Check(tags).Fits);
    }
}

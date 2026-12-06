using FactorySim.Core.Scenes;
using FactorySim.Core.Tags;

namespace FactorySim.Core.Tests;

/// <summary>Plan 44, part A: the slot of the stacker crane as one number instead of four bits.</summary>
public class StackerNumberTests
{
    private const double Dt = 0.01;

    private static readonly AssetCatalog Catalog =
        AssetCatalog.FromJson(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "catalog.json")));

    private static StackerPositions Positions() => new(1.5, 1.2, 0.3, 0.5, 0.03);

    private static StackerCrane NewCrane() => new(
        Positions(), jog: false,
        driveSpeed: 0.5, hoistSpeed: 0.4, forkStroke: 1.4, forkSpeed: 0.7, liftStroke: 0.10, liftSpeed: 0.1);

    private static void Run(StackerCrane crane, double seconds)
    {
        for (int i = 0; i < (int)Math.Round(seconds / Dt); i++)
        {
            crane.Tick(Dt);
        }
    }

    private static void Go(StackerCrane crane, int number)
    {
        crane.TargetNumber = number;
        crane.Go = true;
        crane.Tick(Dt);
        crane.Go = false;
        crane.Tick(Dt);
    }

    private static void RunUntilIdle(StackerCrane crane)
    {
        for (int i = 0; i < 6000 && crane.Busy; i++)
        {
            crane.Tick(Dt);
        }

        Assert.False(crane.Busy);
    }

    [Fact]
    public void Go_with_7_drives_to_slot_7_and_at_target_comes_on()
    {
        StackerCrane crane = NewCrane();
        Positions().TryGet(7, out double x, out double height);

        Go(crane, 7);
        Assert.True(crane.Busy);
        Assert.False(crane.AtTarget);
        RunUntilIdle(crane);

        Assert.False(crane.Error);
        Assert.True(crane.AtTarget);
        Assert.Equal(x, crane.X, 2);
        Assert.Equal(height, crane.PlatformHeight, 2);
        Assert.Equal(-1.5, x, 6);                       // slot 7: column 1 (7 is the first of the third level)
    }

    [Theory]
    [InlineData(0)]
    [InlineData(13)]
    [InlineData(5)]
    public void The_in_and_out_positions_and_a_slot_can_be_reached(int number)
    {
        StackerCrane crane = NewCrane();
        Go(crane, 12);
        RunUntilIdle(crane);

        Go(crane, number);
        RunUntilIdle(crane);

        Assert.False(crane.Error);
        Assert.True(crane.AtTarget);
    }

    [Theory]
    [InlineData(14)]
    [InlineData(15)]
    [InlineData(-1)]
    [InlineData(200)]
    [InlineData(-32768)]
    public void A_number_that_does_not_exist_gives_error_and_the_crane_stays(int number)
    {
        StackerCrane crane = NewCrane();
        Run(crane, 0.5);
        double x = crane.X;
        double height = crane.PlatformHeight;

        Go(crane, number);
        Run(crane, 1.0);

        Assert.True(crane.Error);
        Assert.False(crane.Busy);
        Assert.False(crane.AtTarget);
        Assert.Equal(x, crane.X, 6);
        Assert.Equal(height, crane.PlatformHeight, 6);
    }

    [Fact]
    public void A_good_go_after_an_error_clears_it()
    {
        StackerCrane crane = NewCrane();
        Go(crane, 14);
        Assert.True(crane.Error);

        Go(crane, 3);

        Assert.False(crane.Error);
        Assert.True(crane.Busy);
    }

    [Fact]
    public void Another_number_during_the_trip_does_not_change_the_trip_but_at_target_goes_with_the_number()
    {
        StackerCrane crane = NewCrane();
        Positions().TryGet(9, out double x, out double height);
        Go(crane, 9);
        Run(crane, 1.0);

        crane.TargetNumber = 2;
        RunUntilIdle(crane);

        Assert.Equal(x, crane.X, 2);
        Assert.Equal(height, crane.PlatformHeight, 2);
        Assert.False(crane.AtTarget);
        crane.TargetNumber = 9;
        Assert.True(crane.AtTarget);
    }

    [Fact]
    public void Without_a_number_the_bits_still_decide()
    {
        StackerCrane crane = NewCrane();
        crane.Target1 = true;
        crane.Target4 = true;                           // 5
        crane.Go = true;
        crane.Tick(Dt);
        crane.Go = false;
        RunUntilIdle(crane);

        Assert.True(crane.AtTarget);
        Assert.Null(crane.TargetNumber);
    }

    // ---- tags

    private static string[] Names(SceneItem item, CatalogAsset asset) => SceneTags.TagsOf(item, asset).Select(tag => tag.Name).ToArray();

    [Fact]
    public void Without_the_setting_the_tags_are_the_ones_it_had_before()
    {
        var scene = new Scene();
        CatalogAsset asset = Catalog.Get("stacker_crane");
        SceneItem crane = scene.Add(asset, 0, 0);

        string[] names = Names(crane, asset);

        Assert.Contains("Stacker crane target 1", names);
        Assert.Contains("Stacker crane target 8", names);
        Assert.DoesNotContain("Stacker crane target", names);
        Assert.Contains(ItemParams.Editable(asset), field => field.Name == SceneTags.StackerTargetNumber && field.IsToggle && field.Default == 0.0);
    }

    [Fact]
    public void With_the_setting_one_Int_tag_replaces_the_four_bits()
    {
        var scene = new Scene();
        CatalogAsset asset = Catalog.Get("stacker_crane");
        SceneItem crane = scene.Add(asset, 0, 0);
        crane = scene.SetParam(crane.Id, SceneTags.StackerTargetNumber, 1);

        TagDefinition[] tags = SceneTags.TagsOf(crane, asset).ToArray();

        Assert.DoesNotContain(tags, tag => tag.Name.Contains("target 1", StringComparison.Ordinal));
        TagDefinition target = tags.Single(tag => tag.Name == "Stacker crane target");
        Assert.Equal(TagKind.Int, target.Kind);
        Assert.Equal(TagDirection.Actuator, target.Direction);
        Assert.Equal(short.MinValue, target.Min);       // no clipping: a number that does not exist gives error on go
        Assert.Equal(short.MaxValue, target.Max);
        Assert.Contains(tags, tag => tag.Name == "Stacker crane go" && tag.Kind == TagKind.Bool);
        Assert.Contains(tags, tag => tag.Name == "Stacker crane error");
    }

    [Fact]
    public void The_target_is_an_input_register_with_its_own_variable_and_the_bits_keep_their_addresses()
    {
        var scene = new Scene();
        CatalogAsset asset = Catalog.Get("stacker_crane");
        SceneItem crane = scene.Add(asset, 0, 0);
        scene.Tags.AddRange(SceneTags.Build(scene, Catalog));
        TagMapEntry[] before = scene.Tags.ToArray();

        crane = scene.SetParam(crane.Id, SceneTags.StackerTargetNumber, 1);
        IReadOnlyList<TagMapEntry> after = SceneTags.Build(scene, Catalog);

        TagMapEntry target = after.Single(tag => tag.Name == "Stacker crane target");
        Assert.Equal(ModbusArea.InputRegister, target.Area);
        Assert.Equal(0, target.Offset);
        Assert.Equal("%QW0", target.IecAddress);
        Assert.Equal("IO.oStackerCraneTarget", target.Variable);
        // Every bit that is still there stays where it was (go too); the four freed addresses stay free.
        foreach (TagMapEntry tag in before.Where(tag => !tag.Name.Contains(" target ", StringComparison.Ordinal)))
        {
            Assert.Equal(tag.Offset, after.Single(other => other.Name == tag.Name).Offset);
        }
    }

    [Fact]
    public void Jog_mode_has_no_target_tag_even_with_the_setting()
    {
        var scene = new Scene();
        CatalogAsset asset = Catalog.Get("stacker_crane");
        SceneItem crane = scene.Add(asset, 0, 0);
        scene.SetParam(crane.Id, SceneTags.StackerTargetNumber, 1);
        crane = scene.SetParam(crane.Id, SceneTags.StackerJog, 1);

        Assert.DoesNotContain("Stacker crane target", Names(crane, asset));
        Assert.DoesNotContain("Stacker crane go", Names(crane, asset));
    }

    [Fact]
    public void The_gvl_and_the_io_list_declare_the_target_as_an_INT()
    {
        var scene = new Scene();
        SceneItem crane = scene.Add(Catalog.Get("stacker_crane"), 0, 0);
        scene.SetParam(crane.Id, SceneTags.StackerTargetNumber, 1);
        IReadOnlyList<IoPoint> points = IoList.Build(scene, Catalog, SceneTags.Build(scene, Catalog));

        string gvl = System.Text.RegularExpressions.Regex.Replace(GvlExport.ToSt(points, "Test"), @"\s+", " ");

        Assert.Contains("oStackerCraneTarget : INT;", gvl);
        IoPoint target = points.Single(point => point.Tag.Name == "Stacker crane target");
        Assert.Equal("INT", IoList.IecType(target.Tag));
        Assert.Equal("Input register 0", IoList.ModbusText(target.Tag));
    }
}

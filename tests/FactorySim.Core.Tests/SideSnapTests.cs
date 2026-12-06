using FactorySim.Core.Scenes;
using Xunit;

namespace FactorySim.Core.Tests;

/// <summary>Plan 49: a pivot arm sorter dragged near the edge of a straight belt clicks beside it, on either side.</summary>
public class SideSnapTests
{
    private static readonly AssetCatalog Catalog =
        AssetCatalog.FromJson(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "catalog.json")));

    private const string Arm = "pivot_arm_sorter";

    private static SceneItem Add(Scene scene, string asset, double x, double z, double yaw = 0.0) =>
        scene.Add(Catalog.Get(asset), x, z, yaw);

    private static PortSnap? Beside(Scene scene, SceneItem arm, double x, double z) =>
        ScenePorts.SnapBeside(scene, Catalog, arm, Catalog.Get(arm.Asset), x, z);

    private static void AssertAt(PortSnap? snap, double x, double z, double yaw, bool right)
    {
        Assert.NotNull(snap);
        Assert.Equal(x, snap!.X, 6);
        Assert.Equal(z, snap.Z, 6);
        Assert.Equal(yaw, snap.Yaw, 6);
        Assert.Equal(right, snap.Right);
    }

    [Fact]
    public void A_pivot_arm_clicks_beside_the_left_edge_of_a_belt_and_follows_the_mouse_along_it()
    {
        var scene = new Scene();
        Add(scene, "belt_conveyor_4m", 0.0, 0.0);
        SceneItem arm = Add(scene, Arm, 0.3, -0.6);

        // 0.4 m half width + 0.1 m gap; 0.3 m along the belt goes to the grid of 0.25 m.
        AssertAt(Beside(scene, arm, 0.3, -0.6), 0.25, -0.5, 0.0, right: false);
    }

    [Fact]
    public void On_the_right_edge_it_clicks_with_the_arm_downstream_and_the_side_set_to_right()
    {
        var scene = new Scene();
        Add(scene, "belt_conveyor_4m", 0.0, 0.0);
        SceneItem arm = Add(scene, Arm, 0.3, 0.6);

        AssertAt(Beside(scene, arm, 0.3, 0.6), 0.25, 0.5, 0.0, right: true);
    }

    [Fact]
    public void The_gap_of_the_arm_sets_the_distance_to_the_belt()
    {
        var scene = new Scene();
        Add(scene, "belt_conveyor_4m", 0.0, 0.0);
        SceneItem arm = scene.SetParam(Add(scene, Arm, 0.0, -0.7).Id, SceneTags.Gap, 0.2);

        AssertAt(Beside(scene, arm, 0.0, -0.7), 0.0, -0.6, 0.0, right: false);
    }

    [Theory]
    [InlineData(90.0, -0.6, -0.3, -0.5, -0.25)]
    [InlineData(180.0, 0.3, 0.6, 0.25, 0.5)]
    public void A_belt_that_is_turned_turns_place_and_yaw_along(double beltYaw, double mouseX, double mouseZ, double x, double z)
    {
        var scene = new Scene();
        Add(scene, "belt_conveyor_4m", 0.0, 0.0, beltYaw);
        SceneItem arm = Add(scene, Arm, mouseX, mouseZ);

        AssertAt(Beside(scene, arm, mouseX, mouseZ), x, z, beltYaw, right: false);
    }

    [Fact]
    public void The_arm_never_reaches_past_the_end_of_the_belt()
    {
        var scene = new Scene();
        Add(scene, "belt_conveyor_4m", 0.0, 0.0);
        SceneItem arm = Add(scene, Arm, 2.1, -0.6);

        // The belt ends at x = 2.0 and the arm is 1.2 m: the pivot stops at 0.8; and at the back at -2.0.
        AssertAt(Beside(scene, arm, 2.1, -0.6), 0.8, -0.5, 0.0, right: false);
        AssertAt(Beside(scene, arm, -2.1, -0.6), -2.0, -0.5, 0.0, right: false);
        Assert.Null(Beside(scene, arm, 3.0, -0.6));
    }

    [Fact]
    public void Far_from_the_edge_it_does_not_click()
    {
        var scene = new Scene();
        Add(scene, "belt_conveyor_4m", 0.0, 0.0);
        SceneItem arm = Add(scene, Arm, 0.0, -1.0);

        Assert.Null(Beside(scene, arm, 0.0, -1.0));
        Assert.Null(Beside(scene, arm, 0.0, 0.0));        // on the belt itself
    }

    [Fact]
    public void A_belt_at_another_height_does_not_click()
    {
        var scene = new Scene();
        SceneItem belt = Add(scene, "belt_conveyor_4m", 0.0, 0.0);
        scene.SetHeight(belt.Id, 0.5);
        SceneItem arm = Add(scene, Arm, 0.0, -0.5);

        Assert.Null(Beside(scene, arm, 0.0, -0.5));
    }

    [Fact]
    public void A_belt_with_two_directions_clicks_on_both_sides_with_that_side_on_the_left_of_the_arm()
    {
        var scene = new Scene();
        SceneItem belt = Add(scene, "belt_conveyor_4m", 0.0, 0.0);
        scene.SetParam(belt.Id, SceneTags.TwoWay, 1.0);
        SceneItem arm = Add(scene, Arm, 0.3, -0.6);

        AssertAt(Beside(scene, arm, 0.3, -0.6), 0.25, -0.5, 0.0, right: false);
        // On the other side the arm points the other way (yaw 180), so that side is the left of the travel again.
        AssertAt(Beside(scene, arm, 0.3, 0.6), 0.25, 0.5, 180.0, right: false);
    }

    [Fact]
    public void The_nearest_edge_wins_between_two_belts()
    {
        var scene = new Scene();
        Add(scene, "belt_conveyor_4m", 0.0, 0.0);
        Add(scene, "belt_conveyor_4m", 0.0, 1.25);
        SceneItem arm = Add(scene, Arm, 0.0, 0.66);

        // Edge lines: z = 0.5 (right of the first belt) and z = 0.75 (left of the second); 0.66 is nearer to the second.
        AssertAt(Beside(scene, arm, 0.0, 0.66), 0.0, 0.75, 0.0, right: false);
        AssertAt(Beside(scene, arm, 0.0, 0.55), 0.0, 0.5, 0.0, right: true);
    }

    [Fact]
    public void Snap_turns_the_dragged_arm_to_the_belt_and_the_grid_is_a_setting()
    {
        var scene = new Scene();
        Add(scene, "belt_conveyor_4m", 0.0, 0.0);
        SceneItem arm = Add(scene, Arm, 0.3, -0.6, 90.0);

        PortSnap? snap = ScenePorts.Snap(scene, Catalog, new[] { arm.Id }, arm.Id, 0.3, -0.6);
        AssertAt(snap, 0.25, -0.5, 0.0, right: false);
        Assert.Equal(270.0, snap!.TurnDegrees, 6);          // from yaw 90 to yaw 0

        // In Free the arm goes to the millimetre.
        PortSnap? free = ScenePorts.Snap(scene, Catalog, new[] { arm.Id }, arm.Id, 0.3, -0.6, PlacementMode.Free);
        AssertAt(free, 0.3, -0.5, 0.0, right: false);
    }

    [Fact]
    public void A_new_arm_from_the_library_clicks_too()
    {
        var scene = new Scene();
        Add(scene, "belt_conveyor_4m", 0.0, 0.0);

        PortSnap? snap = ScenePorts.SnapNew(scene, Catalog, Catalog.Get(Arm), 90.0, 0.3, 0.6);

        AssertAt(snap, 0.25, 0.5, 0.0, right: true);
    }

    [Fact]
    public void Side_and_gap_are_settings_of_the_arm_and_an_old_arm_is_on_the_left()
    {
        CatalogAsset asset = Catalog.Get(Arm);
        var fields = ItemParams.Editable(asset);
        ParamField side = Assert.Single(fields, f => f.Name == SceneTags.Side);
        ParamField gap = Assert.Single(fields, f => f.Name == SceneTags.Gap);
        Assert.True(side.IsToggle);
        Assert.Equal(0.0, side.Default);
        Assert.Equal(0.1, gap.Default);
        Assert.Equal(0.05, gap.Min);
        Assert.Equal(0.30, gap.Max);

        var scene = new Scene();
        SceneItem old = Add(scene, Arm, 0.0, 0.0);
        Assert.Equal(0.0, old.Param(SceneTags.Side, asset, 0.0));
        Assert.Equal(new[] { old.Name }, SceneTags.TagsOf(old, asset).Select(t => t.Name));
    }
}

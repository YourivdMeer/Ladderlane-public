using FactorySim.Core.Scenes;
using Xunit;

namespace FactorySim.Core.Tests;

/// <summary>Plan 17: the ends of belts and curves, and dragging one so that it clicks onto another.</summary>
public class ScenePortsTests
{
    private static readonly AssetCatalog Catalog =
        AssetCatalog.FromJson(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "catalog.json")));

    private const double Tolerance = 1e-6;

    /// <summary>Plans 53 and 72: where a box crosses the edge of the 45 degree sorter (1 m long, 0.8 m wide): 0.4 ÷ tan 45° − 0.5 + 0.15 (measured 0.046).</summary>
    private const double Exit45 = 0.05;

    private static SceneItem Add(Scene scene, string asset, double x, double z, double yaw = 0.0) =>
        scene.Add(Catalog.Get(asset), x, z, yaw);

    private static void AssertAt(PortSnap? snap, double x, double z, double yaw)
    {
        Assert.NotNull(snap);
        Assert.Equal(x, snap!.X, 6);
        Assert.Equal(z, snap.Z, 6);
        Assert.Equal(yaw, snap.Yaw, 6);
    }

    // ---- the ports themselves

    [Fact]
    public void A_straight_belt_has_an_in_at_the_back_and_an_out_at_the_front()
    {
        var scene = new Scene();
        SceneItem belt = Add(scene, "belt_conveyor_4m", 1.0, 2.0);

        var ports = ScenePorts.Ports(belt, Catalog.Get(belt.Asset));

        Assert.Equal(2, ports.Count);
        ScenePort input = ports.Single(p => p.IsIn);
        ScenePort output = ports.Single(p => !p.IsIn);
        Assert.Equal((-1.0, 2.0, 0.8), (input.X, input.Z, input.Y));
        Assert.Equal((3.0, 2.0, 0.8), (output.X, output.Z, output.Y));
        Assert.Equal((1.0, 0.0), (input.DirX, input.DirZ));
        Assert.Equal((1.0, 0.0), (output.DirX, output.DirZ));
    }

    [Fact]
    public void A_curve_takes_in_at_radius_in_x_and_puts_out_at_radius_in_minus_z()
    {
        var scene = new Scene();
        SceneItem curve = Add(scene, "belt_conveyor_curved", 0.0, 0.0);

        var ports = ScenePorts.Ports(curve, Catalog.Get(curve.Asset));

        ScenePort input = ports.Single(p => p.IsIn);
        ScenePort output = ports.Single(p => !p.IsIn);
        Assert.Equal(1.0, input.X, 6);
        Assert.Equal(0.0, input.Z, 6);
        Assert.Equal(0.0, input.DirX, 6);
        Assert.Equal(-1.0, input.DirZ, 6);
        Assert.Equal(0.0, output.X, 6);
        Assert.Equal(-1.0, output.Z, 6);
        Assert.Equal(-1.0, output.DirX, 6);
        Assert.Equal(0.0, output.DirZ, 6);
    }

    [Fact]
    public void An_inclined_belt_is_low_at_the_in_and_high_at_the_out_and_reverse_swaps_them()
    {
        var scene = new Scene();
        SceneItem belt = Add(scene, "belt_conveyor_inclined", 0.0, 0.0);

        var ports = ScenePorts.Ports(belt, Catalog.Get(belt.Asset));
        Assert.Equal(0.8, ports.Single(p => p.IsIn).Y, 6);
        Assert.Equal(1.8, ports.Single(p => !p.IsIn).Y, 6);
        Assert.Equal(-2.0, ports.Single(p => p.IsIn).X, 6);

        scene.SetParam(belt.Id, SceneTags.Reverse, 1.0);
        var reversed = ScenePorts.Ports(scene.Find(belt.Id)!, Catalog.Get(belt.Asset));
        ScenePort input = reversed.Single(p => p.IsIn);
        Assert.Equal((2.0, 1.8), (input.X, input.Y));
        Assert.Equal(-1.0, input.DirX, 6);
        Assert.Equal(0.8, reversed.Single(p => !p.IsIn).Y, 6);
    }

    [Fact]
    public void A_two_way_belt_has_both_an_in_and_an_out_at_each_end()
    {
        var scene = new Scene();
        SceneItem belt = Add(scene, "belt_conveyor_2m", 0.0, 0.0);
        scene.SetParam(belt.Id, SceneTags.TwoWay, 1.0);

        var ports = ScenePorts.Ports(scene.Find(belt.Id)!, Catalog.Get(belt.Asset));

        Assert.Equal(4, ports.Count);
        Assert.Equal(2, ports.Count(p => p.IsIn));
        Assert.Contains(ports, p => p.IsIn && p.X == -1.0 && p.DirX == 1.0);
        Assert.Contains(ports, p => !p.IsIn && p.X == -1.0 && p.DirX == -1.0);
    }

    [Fact]
    public void Other_parts_have_no_ports()
    {
        var scene = new Scene();
        SceneItem sensor = Add(scene, "diffuse_sensor", 0.0, 0.0);
        Assert.Empty(ScenePorts.Ports(sensor, Catalog.Get(sensor.Asset)));
    }

    // ---- plan 46, step 1: parts that already click through their ends

    [Fact]
    public void A_spur_conveyor_clicks_onto_the_end_of_a_belt_with_a_gap_of_twenty_centimetres()
    {
        var scene = new Scene();
        Add(scene, "belt_conveyor_2m", 0.0, 0.0);
        SceneItem spur = Add(scene, "spur_conveyor", 5.0, 5.0);

        // The spur is 1.6 m long, so its in is 0.8 m behind its origin: in at 1.2 when dragged to 2.0.
        AssertAt(ScenePorts.Snap(scene, Catalog, new[] { spur.Id }, spur.Id, 2.0, 0.0), 1.8, 0.0, 0.0);
    }

    [Fact]
    public void A_belt_with_a_gate_clicks_between_two_belts_at_both_ends()
    {
        var scene = new Scene();
        Add(scene, "belt_conveyor_2m", 0.0, 0.0);
        SceneItem gate = Add(scene, "belt_conveyor_gate", 5.0, 5.0);
        AssertAt(ScenePorts.Snap(scene, Catalog, new[] { gate.Id }, gate.Id, 2.1, 0.0), 2.0, 0.0, 0.0);

        scene.Move(gate.Id, 2.0, 0.0);
        SceneItem after = Add(scene, "belt_conveyor_2m", 8.0, 8.0);
        AssertAt(ScenePorts.Snap(scene, Catalog, new[] { after.Id }, after.Id, 4.1, 0.0), 4.0, 0.0, 0.0);
    }

    [Fact]
    public void A_belt_next_to_the_slanted_nose_of_a_spur_conveyor_does_not_click()
    {
        var scene = new Scene();
        SceneItem spur = Add(scene, "spur_conveyor", 0.0, 0.0);
        SceneItem moving = Add(scene, "belt_conveyor_2m", 8.0, 8.0);

        // The nose reaches back to x = -1.3, half a metre beyond the in of the spur: that is no end.
        Assert.Null(ScenePorts.Snap(scene, Catalog, new[] { moving.Id }, moving.Id, -2.3, 0.0));
        Assert.Equal(0.0, spur.X);
    }

    // ---- plan 46, step 2: turntable, chain transfer and wheel sorter

    private static SceneItem Free(Scene scene, string asset, double x, double z, double yaw = 0.0) =>
        scene.Add(Catalog.Get(asset), x, z, yaw, PlacementMode.Free);

    private static PortSnap? Drag(Scene scene, SceneItem moving, double x, double z) =>
        ScenePorts.Snap(scene, Catalog, new[] { moving.Id }, moving.Id, x, z);

    [Fact]
    public void A_turntable_has_four_ends_each_both_in_and_out()
    {
        var scene = new Scene();
        SceneItem table = Free(scene, "turntable", 3.0, 2.0);
        var ports = ScenePorts.Ports(table, Catalog.Get("turntable"));

        Assert.Equal(8, ports.Count);
        Assert.Contains(ports, p => p.IsIn && p.X == 2.1 && p.Z == 2.0 && p.DirX == 1.0);
        Assert.Contains(ports, p => !p.IsIn && p.X == 2.1 && p.Z == 2.0 && p.DirX == -1.0);
        Assert.Contains(ports, p => p.IsIn && p.X == 3.0 && p.Z == 1.1 && p.DirZ == 1.0);
        Assert.Contains(ports, p => !p.IsIn && p.X == 3.0 && p.Z == 2.9 && p.DirZ == 1.0);
    }

    [Fact]
    public void A_roller_conveyor_a_turntable_and_two_more_click_together_on_all_sides()
    {
        var scene = new Scene();
        Free(scene, "roller_conveyor_2m", 0.0, 0.0);
        SceneItem table = Free(scene, "turntable", 5.0, 5.0);
        AssertAt(Drag(scene, table, 2.0, 0.0), 1.9, 0.0, 0.0);                  // straight on: the in at x = 1.0
        scene.Move(table.Id, 1.9, 0.0, PlacementMode.Free);

        SceneItem ahead = Free(scene, "roller_conveyor_2m", 9.0, 9.0);
        AssertAt(Drag(scene, ahead, 3.9, 0.0), 3.8, 0.0, 0.0);                  // out at the front, x = 2.8

        SceneItem side = Free(scene, "roller_conveyor_2m", 9.0, 9.0, 90.0);
        AssertAt(Drag(scene, side, 1.9, -1.8), 1.9, -1.9, 90.0);                // out at the left, z = -0.9, travelling -Z
    }

    [Fact]
    public void A_roller_conveyor_that_feeds_the_side_of_a_turntable_clicks_with_its_out()
    {
        var scene = new Scene();
        Free(scene, "turntable", 1.9, 0.0);
        SceneItem feeder = Free(scene, "roller_conveyor_2m", 9.0, 9.0, 270.0);

        AssertAt(Drag(scene, feeder, 1.9, -2.0), 1.9, -1.9, 270.0);             // travels +Z into the table
    }

    [Fact]
    public void An_end_of_a_turntable_that_is_taken_does_not_click_again()
    {
        var scene = new Scene();
        Free(scene, "turntable", 1.9, 0.0);
        Free(scene, "roller_conveyor_2m", 1.9, -1.9, 90.0);
        SceneItem second = Free(scene, "roller_conveyor_2m", 9.0, 9.0, 90.0);

        Assert.Null(Drag(scene, second, 1.9, -1.8));
    }

    [Fact]
    public void A_chain_transfer_takes_in_at_the_back_and_puts_out_at_the_front_and_at_both_sides()
    {
        var scene = new Scene();
        SceneItem transfer = Free(scene, "chain_transfer", 0.0, 0.0);
        var ports = ScenePorts.Ports(transfer, Catalog.Get("chain_transfer"));

        Assert.Equal(4, ports.Count);
        Assert.Contains(ports, p => p.IsIn && p.X == -0.75 && p.Z == 0.0 && p.DirX == 1.0);
        Assert.Contains(ports, p => !p.IsIn && p.X == 0.75 && p.Z == 0.0 && p.DirX == 1.0);
        Assert.Contains(ports, p => !p.IsIn && p.X == 0.0 && p.Z == -0.65 && p.DirX == 0.0 && p.DirZ == -1.0);
        Assert.Contains(ports, p => !p.IsIn && p.X == 0.0 && p.Z == 0.65 && p.DirX == 0.0 && p.DirZ == 1.0);
    }

    [Fact]
    public void The_ends_of_a_chain_transfer_turn_with_it()
    {
        var scene = new Scene();
        SceneItem transfer = Free(scene, "chain_transfer", 0.0, 0.0, 90.0);
        var ports = ScenePorts.Ports(transfer, Catalog.Get("chain_transfer"));

        Assert.Contains(ports, p => p.IsIn && p.X == 0.0 && p.Z == 0.75 && p.DirZ == -1.0);        // in: behind, now at +Z, travelling -Z
        Assert.Contains(ports, p => !p.IsIn && p.X == -0.65 && p.Z == 0.0 && p.DirX == -1.0);      // the old left side
    }

    [Fact]
    public void A_roller_conveyor_clicks_to_the_side_of_a_chain_transfer_only_with_its_in()
    {
        var scene = new Scene();
        Free(scene, "chain_transfer", 0.0, 0.0);
        SceneItem inward = Free(scene, "roller_conveyor_2m", 9.0, 9.0, 270.0);         // travels +Z, in at its back
        AssertAt(Drag(scene, inward, 0.0, 1.7), 0.0, 1.65, 270.0);

        SceneItem outward = Free(scene, "roller_conveyor_2m", 9.0, 9.0, 90.0);         // travels -Z, out at its front
        Assert.Null(Drag(scene, outward, 0.0, 1.7));
    }

    [Fact]
    public void A_chain_transfer_clicks_to_the_end_of_a_roller_conveyor_but_not_when_it_runs_the_other_way()
    {
        var scene = new Scene();
        Free(scene, "roller_conveyor_2m", 0.0, 0.0);
        SceneItem transfer = Free(scene, "chain_transfer", 9.0, 9.0);
        AssertAt(Drag(scene, transfer, 1.85, 0.0), 1.75, 0.0, 0.0);

        SceneItem turned = Free(scene, "chain_transfer", 9.0, 9.0, 180.0);
        Assert.Null(Drag(scene, turned, 1.85, 0.0));
    }

    [Fact]
    public void A_roller_conveyor_whose_flow_goes_into_the_back_of_a_chain_transfer_the_wrong_way_does_not_click()
    {
        var scene = new Scene();
        Free(scene, "chain_transfer", 0.0, 0.0);
        SceneItem wrong = Free(scene, "roller_conveyor_2m", 9.0, 9.0, 180.0);

        Assert.Null(Drag(scene, wrong, -2.0, 0.0));
    }

    [Fact]
    public void A_belt_at_belt_height_does_not_click_to_a_chain_transfer_but_does_to_a_wheel_sorter()
    {
        var scene = new Scene();
        Free(scene, "chain_transfer", 0.0, 0.0);
        SceneItem belt = Free(scene, "belt_conveyor_2m", 9.0, 9.0);
        Assert.Null(Drag(scene, belt, -1.8, 0.0));

        var other = new Scene();
        Free(other, "belt_conveyor_2m", 0.0, 0.0);
        SceneItem sorter = Free(other, "popup_wheel_sorter", 9.0, 9.0);
        AssertAt(Drag(other, sorter, 1.6, 0.0), 1.5, 0.0, 0.0);
    }

    [Fact]
    public void The_pivot_arm_sorter_has_no_ends()
    {
        var scene = new Scene();
        SceneItem arm = Free(scene, "pivot_arm_sorter", 0.0, 0.0);
        Assert.Empty(ScenePorts.Ports(arm, Catalog.Get("pivot_arm_sorter")));
        Assert.False(ScenePorts.HasPorts(Catalog.Get("pivot_arm_sorter")));

        Free(scene, "belt_conveyor_2m", 5.0, 5.0);
        Assert.Null(Drag(scene, arm, 4.0, 5.0));
    }

    // ---- plan 46, step 2b: the slanted side exits of a 45-degree sorter

    [Fact]
    public void A_wheel_sorter_at_45_degrees_has_slanted_exits_at_the_edge_where_a_box_leaves()
    {
        var scene = new Scene();
        SceneItem sorter = Free(scene, "popup_wheel_sorter", 0.0, 0.0);
        var ports = ScenePorts.Ports(sorter, Catalog.Get("popup_wheel_sorter"));
        double d = Math.Sqrt(0.5);
        double ex = Exit45;

        Assert.Contains(ports, p => !p.IsIn && Math.Abs(p.X - ex) < 1e-6 && Math.Abs(p.Z + 0.4) < 1e-6
            && Math.Abs(p.DirX - d) < 1e-6 && Math.Abs(p.DirZ + d) < 1e-6);
        Assert.Contains(ports, p => !p.IsIn && Math.Abs(p.X - ex) < 1e-6 && Math.Abs(p.Z - 0.4) < 1e-6
            && Math.Abs(p.DirX - d) < 1e-6 && Math.Abs(p.DirZ - d) < 1e-6);
    }

    [Fact]
    public void A_belt_held_at_a_slanted_exit_turns_to_45_degrees_and_clicks_with_its_in_on_the_exit()
    {
        var scene = new Scene();
        Free(scene, "popup_wheel_sorter", 0.0, 0.0);
        double d = Math.Sqrt(0.5);
        double ex = Exit45;

        // The belt's in is at (x - 1, z): held 5 cm from the left exit (ex, -0.4). It then turns about that end.
        SceneItem left = Free(scene, "belt_conveyor_2m", 9.0, 9.0);
        AssertAt(Drag(scene, left, ex + 1.05, -0.4), ex + d, -0.4 - d, 45.0);

        SceneItem right = Free(scene, "belt_conveyor_2m", 9.0, 9.0);
        AssertAt(Drag(scene, right, ex + 1.05, 0.4), ex + d, 0.4 + d, 315.0);
    }

    [Theory]
    [InlineData(30.0)]
    [InlineData(60.0)]
    [InlineData(75.0)]
    public void A_wheel_sorter_takes_the_angle_of_its_exits_from_the_params_of_the_item(double degrees)
    {
        // Plan 72: the editor has no field for the angle, but a scene file may set "angle" in the params of the item, and the
        // sorter in the scene then carries boxes off at that angle. The exits must follow, not stay at the angle of the catalog.
        var scene = new Scene();
        SceneItem placed = Free(scene, "popup_wheel_sorter", 0.0, 0.0);
        SceneItem sorter = scene.SetParam(placed.Id, "angle", degrees);
        var ports = ScenePorts.Ports(sorter, Catalog.Get("popup_wheel_sorter"));
        double angle = degrees * Math.PI / 180.0;
        double ex = 0.4 / Math.Tan(angle) - 0.5 + 0.15;                // a box turns 0.15 m past the in end of the deck

        Assert.Contains(ports, p => !p.IsIn && Math.Abs(p.Z + 0.4) < 1e-6 && Math.Abs(p.X - ex) < 1e-6
            && Math.Abs(p.DirX - Math.Cos(angle)) < 1e-6 && Math.Abs(p.DirZ + Math.Sin(angle)) < 1e-6);
        Assert.Contains(ports, p => !p.IsIn && Math.Abs(p.Z - 0.4) < 1e-6 && Math.Abs(p.X - ex) < 1e-6
            && Math.Abs(p.DirX - Math.Cos(angle)) < 1e-6 && Math.Abs(p.DirZ - Math.Sin(angle)) < 1e-6);
    }

    [Fact]
    public void The_angle_and_length_of_a_wheel_sorter_survive_saving_and_loading_the_scene()
    {
        var scene = new Scene();
        SceneItem placed = Free(scene, "popup_wheel_sorter", 0.0, 0.0);
        scene.SetParam(placed.Id, "angle", 30.0);
        scene.SetParam(placed.Id, "length", 1.4);

        Scene loaded = Scene.FromJson(scene.ToJson());
        SceneItem sorter = loaded.Items.Single(item => item.Asset == "popup_wheel_sorter");
        var ports = ScenePorts.Ports(sorter, Catalog.Get("popup_wheel_sorter"));

        double angle = 30.0 * Math.PI / 180.0;
        Assert.Contains(ports, p => !p.IsIn && Math.Abs(p.Z + 0.4) < 1e-6 && Math.Abs(p.DirX - Math.Cos(angle)) < 1e-6
            && Math.Abs(p.X - (0.4 / Math.Tan(angle) - 0.7 + 0.15)) < 1e-6);
        Assert.Contains(ports, p => p.IsIn && Math.Abs(p.X + 0.7) < 1e-6);
    }

    [Fact]
    public void The_exits_of_a_longer_wheel_sorter_lie_further_back_and_those_at_90_degrees_stay_in_the_middle()
    {
        // Plan 72: measured with a sorter of 1.4 m at 45 degrees, the box still starts to turn 0.15 m past the in end.
        var scene = new Scene();
        SceneItem placed = Free(scene, "popup_wheel_sorter", 0.0, 0.0);
        SceneItem longer = scene.SetParam(placed.Id, "length", 1.4);
        var ports = ScenePorts.Ports(longer, Catalog.Get("popup_wheel_sorter"));
        Assert.Contains(ports, p => !p.IsIn && Math.Abs(p.Z + 0.4) < 1e-6 && Math.Abs(p.X - (0.4 - 0.7 + 0.15)) < 1e-6);
        Assert.Contains(ports, p => p.IsIn && Math.Abs(p.X + 0.7) < 1e-6);

        Assert.Equal(0.0, ScenePorts.WheelExitAlong(1.5, 1.3, 90.0));
        Assert.Equal(Exit45, ScenePorts.WheelExitAlong(1.0, 0.8, 45.0), 6);
    }

    [Fact]
    public void A_belt_clicked_to_the_slanted_exit_of_a_wheel_sorter_is_not_reported_as_overlapping()
    {
        var scene = new Scene();
        Free(scene, "popup_wheel_sorter", 0.0, 0.0);
        double ex = Exit45;
        SceneItem belt = Free(scene, "belt_conveyor_2m", 9.0, 9.0);
        PortSnap? snap = Drag(scene, belt, ex + 1.05, -0.4);
        scene.Place(belt.Id, snap!.X, snap.Z, snap.Yaw);

        Assert.Empty(SceneOverlap.Find(scene, Catalog));

        // A belt that lies across the sorter without its end on an exit still overlaps.
        SceneItem across = Free(scene, "belt_conveyor_2m", 0.2, -0.1, 45.0);
        Assert.NotEmpty(SceneOverlap.Find(scene, Catalog));
        Assert.Contains(SceneOverlap.Find(scene, Catalog), pair => pair.First.Id == across.Id || pair.Second.Id == across.Id);
    }

    [Fact]
    public void A_belt_already_at_45_degrees_clicks_to_the_left_exit_only()
    {
        var scene = new Scene();
        Free(scene, "popup_wheel_sorter", 0.0, 0.0);
        double d = Math.Sqrt(0.5);
        double ex = Exit45;
        SceneItem belt = Free(scene, "belt_conveyor_2m", 9.0, 9.0, 45.0);

        AssertAt(Drag(scene, belt, ex + d + 0.03, -0.4 - d), ex + d, -0.4 - d, 45.0);
        Assert.Null(Drag(scene, belt, ex + d + 0.03, 0.4 + d));
    }

    [Fact]
    public void A_belt_whose_out_is_at_a_slanted_exit_does_not_click_and_two_plain_belts_at_45_degrees_still_do_not()
    {
        double ex = Exit45;
        var scene = new Scene();
        Free(scene, "popup_wheel_sorter", 0.0, 0.0);
        SceneItem belt = Free(scene, "belt_conveyor_2m", 9.0, 9.0);
        Assert.Null(Drag(scene, belt, ex - 0.95, -0.4));                                    // its out (x + 1) next to the left exit

        var plain = new Scene();
        Free(plain, "belt_conveyor_2m", 0.0, 0.0);
        SceneItem tilted = Free(plain, "belt_conveyor_2m", 9.0, 9.0, 45.0);
        Assert.Null(Drag(plain, tilted, 2.0, 0.0));
    }

    [Fact]
    public void A_belt_after_a_belt_at_45_degrees_turns_to_45_degrees_to_click_on_its_out()
    {
        double ex = Exit45;
        var scene = new Scene();
        Free(scene, "popup_wheel_sorter", 0.0, 0.0);
        SceneItem slanted = Free(scene, "belt_conveyor_2m", 9.0, 9.0);
        PortSnap? first = Drag(scene, slanted, ex + 1.05, -0.4);
        scene.Place(slanted.Id, first!.X, first.Z, first.Yaw);

        ScenePort outEnd = ScenePorts.Ports(scene.Find(slanted.Id)!, Catalog.Get("belt_conveyor_2m")).Single(p => !p.IsIn);
        SceneItem next = Free(scene, "belt_conveyor_2m", 20.0, 20.0);
        // The next belt's in lies 1 m behind its origin; held 5 cm beside the out of the slanted belt it turns about that end.
        PortSnap? snap = Drag(scene, next, outEnd.X + 1.05, outEnd.Z);

        Assert.NotNull(snap);
        Assert.Equal(45.0, snap!.Yaw, 6);
        SceneItem placed = Free(scene, "belt_conveyor_2m", snap.X, snap.Z, snap.Yaw);
        ScenePort inEnd = ScenePorts.Ports(placed, Catalog.Get("belt_conveyor_2m")).Single(p => p.IsIn);
        Assert.Equal(outEnd.X, inEnd.X, 2);
        Assert.Equal(outEnd.Z, inEnd.Z, 2);
    }

    [Fact]
    public void A_new_roller_conveyor_from_the_library_clicks_to_a_turntable()
    {
        var scene = new Scene();
        Free(scene, "turntable", 1.9, 0.0);

        PortSnap? snap = ScenePorts.SnapNew(scene, Catalog, Catalog.Get("roller_conveyor_2m"), 0.0, 0.0, 0.05);
        AssertAt(snap, 0.0, 0.0, 0.0);
    }

    // ---- snapping

    [Fact]
    public void A_curve_clicks_onto_the_end_of_a_belt_as_in_the_scenes_example()
    {
        // SCENES.md: a belt along +X ending at x = 1, z = 0, and a curve with radius 1.0 m → centre (1, -1), yaw 270.
        var scene = new Scene();
        Add(scene, "belt_conveyor_4m", -1.0, 0.0);
        SceneItem curve = Add(scene, "belt_conveyor_curved", 5.0, 5.0, 270.0);

        PortSnap? snap = ScenePorts.Snap(scene, Catalog, new[] { curve.Id }, curve.Id, 1.1, -0.9);

        AssertAt(snap, 1.0, -1.0, 270.0);
        Assert.Equal(0.0, snap!.TurnDegrees, 6);
        Assert.Equal((1.0, 0.0), (Math.Round(snap.PortX, 6), Math.Round(snap.PortZ, 6)));
    }

    [Fact]
    public void A_curve_that_points_the_wrong_way_is_turned_in_quarter_turns()
    {
        var scene = new Scene();
        Add(scene, "belt_conveyor_4m", -1.0, 0.0);
        SceneItem curve = Add(scene, "belt_conveyor_curved", 5.0, 5.0);       // yaw 0

        PortSnap? snap = ScenePorts.Snap(scene, Catalog, new[] { curve.Id }, curve.Id, 1.1, -0.9);

        AssertAt(snap, 1.0, -1.0, 270.0);
        Assert.Equal(270.0, snap!.TurnDegrees, 6);
    }

    [Fact]
    public void A_belt_after_the_curve_clicks_onto_its_out()
    {
        var scene = new Scene();
        Add(scene, "belt_conveyor_4m", -1.0, 0.0);
        SceneItem curve = Add(scene, "belt_conveyor_curved", 0.0, 0.0, 270.0);
        scene.Place(curve.Id, 1.0, -1.0, 270.0);
        SceneItem belt = Add(scene, "belt_conveyor_2m", 5.0, 5.0, 90.0);        // runs along -Z

        // The curve leaves at (2, -1) towards -Z; a 2 m belt along -Z starts there with its centre at (2, -2).
        PortSnap? snap = ScenePorts.Snap(scene, Catalog, new[] { belt.Id }, belt.Id, 2.1, -2.15);

        AssertAt(snap, 2.0, -2.0, 90.0);
    }

    [Theory]
    [InlineData(0.2, true)]
    [InlineData(0.25, true)]
    [InlineData(0.3, false)]
    public void Belt_onto_belt_in_line_clicks_within_a_quarter_metre(double gap, bool clicks)
    {
        var scene = new Scene();
        Add(scene, "belt_conveyor_2m", 0.0, 0.0);
        SceneItem moving = Add(scene, "belt_conveyor_2m", 5.0, 5.0);

        PortSnap? snap = ScenePorts.Snap(scene, Catalog, new[] { moving.Id }, moving.Id, 2.0 + gap, 0.0);

        if (clicks)
        {
            AssertAt(snap, 2.0, 0.0, 0.0);
        }
        else
        {
            Assert.Null(snap);
        }
    }

    [Fact]
    public void Two_belts_whose_flows_meet_head_on_never_click()
    {
        var scene = new Scene();
        Add(scene, "belt_conveyor_2m", 0.0, 0.0);
        SceneItem moving = Add(scene, "belt_conveyor_2m", 5.0, 5.0, 180.0);    // its out faces the out of the first

        Assert.Null(ScenePorts.Snap(scene, Catalog, new[] { moving.Id }, moving.Id, 2.0, 0.0));
        Assert.Null(ScenePorts.Snap(scene, Catalog, new[] { moving.Id }, moving.Id, 2.005, 0.0));
        Assert.Null(ScenePorts.Snap(scene, Catalog, new[] { moving.Id }, moving.Id, -2.0, 0.0));
    }

    [Fact]
    public void A_two_way_belt_clicks_at_both_ends()
    {
        var scene = new Scene();
        SceneItem twoWay = Add(scene, "belt_conveyor_2m", 0.0, 0.0);
        SceneItem after = Add(scene, "belt_conveyor_2m", 5.0, 5.0);
        SceneItem before = Add(scene, "belt_conveyor_2m", 5.0, 9.0, 180.0);    // runs along -X, into the back of the first

        Assert.Null(ScenePorts.Snap(scene, Catalog, new[] { before.Id }, before.Id, -2.1, 0.0));

        scene.SetParam(twoWay.Id, SceneTags.TwoWay, 1.0);
        AssertAt(ScenePorts.Snap(scene, Catalog, new[] { after.Id }, after.Id, 2.1, 0.0), 2.0, 0.0, 0.0);
        AssertAt(ScenePorts.Snap(scene, Catalog, new[] { before.Id }, before.Id, -2.1, 0.0), -2.0, 0.0, 180.0);
    }

    [Fact]
    public void A_belt_two_centimetres_higher_does_not_click()
    {
        var scene = new Scene();
        Add(scene, "belt_conveyor_2m", 0.0, 0.0);
        SceneItem moving = Add(scene, "belt_conveyor_2m", 5.0, 5.0);
        int index = scene.Items.FindIndex(item => item.Id == moving.Id);
        scene.Items[index] = moving with { Y = moving.Y + 0.02 };

        Assert.Null(ScenePorts.Snap(scene, Catalog, new[] { moving.Id }, moving.Id, 2.1, 0.0));

        scene.Items[index] = moving with { Y = moving.Y + 0.005 };              // within a centimetre
        Assert.NotNull(ScenePorts.Snap(scene, Catalog, new[] { moving.Id }, moving.Id, 2.1, 0.0));
    }

    [Fact]
    public void A_belt_does_not_click_onto_a_roller_conveyor_on_the_floor()
    {
        var scene = new Scene();
        Add(scene, "roller_conveyor_2m", 0.0, 0.0);                             // surface at 0.5 m, the belt at 0.8 m
        SceneItem moving = Add(scene, "belt_conveyor_2m", 5.0, 5.0);

        Assert.Null(ScenePorts.Snap(scene, Catalog, new[] { moving.Id }, moving.Id, 2.1, 0.0));
    }

    [Fact]
    public void A_port_that_is_already_taken_does_not_click()
    {
        var scene = new Scene();
        Add(scene, "belt_conveyor_2m", 0.0, 0.0);
        Add(scene, "belt_conveyor_2m", 2.0, 0.0);                               // already on the out at (1, 0)
        SceneItem moving = Add(scene, "belt_conveyor_2m", 5.0, 5.0);

        Assert.Null(ScenePorts.Snap(scene, Catalog, new[] { moving.Id }, moving.Id, 2.1, 0.0));
        AssertAt(ScenePorts.Snap(scene, Catalog, new[] { moving.Id }, moving.Id, 4.1, 0.0), 4.0, 0.0, 0.0);   // the free end
    }

    [Fact]
    public void The_group_being_dragged_is_not_something_to_click_onto()
    {
        var scene = new Scene();
        SceneItem a = Add(scene, "belt_conveyor_2m", 0.0, 0.0);
        SceneItem b = Add(scene, "belt_conveyor_2m", 2.0, 0.0);

        // Dragging both: nothing else is left to click onto.
        Assert.Null(ScenePorts.Snap(scene, Catalog, new[] { a.Id, b.Id }, a.Id, 0.1, 0.0));
        // Alone, a clicks back onto b: b's in is free while a is being dragged.
        AssertAt(ScenePorts.Snap(scene, Catalog, new[] { a.Id }, a.Id, 0.1, 0.0), 0.0, 0.0, 0.0);
    }

    [Fact]
    public void Of_two_candidates_the_nearest_wins()
    {
        var scene = new Scene();
        SceneItem upper = Add(scene, "belt_conveyor_2m", 0.0, 0.0);
        scene.Place(upper.Id, 0.0, 0.15, 0.0);                                  // out at (1, 0.15)
        Add(scene, "belt_conveyor_2m", 0.0, -1.0);
        SceneItem lower = scene.Items[^1];
        scene.Place(lower.Id, 0.0, -0.05, 0.0);                                 // out at (1, -0.05)
        SceneItem moving = Add(scene, "belt_conveyor_2m", 5.0, 5.0);

        AssertAt(ScenePorts.Snap(scene, Catalog, new[] { moving.Id }, moving.Id, 2.0, 0.0), 2.0, -0.05, 0.0);
        AssertAt(ScenePorts.Snap(scene, Catalog, new[] { moving.Id }, moving.Id, 2.0, 0.1), 2.0, 0.15, 0.0);
    }

    [Theory]
    [InlineData(90.0, 0.1, -2.1, 0.0, -2.0)]
    [InlineData(180.0, -2.1, 0.1, -2.0, 0.0)]
    [InlineData(270.0, -0.1, 2.1, 0.0, 2.0)]
    public void Turned_belts_click_in_line(double yaw, double x, double z, double expectedX, double expectedZ)
    {
        var scene = new Scene();
        Add(scene, "belt_conveyor_2m", 0.0, 0.0, yaw);
        SceneItem moving = Add(scene, "belt_conveyor_2m", 5.0, 5.0, yaw);

        AssertAt(ScenePorts.Snap(scene, Catalog, new[] { moving.Id }, moving.Id, x, z), expectedX, expectedZ, yaw);
    }

    [Fact]
    public void A_straight_belt_is_never_turned_to_fit()
    {
        var scene = new Scene();
        Add(scene, "belt_conveyor_2m", 0.0, 0.0);
        SceneItem moving = Add(scene, "belt_conveyor_2m", 5.0, 5.0, 90.0);      // across the first

        Assert.Null(ScenePorts.Snap(scene, Catalog, new[] { moving.Id }, moving.Id, 2.0, 0.0));
    }

    private static (double X, double Z) OutOf(SceneItem item) => EndOf(item, "belt_conveyor_2m", false);

    private static (double X, double Z) EndOf(SceneItem item, string asset, bool isIn)
    {
        ScenePort port = ScenePorts.Ports(item, Catalog.Get(asset)).First(p => p.IsIn == isIn);
        return (port.X, port.Z);
    }

    /// <summary>Applies a click like the editor: the origin to the millimetre, the yaw as stored.</summary>
    private static void Apply(Scene scene, SceneItem item, PortSnap snap) => scene.Place(item.Id, snap.X, snap.Z, snap.Yaw);

    [Theory]
    [InlineData(30.0)]
    [InlineData(37.0)]
    [InlineData(115.0)]
    public void A_belt_takes_the_angle_of_the_end_it_clicks_onto(double angle)
    {
        var scene = new Scene();
        SceneItem first = Add(scene, "belt_conveyor_2m", 0.0, 0.0, angle);
        SceneItem moving = Add(scene, "belt_conveyor_2m", 5.0, 5.0);                 // yaw 0
        (double endX, double endZ) = OutOf(first);

        PortSnap? snap = ScenePorts.Snap(scene, Catalog, new[] { moving.Id }, moving.Id, endX + 1.05, endZ + 0.05);

        Assert.NotNull(snap);
        Assert.Equal(angle, snap!.Yaw, 6);
        Apply(scene, moving, snap);
        (double inX, double inZ) = EndOf(scene.Find(moving.Id)!, "belt_conveyor_2m", true);
        Assert.InRange(inX - endX, -0.001, 0.001);
        Assert.InRange(inZ - endZ, -0.001, 0.001);
    }

    [Fact]
    public void A_belt_off_the_quarter_turns_turns_to_the_end_of_a_belt_along_an_axis()
    {
        var scene = new Scene();
        Add(scene, "belt_conveyor_2m", 0.0, 0.0);                                    // out at (1, 0)
        SceneItem moving = Add(scene, "belt_conveyor_2m", 5.0, 5.0, 30.0);

        PortSnap? snap = ScenePorts.Snap(scene, Catalog, new[] { moving.Id }, moving.Id, 1.9, -0.45);

        Assert.NotNull(snap);
        Assert.Equal(0.0, snap!.Yaw, 6);
        Apply(scene, moving, snap);
        Assert.InRange(scene.Find(moving.Id)!.X - 2.0, -0.001, 0.001);
        Assert.InRange(scene.Find(moving.Id)!.Z, -0.001, 0.001);
    }

    [Fact]
    public void A_belt_a_degree_off_the_end_it_clicks_onto_is_turned_exactly()
    {
        var scene = new Scene();
        SceneItem first = Add(scene, "belt_conveyor_2m", 0.0, 0.0, 30.0);
        SceneItem moving = Add(scene, "belt_conveyor_2m", 5.0, 5.0, 31.0);
        (double endX, double endZ) = OutOf(first);

        PortSnap? snap = ScenePorts.Snap(scene, Catalog, new[] { moving.Id }, moving.Id, endX + 0.87 + 0.1, endZ - 0.5 + 0.05);

        Assert.Equal(30.0, snap!.Yaw, 6);
    }

    [Fact]
    public void A_belt_across_a_belt_at_an_angle_does_not_click()
    {
        var scene = new Scene();
        Add(scene, "belt_conveyor_2m", 0.0, 0.0);
        SceneItem moving = Add(scene, "belt_conveyor_2m", 5.0, 5.0, 45.0);

        Assert.Null(ScenePorts.Snap(scene, Catalog, new[] { moving.Id }, moving.Id, 2.0, 0.0));
    }

    [Fact]
    public void A_curve_clicks_onto_a_belt_at_30_degrees_a_quarter_turn_further()
    {
        var scene = new Scene();
        SceneItem belt = Add(scene, "belt_conveyor_2m", 0.0, 0.0, 30.0);
        SceneItem curve = Add(scene, "belt_conveyor_curved", 5.0, 5.0);               // yaw 0
        (double endX, double endZ) = OutOf(belt);

        double radius = Catalog.Get("belt_conveyor_curved").Param("radius", 0.0);
        double turned = 300.0 * Math.PI / 180.0;
        PortSnap? snap = ScenePorts.Snap(scene, Catalog, new[] { curve.Id }, curve.Id,
            endX - radius * Math.Cos(turned) + 0.05, endZ + radius * Math.Sin(turned) + 0.05);

        Assert.NotNull(snap);
        Assert.Equal(0.0, (snap!.Yaw - 30.0) % 90.0, 6);
        Apply(scene, curve, snap);
        (double inX, double inZ) = EndOf(scene.Find(curve.Id)!, "belt_conveyor_curved", true);
        Assert.InRange(inX - endX, -0.001, 0.001);
        Assert.InRange(inZ - endZ, -0.001, 0.001);
    }

    [Fact]
    public void Three_belts_in_a_row_at_30_degrees_meet_within_a_millimetre()
    {
        var scene = new Scene();
        SceneItem first = Add(scene, "belt_conveyor_2m", 0.0, 0.0, 30.0);
        SceneItem previous = first;
        for (int i = 0; i < 2; i++)
        {
            SceneItem next = Add(scene, "belt_conveyor_2m", 8.0 + i, 8.0);
            (double endX, double endZ) = OutOf(previous);
            PortSnap? snap = ScenePorts.Snap(scene, Catalog, new[] { next.Id }, next.Id, endX + 1.05, endZ + 0.05);
            Assert.NotNull(snap);
            Apply(scene, next, snap!);
            previous = scene.Find(next.Id)!;
            (double inX, double inZ) = EndOf(previous, "belt_conveyor_2m", true);
            Assert.True(Math.Abs(inX - endX) < 0.001 && Math.Abs(inZ - endZ) < 0.001, $"gap at belt {i + 1}");
            Assert.Equal(30.0, previous.Yaw, 6);
        }
    }

    [Fact]
    public void A_group_of_three_dragged_to_an_end_at_30_degrees_turns_and_shifts_as_one()
    {
        var scene = new Scene();
        SceneItem target = Add(scene, "belt_conveyor_2m", 0.0, 0.0, 30.0);
        SceneItem a = Add(scene, "belt_conveyor_2m", 5.0, 5.0);
        SceneItem b = Add(scene, "belt_conveyor_2m", 7.0, 5.0);
        SceneItem c = Add(scene, "diffuse_sensor", 6.0, 5.75);
        string[] group = { a.Id, b.Id, c.Id };
        double[] before = group.Select(id => Distance(scene.Find(id)!, scene.Find(a.Id)!)).ToArray();
        (double endX, double endZ) = OutOf(target);

        PortSnap? snap = ScenePorts.Snap(scene, Catalog, group, a.Id, endX + 1.0, endZ + 0.05);
        Assert.NotNull(snap);
        Assert.Equal(30.0, snap!.Yaw, 6);
        scene.TransformMany(group, a.X, a.Z, snap.TurnDegrees, snap.X - a.X, snap.Z - a.Z);

        SceneItem movedA = scene.Find(a.Id)!;
        double[] after = group.Select(id => Distance(scene.Find(id)!, movedA)).ToArray();
        Assert.Equal(before, after, (p, q) => Math.Abs(p - q) < 0.002);
        Assert.Equal(30.0, scene.Find(b.Id)!.Yaw, 6);
        Assert.Equal(30.0, scene.Find(c.Id)!.Yaw, 6);
        (double inX, double inZ) = EndOf(movedA, "belt_conveyor_2m", true);
        Assert.InRange(inX - endX, -0.001, 0.001);
        Assert.InRange(inZ - endZ, -0.001, 0.001);
    }

    [Fact]
    public void A_new_belt_from_the_library_clicks_too()
    {
        var scene = new Scene();
        Add(scene, "belt_conveyor_2m", 0.0, 0.0);

        AssertAt(ScenePorts.SnapNew(scene, Catalog, Catalog.Get("spur_conveyor"), 0.0, 1.9, 0.1), 1.8, 0.0, 0.0);
        Assert.Null(ScenePorts.SnapNew(scene, Catalog, Catalog.Get("roller_conveyor_2m"), 0.0, 2.0, 0.0));
    }

    [Fact]
    public void A_group_of_three_moves_and_turns_as_one()
    {
        var scene = new Scene();
        Add(scene, "belt_conveyor_4m", -1.0, 0.0);                              // out at (1, 0)
        SceneItem curve = Add(scene, "belt_conveyor_curved", 5.0, 5.0);         // yaw 0: has to turn 270
        SceneItem belt = Add(scene, "belt_conveyor_2m", 5.0, 3.0, 90.0);
        SceneItem sensor = Add(scene, "diffuse_sensor", 6.0, 5.0);
        string[] group = { curve.Id, belt.Id, sensor.Id };
        double[] before = group.Select(id => Distance(scene.Find(id)!, scene.Find(curve.Id)!)).ToArray();

        PortSnap? snap = ScenePorts.Snap(scene, Catalog, group, curve.Id, 1.1, -0.9);
        AssertAt(snap, 1.0, -1.0, 270.0);
        scene.TransformMany(group, curve.X, curve.Z, snap!.TurnDegrees, snap.X - curve.X, snap.Z - curve.Z);

        SceneItem movedCurve = scene.Find(curve.Id)!;
        Assert.Equal((1.0, -1.0, 270.0), (movedCurve.X, movedCurve.Z, movedCurve.Yaw));
        double[] after = group.Select(id => Distance(scene.Find(id)!, movedCurve)).ToArray();
        Assert.Equal(before, after, (a, b) => Math.Abs(a - b) < 0.002);
        Assert.Equal(0.0, scene.Find(belt.Id)!.Yaw, 6);                         // 90 + 270
        Assert.Equal(270.0, scene.Find(sensor.Id)!.Yaw, 6);
        // Turned 270 (+X towards +Z) about the curve: the belt 2 m in -Z of the curve is now 2 m in +X of it.
        Assert.Equal(3.0, scene.Find(belt.Id)!.X, 3);
        Assert.Equal(-1.0, scene.Find(belt.Id)!.Z, 3);
    }

    [Fact]
    public void A_group_moved_without_a_turn_shifts_all_by_the_same_amount()
    {
        var scene = new Scene();
        Add(scene, "belt_conveyor_2m", 0.0, 0.0);
        SceneItem a = Add(scene, "belt_conveyor_2m", 5.0, 5.0);
        SceneItem b = Add(scene, "belt_conveyor_2m", 7.0, 5.0);
        SceneItem c = Add(scene, "diffuse_sensor", 6.0, 5.75);
        string[] group = { a.Id, b.Id, c.Id };

        PortSnap? snap = ScenePorts.Snap(scene, Catalog, group, a.Id, 2.1, 0.05);
        AssertAt(snap, 2.0, 0.0, 0.0);
        scene.TransformMany(group, a.X, a.Z, snap!.TurnDegrees, snap.X - a.X, snap.Z - a.Z);

        Assert.Equal((2.0, 0.0), (scene.Find(a.Id)!.X, scene.Find(a.Id)!.Z));
        Assert.Equal((4.0, 0.0), (scene.Find(b.Id)!.X, scene.Find(b.Id)!.Z));
        Assert.Equal((3.0, 0.75), (scene.Find(c.Id)!.X, scene.Find(c.Id)!.Z));
    }

    [Fact]
    public void Moving_a_clicked_together_group_keeps_the_ends_together()
    {
        var scene = new Scene();
        SceneItem belt = Add(scene, "belt_conveyor_4m", 0.0, 0.0);              // out at (2, 0)
        SceneItem spur = Add(scene, "spur_conveyor", 5.0, 5.0);
        scene.Place(spur.Id, 2.8, 0.0, 0.0);                                     // 1.6 m: centre off the grid

        scene.MoveMany(new[] { belt.Id, spur.Id }, 1.0, 0.25);

        Assert.Equal((1.0, 0.25), (scene.Find(belt.Id)!.X, scene.Find(belt.Id)!.Z));
        Assert.Equal((3.8, 0.25), (scene.Find(spur.Id)!.X, scene.Find(spur.Id)!.Z));
    }

    private static (Scene Scene, string[] Ids) ClickedPair()
    {
        var scene = new Scene();
        SceneItem belt = Add(scene, "belt_conveyor_4m", 0.0, 0.0);              // out at (2, 0)
        SceneItem spur = Add(scene, "spur_conveyor", 5.0, 5.0);
        scene.Place(spur.Id, 2.8, 0.0, 0.0);                                     // 1.6 m: centre off the grid
        return (scene, new[] { belt.Id, spur.Id });
    }

    private static bool EndsMeet(Scene scene, string fromId, string toId)
    {
        SceneItem from = scene.Find(fromId)!;
        SceneItem to = scene.Find(toId)!;
        var outs = ScenePorts.Ports(from, Catalog.Get(from.Asset)).Where(p => !p.IsIn);
        var ins = ScenePorts.Ports(to, Catalog.Get(to.Asset)).Where(p => p.IsIn).ToArray();
        return outs.Any(o => ins.Any(i => Math.Abs(o.X - i.X) < 0.0015 && Math.Abs(o.Z - i.Z) < 0.0015));
    }

    [Fact]
    public void Turning_a_clicked_together_group_keeps_the_ends_together()
    {
        (Scene scene, string[] ids) = ClickedPair();
        (double cx, double cz) = scene.Centre(ids);

        scene.RotateMany(ids, 90.0, cx, cz);

        Assert.True(EndsMeet(scene, ids[0], ids[1]));
    }

    [Fact]
    public void Duplicating_or_pasting_a_clicked_together_group_keeps_the_ends_together()
    {
        (Scene scene, string[] ids) = ClickedPair();

        var copies = scene.DuplicateMany(ids, 0.5, 2.0);
        Assert.True(EndsMeet(scene, copies[0].Id, copies[1].Id));

        var pasted = scene.PasteMany(ids.Select(id => scene.Find(id)!).ToArray(), -3.1, -2.6);
        Assert.True(EndsMeet(scene, pasted[0].Id, pasted[1].Id));
    }

    [Fact]
    public void Place_keeps_positions_off_the_grid_to_the_millimetre()
    {
        var scene = new Scene();
        SceneItem belt = Add(scene, "spur_conveyor", 0.0, 0.0);

        scene.Place(belt.Id, 1.80004, -0.1234, 450.0);

        Assert.Equal((1.8, -0.123, 90.0), (scene.Find(belt.Id)!.X, scene.Find(belt.Id)!.Z, scene.Find(belt.Id)!.Yaw));
    }

    private static double Distance(SceneItem a, SceneItem b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Z - b.Z) * (a.Z - b.Z));
}

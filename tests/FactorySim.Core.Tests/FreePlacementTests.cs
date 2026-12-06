using FactorySim.Core.Scenes;

namespace FactorySim.Core.Tests;

/// <summary>Plan 41: the scene operations with a placement mode. Without a mode everything snaps to the grid as before.</summary>
public class FreePlacementTests
{
    private static readonly AssetCatalog Catalog =
        AssetCatalog.FromJson(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "catalog.json")));

    private const double Tolerance = 1e-9;

    /// <summary>Two belts and a remover that stand off the grid, to the millimetre.</summary>
    private static (Scene Scene, string[] Ids) OffGridLine()
    {
        var scene = new Scene();
        SceneItem a = scene.Add(Catalog.Get("belt_conveyor_2m"), 0, 0);
        SceneItem b = scene.Add(Catalog.Get("belt_conveyor_2m"), 0, 0);
        SceneItem c = scene.Add(Catalog.Get("remover_hood_1m0"), 0, 0);
        scene.Place(a.Id, 0.37, 0.42, 0.0);
        scene.Place(b.Id, 2.37, 0.42, 0.0);
        scene.Place(c.Id, 3.62, 0.42, 0.0);
        return (scene, new[] { a.Id, b.Id, c.Id });
    }

    [Fact]
    public void Without_a_mode_adding_still_snaps_to_the_grid()
    {
        var scene = new Scene();

        SceneItem item = scene.Add(Catalog.Get("belt_conveyor_2m"), 0.37, -1.234);

        Assert.Equal((0.25, -1.25), (item.X, item.Z));
    }

    [Fact]
    public void Free_adding_keeps_the_place_to_the_millimetre()
    {
        var scene = new Scene();

        SceneItem item = scene.Add(Catalog.Get("belt_conveyor_2m"), 0.37, -1.234, mode: PlacementMode.Free);

        Assert.Equal((0.37, -1.234), (item.X, item.Z));
    }

    [Fact]
    public void Grid_adding_follows_the_size_of_the_grid()
    {
        var scene = new Scene();

        SceneItem item = scene.Add(Catalog.Get("belt_conveyor_2m"), 0.37, 3.62, mode: PlacementMode.Grid, grid: 0.5);

        Assert.Equal((0.5, 3.5), (item.X, item.Z));
    }

    [Fact]
    public void Free_moving_and_pasting_keep_the_place_and_the_default_snaps()
    {
        var scene = new Scene();
        SceneItem item = scene.Add(Catalog.Get("pusher"), 0, 0);

        Assert.Equal((0.37, -1.234), (scene.Move(item.Id, 0.37, -1.234, PlacementMode.Free).X, scene.Find(item.Id)!.Z));
        Assert.Equal((0.25, -1.25), (scene.Move(item.Id, 0.37, -1.234).X, scene.Find(item.Id)!.Z));

        SceneItem free = scene.Paste(item, 1.111, 3.333, PlacementMode.Free);
        SceneItem grid = scene.Paste(item, 1.111, 3.333);
        Assert.Equal((1.111, 3.333), (free.X, free.Z));
        Assert.Equal((1.0, 3.25), (grid.X, grid.Z));
    }

    [Fact]
    public void The_centre_of_a_group_is_the_exact_middle_in_free_and_on_the_grid_otherwise()
    {
        var scene = new Scene();
        SceneItem a = scene.Add(Catalog.Get("pusher"), 0, 0);
        SceneItem b = scene.Add(Catalog.Get("pusher"), 0, 0);
        scene.Place(a.Id, 0.37, 0.42, 0.0);
        scene.Place(b.Id, 1.234, 0.5, 0.0);
        string[] ids = { a.Id, b.Id };

        Assert.Equal((0.802, 0.46), scene.Centre(ids, PlacementMode.Free));
        Assert.Equal((0.75, 0.5), scene.Centre(ids));
        Assert.Equal((0.75, 0.5), scene.Centre(ids, PlacementMode.Grid));
        Assert.Equal((1.0, 0.5), scene.Centre(ids, PlacementMode.Grid, 0.5));
    }

    [Fact]
    public void Free_pasting_a_group_puts_the_middle_on_the_place_and_keeps_the_distances()
    {
        (Scene scene, string[] ids) = OffGridLine();
        SceneItem[] sources = ids.Select(id => scene.Find(id)!).ToArray();

        IReadOnlyList<SceneItem> pasted = scene.PasteMany(sources, 5.123, 2.456, PlacementMode.Free);

        (double cx, double cz) = scene.Centre(pasted.Select(item => item.Id), PlacementMode.Free);
        Assert.Equal(5.123, cx, 3);
        Assert.Equal(2.456, cz, 3);
        for (int i = 1; i < sources.Length; i++)
        {
            Assert.Equal(sources[i].X - sources[0].X, pasted[i].X - pasted[0].X, 6);
            Assert.Equal(sources[i].Z - sources[0].Z, pasted[i].Z - pasted[0].Z, 6);
        }
    }

    [Fact]
    public void Pasting_a_group_without_a_mode_still_lands_on_the_grid()
    {
        (Scene scene, string[] ids) = OffGridLine();
        SceneItem[] sources = ids.Select(id => scene.Find(id)!).ToArray();

        IReadOnlyList<SceneItem> pasted = scene.PasteMany(sources, 5.123, 2.456);

        (double cx, double cz) = scene.Centre(pasted.Select(item => item.Id));
        Assert.Equal((5.0, 2.5), (cx, cz));
    }

    [Fact]
    public void Four_quarter_turns_about_the_exact_middle_come_back_where_they_started()
    {
        (Scene scene, string[] ids) = OffGridLine();
        (double X, double Z)[] before = ids.Select(id => (scene.Find(id)!.X, scene.Find(id)!.Z)).ToArray();

        for (int turn = 0; turn < 4; turn++)
        {
            (double cx, double cz) = scene.Centre(ids, PlacementMode.Free);
            scene.RotateMany(ids, 90.0, cx, cz);
        }

        for (int i = 0; i < ids.Length; i++)
        {
            Assert.Equal(before[i].X, scene.Find(ids[i])!.X, Tolerance);
            Assert.Equal(before[i].Z, scene.Find(ids[i])!.Z, Tolerance);
            Assert.Equal(0.0, scene.Find(ids[i])!.Yaw, Tolerance);
        }
    }

    [Fact]
    public void Moving_one_axis_leaves_the_other_exactly_where_it_was_in_both_modes()
    {
        var scene = new Scene();
        SceneItem item = scene.Add(Catalog.Get("pusher"), 0, 0);
        scene.Place(item.Id, 2.8, -1.234, 0.0);

        SceneItem gridX = scene.MoveX(item.Id, 1.1, PlacementMode.Grid);
        Assert.Equal((1.0, -1.234), (gridX.X, gridX.Z));

        SceneItem freeX = scene.MoveX(item.Id, 1.1049, PlacementMode.Free);
        Assert.Equal((1.105, -1.234), (freeX.X, freeX.Z));

        SceneItem gridZ = scene.MoveZ(item.Id, 3.1, PlacementMode.Grid, 0.5);
        Assert.Equal((1.105, 3.0), (gridZ.X, gridZ.Z));

        SceneItem freeZ = scene.MoveZ(item.Id, 2.3456, PlacementMode.Free);
        Assert.Equal((1.105, 2.346), (freeZ.X, freeZ.Z));
    }

    [Fact]
    public void A_scene_with_places_off_the_grid_goes_through_the_file_unchanged()
    {
        (Scene scene, string[] ids) = OffGridLine();

        Scene again = Scene.FromJson(scene.ToJson());

        for (int i = 0; i < ids.Length; i++)
        {
            Assert.Equal(scene.Find(ids[i])!.X, again.Find(ids[i])!.X);
            Assert.Equal(scene.Find(ids[i])!.Z, again.Find(ids[i])!.Z);
        }

        Assert.Contains("\"version\": 1", scene.ToJson());
    }

    [Fact]
    public void A_block_placed_free_lands_off_the_grid_with_the_same_distances()
    {
        (Scene source, string[] ids) = OffGridLine();
        SceneBlock block = SceneBlocks.FromSelection(source, ids, "Lijn", string.Empty);
        var scene = new Scene();

        BlockPlacement free = SceneBlocks.Place(scene, block, Catalog, 2.37, -3.37, 0.0, PlacementMode.Free);
        BlockPlacement grid = SceneBlocks.Place(scene, block, Catalog, 2.37, -3.37, 0.0);

        (double cx, double cz) = scene.Centre(free.Items.Select(item => item.Id), PlacementMode.Free);
        Assert.Equal(2.37, cx, 3);
        Assert.Equal(-3.37, cz, 3);
        Assert.Equal(source.Find(ids[1])!.X - source.Find(ids[0])!.X, free.Items[1].X - free.Items[0].X, 6);
        (double gx, double gz) = scene.Centre(grid.Items.Select(item => item.Id));
        Assert.Equal((2.25, -3.25), (gx, gz));
    }

    [Fact]
    public void A_belt_that_stands_off_the_grid_has_ends_where_another_belt_clicks_exactly()
    {
        var scene = new Scene();
        SceneItem belt = scene.Add(Catalog.Get("belt_conveyor_2m"), 0, 0);
        scene.Place(belt.Id, 0.37, 0.42, 0.0);

        PortSnap? snap = ScenePorts.SnapNew(scene, Catalog, Catalog.Get("belt_conveyor_2m"), 0.0, 2.45, 0.5);

        Assert.NotNull(snap);
        Assert.Equal(2.37, snap!.X, 6);
        Assert.Equal(0.42, snap.Z, 6);
    }
}

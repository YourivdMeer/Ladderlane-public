using FactorySim.Core.Assignments;
using FactorySim.Core.Scenes;

namespace FactorySim.Core.Tests.Assignments;

/// <summary>Plan 84 (B1): how the seed of a scenario reaches the emitters of a scene with more than one.</summary>
public class ScenarioSeedsTests
{
    private static readonly AssetCatalog Catalog = AssignmentFixtures.Catalog();

    private static double SeedOf(Scene scene, string id) => scene.Find(id)!.Param("seed", Catalog.Find(scene.Find(id)!.Asset)!, double.NaN);

    [Theory]
    [InlineData(7, 0, 7)]
    [InlineData(7, 1, 8)]
    [InlineData(1, 2, 3)]
    [InlineData(999, 1, 1)]
    [InlineData(998, 3, 2)]
    public void The_first_emitter_gets_the_seed_itself_and_every_next_one_the_next_number_round_the_range(int seed, int index, int expected)
    {
        Assert.Equal(expected, ScenarioSeeds.SeedFor(seed, index));
    }

    [Fact]
    public void A_scene_with_one_emitter_gets_the_seed_of_the_scenario()
    {
        Scene scene = AssignmentFixtures.Mvp();

        ScenarioSeeds.Apply(scene, Catalog, 21);

        Assert.Equal(21.0, SeedOf(scene, "emitter"));
    }

    [Fact]
    public void Emitters_are_numbered_in_the_order_of_the_scene_and_nothing_else_changes()
    {
        Scene scene = AssignmentFixtures.Mvp();
        SceneItem second = scene.Paste(scene.Find("emitter")!, 0.0, 3.0);

        ScenarioSeeds.Apply(scene, Catalog, 998);

        Assert.Equal(998.0, SeedOf(scene, "emitter"));
        Assert.Equal(999.0, SeedOf(scene, second.Id));
        Scene expected = AssignmentFixtures.Mvp();
        SceneItem expectedSecond = expected.Paste(expected.Find("emitter")!, 0.0, 3.0);
        expected.SetParam("emitter", "seed", 998.0);
        expected.SetParam(expectedSecond.Id, "seed", 999.0);
        Assert.Equal(expected.ToJson(), scene.ToJson());         // the interval of the emitters, the belts, everything else as it was
    }

    [Fact]
    public void The_same_scenario_gives_the_same_scene_every_time()
    {
        Scene a = AssignmentFixtures.Mvp();
        Scene b = AssignmentFixtures.Mvp();

        ScenarioSeeds.Apply(a, Catalog, 7);
        ScenarioSeeds.Apply(b, Catalog, 7);

        Assert.Equal(a.ToJson(), b.ToJson());
    }
}

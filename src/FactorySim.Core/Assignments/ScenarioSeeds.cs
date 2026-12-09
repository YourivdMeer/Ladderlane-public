using FactorySim.Core.Scenes;

namespace FactorySim.Core.Assignments;

/// <summary>
/// Plan 84: how the <c>seed</c> of a scenario reaches the emitters of a scene. The first emitter (in the order of the scene's items)
/// gets the seed itself, so a single-emitter scene behaves as if that seed were typed in the editor; every next emitter gets the next
/// number, coming round to 1 after 999. A scene with several random emitters thus gets a different, still fixed, series from each.
/// </summary>
public static class ScenarioSeeds
{
    /// <summary>The seed of emitter number <paramref name="emitterIndex"/> (from 0) for a scenario with this seed.</summary>
    public static int SeedFor(int seed, int emitterIndex) =>
        (seed - AssignmentScenario.MinSeed + emitterIndex) % (AssignmentScenario.MaxSeed - AssignmentScenario.MinSeed + 1) + AssignmentScenario.MinSeed;

    /// <summary>Sets the <c>seed</c> setting of every emitter of the scene; nothing else changes.</summary>
    public static void Apply(Scene scene, AssetCatalog catalog, int seed)
    {
        int index = 0;
        foreach (SceneItem item in scene.Items.ToArray())
        {
            if (catalog.Find(item.Asset)?.Behaviour == AssetBehaviours.Emitter)
            {
                scene.SetParam(item.Id, "seed", SeedFor(seed, index));
                index++;
            }
        }
    }
}

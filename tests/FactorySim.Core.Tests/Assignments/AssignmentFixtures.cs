using FactorySim.Core.Assignments;
using FactorySim.Core.Scenes;

namespace FactorySim.Core.Tests.Assignments;

/// <summary>The catalogue, the MVP scene and a complete assignment for it, for the tests of plan 83.</summary>
internal static class AssignmentFixtures
{
    public static AssetCatalog Catalog() =>
        AssetCatalog.FromJson(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "catalog.json")));

    /// <summary>The MVP scene: removers "End remover" and "Lane remover", tags such as "Conveyor" and "Pusher".</summary>
    public static Scene Mvp() =>
        Scene.FromJson(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "mvp_sorting.fsscene.json")));

    /// <summary>An assignment with one goal of each type, two scenarios to grade and a practice scenario.</summary>
    public const string Full = """
        {
          // comments and a trailing comma are fine in a hand-written file
          "format": "factorysim-assignment",
          "version": 1,
          "title": "Sorteren op hoogte",
          "text": "Duw de hoge dozen naar de zijbaan.",
          "goals": [
            { "id": "low-at-end", "type": "removed", "text": "Minstens 15 lage dozen aan het eind",
              "remover": "End remover", "kinds": ["low"], "min": 15 },
            { "id": "no-high-at-end", "type": "wrong", "text": "Geen hoge doos aan het eind",
              "remover": "End remover", "kinds": ["high"] },
            { "id": "no-falls", "type": "fallen", "text": "Niets valt van de band" },
            { "id": "speed", "type": "throughput", "text": "Minstens 12,5 dozen per minuut", "min": 12.5 },
            { "id": "interlock", "type": "never", "text": "Band en pusher niet tegelijk", "tags": ["Conveyor", "Pusher"] },
          ],
          "practice": { "seed": 1, "duration": 120 },
          "grading": [
            { "seed": 7, "duration": 120 },
            { "name": "Veel hoge dozen", "seed": 21, "duration": 90, "start": false }
          ]
        }
        """;

    /// <summary>The full file after a change to its JSON tree.</summary>
    public static string Edit(Action<System.Text.Json.Nodes.JsonObject> change)
    {
        var options = new System.Text.Json.JsonDocumentOptions { CommentHandling = System.Text.Json.JsonCommentHandling.Skip, AllowTrailingCommas = true };
        var root = (System.Text.Json.Nodes.JsonObject)System.Text.Json.Nodes.JsonNode.Parse(Full, documentOptions: options)!;
        change(root);
        return root.ToJsonString();
    }

    public static Assignment FullAssignment() => AssignmentFile.FromJson(Full);

    /// <summary>The key of the reason a file is refused, or null when it is read.</summary>
    public static string? KeyOf(string json)
    {
        try
        {
            AssignmentFile.FromJson(json);
            return null;
        }
        catch (AssignmentException e)
        {
            return e.Key;
        }
    }
}

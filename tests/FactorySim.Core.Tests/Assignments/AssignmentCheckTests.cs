using System.Text.Json.Nodes;
using FactorySim.Core.Assignments;
using FactorySim.Core.Scenes;

namespace FactorySim.Core.Tests.Assignments;

/// <summary>Plan 83 (A2): an assignment checked against its scene when it is loaded, not only when it is graded.</summary>
public class AssignmentCheckTests
{
    private static readonly AssetCatalog Catalog = AssignmentFixtures.Catalog();

    private static string WithGoal(string goal) => AssignmentFixtures.Edit(root =>
        root["goals"] = new JsonArray(JsonNode.Parse(goal)!));

    private static IReadOnlyList<AssignmentProblem> Check(string json, Scene? scene = null) =>
        AssignmentFile.Check(AssignmentFile.FromJson(json), scene ?? AssignmentFixtures.Mvp(), Catalog);

    [Fact]
    public void The_full_example_fits_the_mvp_scene()
    {
        Assert.Empty(AssignmentFile.Check(AssignmentFixtures.FullAssignment(), AssignmentFixtures.Mvp(), Catalog));
    }

    [Fact]
    public void Load_reads_and_checks_in_one_call()
    {
        Assignment assignment = AssignmentFile.Load(AssignmentFixtures.Full, AssignmentFixtures.Mvp(), Catalog);

        Assert.Equal(5, assignment.Goals.Count);
    }

    [Fact]
    public void A_remover_that_is_not_in_the_scene_is_a_problem_at_load()
    {
        string json = WithGoal("""{ "id": "x", "type": "removed", "text": "t", "remover": "Missing remover", "min": 1 }""");

        AssignmentProblem problem = Assert.Single(Check(json));
        Assert.Equal(AssignmentTexts.RemoverUnknown, problem.Key);
        Assert.Equal("x", problem.Args[0]);
        Assert.Equal("Missing remover", problem.Args[1]);
        Assert.Contains("End remover", problem.Text);       // it says which removers there are

        var e = Assert.Throws<AssignmentException>(() => AssignmentFile.Load(json, AssignmentFixtures.Mvp(), Catalog));
        Assert.Equal(AssignmentTexts.RemoverUnknown, e.Key);
    }

    [Fact]
    public void A_remover_is_found_by_its_exact_name()
    {
        string json = WithGoal("""{ "id": "x", "type": "wrong", "text": "t", "remover": "end remover", "kinds": ["high"] }""");

        Assert.Equal(AssignmentTexts.RemoverUnknown, Assert.Single(Check(json)).Key);
    }

    [Fact]
    public void An_item_that_is_not_a_remover_does_not_count_as_one()
    {
        string json = WithGoal("""{ "id": "x", "type": "removed", "text": "t", "remover": "Conveyor", "min": 1 }""");

        Assert.Equal(AssignmentTexts.RemoverUnknown, Assert.Single(Check(json)).Key);
    }

    [Fact]
    public void Two_removers_with_the_same_name_are_a_problem_because_the_figures_would_merge()
    {
        Scene scene = AssignmentFixtures.Mvp();
        SceneItem end = scene.Items.Single(item => item.Name == "End remover");
        scene.Items.Add(end with { Id = "second-end", X = end.X + 3.0 });
        string json = WithGoal("""{ "id": "x", "type": "removed", "text": "t", "remover": "End remover", "min": 1 }""");

        AssignmentProblem problem = Assert.Single(Check(json, scene));
        Assert.Equal(AssignmentTexts.RemoverDuplicate, problem.Key);
        Assert.Equal("End remover", problem.Args[0]);
    }

    [Fact]
    public void A_tag_that_is_not_in_the_scene_is_a_problem()
    {
        string json = WithGoal("""{ "id": "x", "type": "never", "text": "t", "tags": ["Conveyor", "Nothing here"] }""");

        AssignmentProblem problem = Assert.Single(Check(json));
        Assert.Equal(AssignmentTexts.TagUnknown, problem.Key);
        Assert.Equal("x", problem.Args[0]);
        Assert.Equal("Nothing here", problem.Args[1]);
    }

    [Fact]
    public void Tags_of_sensors_and_of_the_start_panel_are_known_tags()
    {
        string json = WithGoal("""{ "id": "x", "type": "never", "text": "t", "tags": ["Pusher front", "Start button", "Run lamp"] }""");

        Assert.Empty(Check(json));
    }

    [Fact]
    public void A_whole_number_tag_cannot_be_on_so_it_is_a_problem()
    {
        Scene scene = AssignmentFixtures.Mvp();
        CatalogAsset potentiometer = Catalog.Assets.First(asset => asset.Behaviour == AssetBehaviours.Potentiometer);
        SceneItem knob = scene.Add(potentiometer, 0.0, 3.0);
        string json = WithGoal($$"""{ "id": "x", "type": "never", "text": "t", "tags": ["Conveyor", "{{knob.Name}}"] }""");

        AssignmentProblem problem = Assert.Single(Check(json, scene));
        Assert.Equal(AssignmentTexts.TagNotBool, problem.Key);
        Assert.Equal(knob.Name, problem.Args[1]);
    }

    [Fact]
    public void Every_problem_is_listed_and_the_first_one_is_thrown()
    {
        string json = AssignmentFixtures.Edit(root => root["goals"] = new JsonArray(
            JsonNode.Parse("""{ "id": "a", "type": "removed", "text": "t", "remover": "Nope", "min": 1 }"""),
            JsonNode.Parse("""{ "id": "b", "type": "never", "text": "t", "tags": ["Conveyor", "Nope"] }""")));

        Assert.Equal(2, Check(json).Count);

        var e = Assert.Throws<AssignmentException>(() => AssignmentFile.Load(json, AssignmentFixtures.Mvp(), Catalog));
        Assert.Equal(AssignmentTexts.RemoverUnknown, e.Key);
        Assert.Equal(2, e.Problems.Count);
        Assert.Equal(AssignmentTexts.TagUnknown, e.Problems[1].Key);
    }

    [Fact]
    public void A_scene_whose_tags_cannot_be_made_is_reported_instead_of_crashing()
    {
        Scene scene = AssignmentFixtures.Mvp();
        SceneItem pusher = scene.Items.Single(item => item.Name == "Pusher");
        scene.Items.Add(pusher with { Id = "pusher-twin" });      // the same name twice: two items would both get the tag "Pusher"
        string json = WithGoal("""{ "id": "x", "type": "never", "text": "t", "tags": ["Conveyor", "Pusher"] }""");

        AssignmentProblem problem = Assert.Single(Check(json, scene));
        Assert.Equal(AssignmentTexts.SceneBroken, problem.Key);
    }

    [Fact]
    public void A_goal_without_tags_does_not_need_the_tags_of_the_scene()
    {
        // Even a scene whose tags cannot be made can be checked for its removers.
        Scene scene = AssignmentFixtures.Mvp();
        scene.Items.Add(scene.Items.Single(item => item.Name == "Pusher") with { Id = "pusher-twin" });
        string json = WithGoal("""{ "id": "x", "type": "removed", "text": "t", "remover": "End remover", "min": 1 }""");

        Assert.Empty(Check(json, scene));
    }
}

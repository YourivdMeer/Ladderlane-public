using FactorySim.Core.Assignments;

namespace FactorySim.Core.Tests.Assignments;

/// <summary>Plan 83 (A2): reading and writing the assignment file, without a scene.</summary>
public class AssignmentFileTests
{
    private static string Change(string from, string to)
    {
        Assert.Contains(from, AssignmentFixtures.Full);
        return AssignmentFixtures.Full.Replace(from, to);
    }

    [Fact]
    public void A_complete_file_is_read_field_by_field()
    {
        Assignment assignment = AssignmentFixtures.FullAssignment();

        Assert.Equal("Sorteren op hoogte", assignment.Title);
        Assert.Equal("Duw de hoge dozen naar de zijbaan.", assignment.Text);
        Assert.Equal(new[] { "low-at-end", "no-high-at-end", "no-falls", "speed", "interlock" }, assignment.Goals.Select(goal => goal.Id));
        Assert.Equal(
            new[] { GoalKind.Removed, GoalKind.Wrong, GoalKind.Fallen, GoalKind.Throughput, GoalKind.Never },
            assignment.Goals.Select(goal => goal.Kind));

        AssignmentGoal removed = assignment.Goals[0];
        Assert.Equal("Minstens 15 lage dozen aan het eind", removed.Text);
        Assert.Equal("End remover", removed.Remover);
        Assert.Equal(new[] { ItemClass.Low }, removed.Kinds);
        Assert.Equal(15.0, removed.Limit);

        Assert.Equal(new[] { "Conveyor", "Pusher" }, assignment.Goals[4].Tags);
        Assert.Equal(12.5, assignment.Goals[3].Limit);
    }

    [Fact]
    public void Missing_optional_fields_get_their_defaults()
    {
        Assignment assignment = AssignmentFixtures.FullAssignment();

        // wrong and fallen: "max" defaults to 0; a goal without kinds counts every kind.
        Assert.Equal(0.0, assignment.Goals[1].Limit);
        Assert.Equal(0.0, assignment.Goals[2].Limit);
        Assert.Empty(assignment.Goals[2].Kinds);

        // A scenario starts the line with the Start button unless it says otherwise, and has no name.
        Assert.Equal(new AssignmentScenario(1, 120.0), assignment.Practice);
        Assert.True(assignment.Practice.Start);
        Assert.Null(assignment.Practice.Name);
    }

    [Fact]
    public void A_blank_scenario_name_is_no_name()
    {
        Assignment assignment = AssignmentFile.FromJson(Change("\"seed\": 7,", "\"name\": \"  \", \"seed\": 7,"));

        Assert.Null(assignment.ScenariosToGrade[0].Name);
    }

    [Fact]
    public void The_scenarios_to_grade_are_the_grading_ones_with_their_own_seeds_and_duration()
    {
        Assignment assignment = AssignmentFixtures.FullAssignment();

        Assert.True(assignment.HasGrading);
        Assert.Equal(2, assignment.ScenariosToGrade.Count);
        Assert.Equal(new AssignmentScenario(7, 120.0), assignment.ScenariosToGrade[0]);
        Assert.Equal(new AssignmentScenario(21, 90.0, false, "Veel hoge dozen"), assignment.ScenariosToGrade[1]);
    }

    [Fact]
    public void Without_grading_the_practice_scenario_is_graded_and_the_assignment_says_so()
    {
        Assignment assignment = AssignmentFile.FromJson(AssignmentFixtures.Edit(root => root.Remove("grading")));

        Assert.False(assignment.HasGrading);
        Assert.Null(assignment.Grading);
        Assert.Equal(new[] { assignment.Practice }, assignment.ScenariosToGrade);
    }

    [Fact]
    public void Writing_and_reading_again_gives_the_same_assignment()
    {
        Assignment assignment = AssignmentFixtures.FullAssignment();

        string written = AssignmentFile.ToJson(assignment);
        Assignment again = AssignmentFile.FromJson(written);

        Assert.Equal(written, AssignmentFile.ToJson(again));
        Assert.Equal(assignment.Title, again.Title);
        Assert.Equal(assignment.Goals.Select(goal => (goal.Id, goal.Kind, goal.Limit, goal.Remover)),
            again.Goals.Select(goal => (goal.Id, goal.Kind, goal.Limit, goal.Remover)));
        Assert.Equal(assignment.Goals[0].Kinds, again.Goals[0].Kinds);
        Assert.Equal(assignment.Goals[4].Tags, again.Goals[4].Tags);
        Assert.Equal(assignment.ScenariosToGrade, again.ScenariosToGrade);
        Assert.Contains("\"format\": \"factorysim-assignment\"", written);
        Assert.Contains("\"version\": 1", written);
    }

    [Fact]
    public void A_file_without_grading_is_written_without_grading()
    {
        var assignment = new Assignment("T", "", new[] { new AssignmentGoal("g", GoalKind.Fallen, "Niets valt") }, new AssignmentScenario(3, 60.0), null);

        string written = AssignmentFile.ToJson(assignment);

        Assert.DoesNotContain("grading", written);
        Assert.False(AssignmentFile.FromJson(written).HasGrading);
    }

    [Theory]
    [InlineData("C:/x/lijn.fsscene.json", "C:/x/lijn.fsassignment.json")]
    [InlineData("user://scenes/lijn.fslevel.json", "user://scenes/lijn.fsassignment.json")]
    [InlineData("scenes/a.b.fsscene.json", "scenes/a.b.fsassignment.json")]
    public void The_assignment_sits_next_to_the_scene_with_the_same_name(string scene, string expected)
    {
        Assert.Equal(expected, AssignmentFile.PathFor(scene));
    }

    [Fact]
    public void The_extension_is_fsassignment_json()
    {
        Assert.Equal(".fsassignment.json", AssignmentFile.Extension);
    }

    [Fact]
    public void A_file_that_is_not_json_is_refused()
    {
        Assert.Equal(AssignmentTexts.NotJson, AssignmentFixtures.KeyOf("this is not json"));
        Assert.Equal(AssignmentTexts.NotJson, AssignmentFixtures.KeyOf(string.Empty));
    }

    [Fact]
    public void A_file_with_another_format_is_refused()
    {
        Assert.Equal(AssignmentTexts.NotAssignment, AssignmentFixtures.KeyOf("""{ "format": "factorysim-plc", "version": 1 }"""));
        Assert.Equal(AssignmentTexts.NotAssignment, AssignmentFixtures.KeyOf("[]"));
        Assert.Equal(AssignmentTexts.NotAssignment, AssignmentFixtures.KeyOf("{}"));
    }

    [Fact]
    public void A_newer_version_is_refused_with_both_numbers()
    {
        var e = Assert.Throws<AssignmentException>(() => AssignmentFile.FromJson(Change("\"version\": 1", "\"version\": 2")));

        Assert.Equal(AssignmentTexts.Newer, e.Key);
        Assert.Equal(new object?[] { 2, 1 }, e.Args);
    }

    [Theory]
    [InlineData("\"title\": \"Sorteren op hoogte\"", "\"titel\": \"Sorteren op hoogte\"")]       // misspelt: the title is missing and "titel" unknown
    [InlineData("\"title\": \"Sorteren op hoogte\"", "\"title\": \"\"")]
    public void A_file_needs_a_title(string from, string to)
    {
        Assert.NotNull(AssignmentFixtures.KeyOf(Change(from, to)));
    }

    [Fact]
    public void A_field_of_the_wrong_type_is_refused_with_its_path()
    {
        var e = Assert.Throws<AssignmentException>(() => AssignmentFile.FromJson(Change("\"text\": \"Duw de hoge dozen naar de zijbaan.\"", "\"text\": 5")));

        Assert.Equal(AssignmentTexts.WrongType, e.Key);
        Assert.Equal("text", e.Args[0]);
    }

    [Fact]
    public void A_field_this_version_does_not_know_is_refused_so_a_typo_cannot_make_a_goal_easier()
    {
        // "kind" instead of "kinds" would silently mean "every kind" for a removed goal.
        var e = Assert.Throws<AssignmentException>(() => AssignmentFile.FromJson(Change("\"kinds\": [\"low\"]", "\"kind\": [\"low\"]")));

        Assert.Equal(AssignmentTexts.UnknownField, e.Key);
        Assert.Equal("goals[0].kind", e.Args[0]);
    }

    [Fact]
    public void A_field_that_belongs_to_another_type_of_goal_is_unknown_too()
    {
        // A fallen goal has no remover.
        var e = Assert.Throws<AssignmentException>(() =>
            AssignmentFile.FromJson(Change("\"text\": \"Niets valt van de band\" }", "\"text\": \"Niets valt van de band\", \"remover\": \"End remover\" }")));

        Assert.Equal(AssignmentTexts.UnknownField, e.Key);
        Assert.Equal("goals[2].remover", e.Args[0]);
    }

    [Fact]
    public void There_must_be_at_least_one_goal()
    {
        const string json = """
            { "format": "factorysim-assignment", "version": 1, "title": "T", "goals": [], "practice": { "seed": 1, "duration": 60 } }
            """;

        Assert.Equal(AssignmentTexts.NoGoals, AssignmentFixtures.KeyOf(json));
    }

    [Fact]
    public void An_unknown_type_of_goal_is_refused_and_named()
    {
        var e = Assert.Throws<AssignmentException>(() => AssignmentFile.FromJson(Change("\"type\": \"fallen\"", "\"type\": \"flying\"")));

        Assert.Equal(AssignmentTexts.GoalType, e.Key);
        Assert.Equal("goals[2]", e.Args[0]);
        Assert.Equal("flying", e.Args[1]);
    }

    [Fact]
    public void A_goal_needs_an_id_and_a_text_and_no_two_goals_share_an_id()
    {
        Assert.Equal(AssignmentTexts.Missing, AssignmentFixtures.KeyOf(Change("\"id\": \"no-falls\", ", string.Empty)));
        Assert.Equal(AssignmentTexts.Missing, AssignmentFixtures.KeyOf(Change("\"id\": \"no-falls\"", "\"id\": \" \"")));
        Assert.Equal(AssignmentTexts.Missing, AssignmentFixtures.KeyOf(Change(", \"text\": \"Niets valt van de band\"", string.Empty)));

        var e = Assert.Throws<AssignmentException>(() => AssignmentFile.FromJson(Change("\"id\": \"no-falls\"", "\"id\": \"speed\"")));
        Assert.Equal(AssignmentTexts.DuplicateId, e.Key);
        Assert.Equal("speed", e.Args[0]);
    }

    [Fact]
    public void A_removed_goal_needs_a_remover_and_a_minimum_of_at_least_one_whole_item()
    {
        Assert.Equal(AssignmentTexts.Missing, AssignmentFixtures.KeyOf(Change("\"remover\": \"End remover\", \"kinds\": [\"low\"], \"min\": 15", "\"kinds\": [\"low\"], \"min\": 15")));
        Assert.Equal(AssignmentTexts.Missing, AssignmentFixtures.KeyOf(Change(", \"min\": 15", string.Empty)));
        Assert.Equal(AssignmentTexts.Count, AssignmentFixtures.KeyOf(Change("\"min\": 15", "\"min\": 15.5")));
        Assert.Equal(AssignmentTexts.Count, AssignmentFixtures.KeyOf(Change("\"min\": 15", "\"min\": 0")));
        Assert.Equal(AssignmentTexts.Count, AssignmentFixtures.KeyOf(Change("\"min\": 15", "\"min\": -3")));
    }

    [Fact]
    public void A_wrong_goal_needs_kinds_and_a_whole_maximum()
    {
        Assert.Equal(AssignmentTexts.Missing, AssignmentFixtures.KeyOf(Change("\"kinds\": [\"high\"]", string.Empty)));
        Assert.Equal(AssignmentTexts.Missing, AssignmentFixtures.KeyOf(Change("\"kinds\": [\"high\"]", "\"kinds\": []")));
        Assert.Equal(AssignmentTexts.Count, AssignmentFixtures.KeyOf(Change("\"kinds\": [\"high\"] }", "\"kinds\": [\"high\"], \"max\": 1.5 }")));
        Assert.Null(AssignmentFixtures.KeyOf(Change("\"kinds\": [\"high\"] }", "\"kinds\": [\"high\"], \"max\": 2 }")));
    }

    [Fact]
    public void A_fallen_goal_takes_a_whole_maximum()
    {
        Assert.Equal(AssignmentTexts.Count, AssignmentFixtures.KeyOf(Change("\"text\": \"Niets valt van de band\" }", "\"text\": \"x\", \"max\": -1 }")));
        Assignment assignment = AssignmentFile.FromJson(Change("\"text\": \"Niets valt van de band\" }", "\"text\": \"x\", \"max\": 2 }"));
        Assert.Equal(2.0, assignment.Goals[2].Limit);
    }

    [Fact]
    public void A_throughput_goal_needs_a_minimum_above_zero_that_may_have_decimals()
    {
        Assert.Equal(AssignmentTexts.Number, AssignmentFixtures.KeyOf(Change("\"min\": 12.5", "\"min\": 0")));
        Assert.Equal(AssignmentTexts.Missing, AssignmentFixtures.KeyOf(Change(", \"min\": 12.5", string.Empty)));
    }

    [Fact]
    public void A_kind_that_does_not_exist_is_named()
    {
        var e = Assert.Throws<AssignmentException>(() => AssignmentFile.FromJson(Change("\"kinds\": [\"low\"]", "\"kinds\": [\"tall\"]")));

        Assert.Equal(AssignmentTexts.ItemKind, e.Key);
        Assert.Equal("tall", e.Args[1]);
    }

    [Fact]
    public void The_three_kinds_low_high_and_other_are_read()
    {
        Assignment assignment = AssignmentFile.FromJson(Change("\"kinds\": [\"low\"]", "\"kinds\": [\"low\", \"high\", \"other\"]"));

        Assert.Equal(new[] { ItemClass.Low, ItemClass.High, ItemClass.Other }, assignment.Goals[0].Kinds);
    }

    [Fact]
    public void A_never_goal_needs_two_or_more_different_tags()
    {
        Assert.Equal(AssignmentTexts.NeverTags, AssignmentFixtures.KeyOf(Change("[\"Conveyor\", \"Pusher\"]", "[\"Conveyor\"]")));
        Assert.Equal(AssignmentTexts.NeverTags, AssignmentFixtures.KeyOf(Change("[\"Conveyor\", \"Pusher\"]", "[\"Conveyor\", \"Conveyor\"]")));
        Assert.Equal(AssignmentTexts.Missing, AssignmentFixtures.KeyOf(Change(", \"tags\": [\"Conveyor\", \"Pusher\"]", string.Empty)));
    }

    [Fact]
    public void A_scenario_needs_a_seed_between_1_and_999_and_a_duration_above_zero()
    {
        Assert.Equal(AssignmentTexts.Seed, AssignmentFixtures.KeyOf(Change("\"seed\": 1, ", "\"seed\": 0, ")));
        Assert.Equal(AssignmentTexts.Seed, AssignmentFixtures.KeyOf(Change("\"seed\": 7,", "\"seed\": 1000,")));
        Assert.Equal(AssignmentTexts.Seed, AssignmentFixtures.KeyOf(Change("\"seed\": 7,", "\"seed\": 7.5,")));
        Assert.Equal(AssignmentTexts.Duration, AssignmentFixtures.KeyOf(Change("\"practice\": { \"seed\": 1, \"duration\": 120 }", "\"practice\": { \"seed\": 1, \"duration\": 0 }")));
        Assert.Equal(AssignmentTexts.Duration, AssignmentFixtures.KeyOf(Change("\"duration\": 90", "\"duration\": 100000")));
        Assert.Equal(AssignmentTexts.Missing, AssignmentFixtures.KeyOf(Change("\"seed\": 1, ", string.Empty)));
        Assert.Null(AssignmentFixtures.KeyOf(Change("\"seed\": 7,", "\"seed\": 999,")));
    }

    [Fact]
    public void The_practice_scenario_is_required()
    {
        Assert.Equal(AssignmentTexts.Missing, AssignmentFixtures.KeyOf(Change("\"practice\": { \"seed\": 1, \"duration\": 120 },", string.Empty)));
    }

    [Fact]
    public void An_empty_grading_list_is_refused_instead_of_quietly_grading_the_practice()
    {
        string json = AssignmentFixtures.Edit(root => root["grading"] = new System.Text.Json.Nodes.JsonArray());

        Assert.Equal(AssignmentTexts.EmptyGrading, AssignmentFixtures.KeyOf(json));
    }

    [Fact]
    public void The_text_of_a_problem_is_dutch_and_names_what_is_wrong()
    {
        var e = Assert.Throws<AssignmentException>(() => AssignmentFile.FromJson(Change("\"kinds\": [\"low\"]", "\"kind\": [\"low\"]")));

        Assert.Contains("goals[0].kind", e.Text);
        Assert.Equal(e.Text, Assert.Single(e.Problems).Text);
    }
}

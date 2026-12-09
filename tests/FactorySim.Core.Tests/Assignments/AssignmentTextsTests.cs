using FactorySim.Core.Assignments;
using FactorySim.Core.Localization;

namespace FactorySim.Core.Tests.Assignments;

/// <summary>Plan 83: the texts of the problems and of the grader are in both language files, and the Dutch ones are the ones Core has.</summary>
public class AssignmentTextsTests
{
    private static readonly IReadOnlyList<LanguageFile> Languages =
        LanguageFile.LoadFolder(Path.Combine(AppContext.BaseDirectory, "lang"));

    private static LanguageFile Language(string code) => Languages.Single(language => language.Code == code);

    private static IReadOnlyList<string> AllKeys => AssignmentTexts.ProblemKeys.Concat(AssignmentTexts.GradeKeys).ToArray();

    [Theory]
    [InlineData("nl")]
    [InlineData("en")]
    public void Every_key_has_a_text_in_both_languages(string code)
    {
        var missing = AllKeys.Where(key => !Language(code).Texts.ContainsKey(key)).ToList();

        Assert.Empty(missing);
    }

    [Fact]
    public void The_dutch_language_file_says_what_Core_says_when_no_language_is_loaded()
    {
        var different = AllKeys
            .Where(key => Language("nl").Texts[key] != AssignmentTexts.Dutch(key))
            .ToList();

        Assert.Empty(different);
    }

    [Fact]
    public void The_keys_are_the_groups_the_language_files_expect()
    {
        Assert.All(AssignmentTexts.ProblemKeys, key => Assert.StartsWith("assignment.reason.", key));
        Assert.All(AssignmentTexts.GradeKeys, key => Assert.StartsWith("grade.", key));
        Assert.Equal(AllKeys.Count, AllKeys.Distinct().Count());
    }

    [Theory]
    [InlineData("nl")]
    [InlineData("en")]
    public void Every_text_takes_the_values_the_code_gives_it(string code)
    {
        var strings = new Strings(Languages, code);
        object?[] values = { "a", "b", "c", 1, 2.5, 3L };

        foreach (string key in AllKeys)
        {
            string text = strings.T(key, values);

            Assert.DoesNotContain("{", text.Replace("{{", string.Empty));
            Assert.NotEqual(key, text);
        }
    }

    [Fact]
    public void Every_reason_the_grader_gives_is_a_key_of_the_list()
    {
        var goals = new AssignmentGoal[]
        {
            new("a", GoalKind.Removed, "t", "End remover", Array.Empty<ItemClass>(), 5.0),
            new("b", GoalKind.Wrong, "t", "End remover", new[] { ItemClass.High }, 0.0),
            new("c", GoalKind.Fallen, "t"),
            new("d", GoalKind.Throughput, "t", Limit: 10.0),
            new("e", GoalKind.Never, "t", Tags: new[] { "A", "B" }),
        };
        var removers = new[] { new RemoverCounts("End remover", 10, 1, 0) };
        var never = new Dictionary<string, NeverObservation> { ["e"] = new("e", 10, 0, null, Array.Empty<string>()) };
        var violated = new Dictionary<string, NeverObservation> { ["e"] = new("e", 10, 2, 0.5, new[] { "A", "B" }) };
        var runs = new[]
        {
            new RunOutcome(removers, 0, 60.0, never),
            new RunOutcome(removers, 3, 60.0, violated),
            new RunOutcome(removers, 0, 60.0, new Dictionary<string, NeverObservation>(), "R301"),
        };

        foreach (RunOutcome run in runs)
        {
            foreach (bool finished in new[] { true, false })
            {
                foreach (GoalResult result in Grader.Grade(goals, run, finished))
                {
                    Assert.Contains(result.ReasonKey, AssignmentTexts.GradeKeys);
                }
            }
        }
    }

    [Fact]
    public void The_reason_follows_the_language_it_is_asked_in()
    {
        var english = new Strings(Languages, "en");

        Assert.Equal("Remover ‘End remover’ received 3 high boxes; at most 0 are allowed.",
            english.T(AssignmentTexts.WrongFail, "End remover", 3, english.T(AssignmentTexts.KindHigh), 0));
        Assert.Equal("Remover ‘End remover’ kreeg 3 hoge dozen; er mogen er hooguit 0 zijn.",
            new Strings(Languages, "nl").T(AssignmentTexts.WrongFail, "End remover", 3, new Strings(Languages, "nl").T(AssignmentTexts.KindHigh), 0));
    }
}

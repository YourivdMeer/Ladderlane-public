using System.Globalization;
using System.Text.Json;

namespace FactorySim.Core.Assignments;

/// <summary>
/// Reads the assignment file by hand, so a mistake in a hand-written file gets a text that names the field (<c>goals[2].min</c>).
/// Comments and trailing commas are allowed; a field the version does not know is refused, because a typo such as
/// <c>kind</c> for <c>kinds</c> would otherwise make a goal easier without a word.
/// </summary>
internal static class AssignmentReader
{
    private static readonly string[] TopFields = { "format", "version", "title", "text", "goals", "practice", "grading" };
    private static readonly string[] ScenarioFields = { "seed", "duration", "start", "name" };

    public static Assignment Read(string json)
    {
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
        }
        catch (JsonException e)
        {
            throw Fail(AssignmentTexts.NotJson, e.Message);
        }

        using (document)
        {
            JsonElement root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty("format", out JsonElement format)
                || format.ValueKind != JsonValueKind.String
                || format.GetString() != AssignmentFile.Format)
            {
                throw Fail(AssignmentTexts.NotAssignment);
            }

            if (!root.TryGetProperty("version", out JsonElement version) || !version.TryGetInt32(out int number))
            {
                throw Fail(AssignmentTexts.Missing, "version");
            }

            if (number > AssignmentFile.Version)
            {
                throw Fail(AssignmentTexts.Newer, number, AssignmentFile.Version);
            }

            Known(root, string.Empty, TopFields);
            string title = RequiredString(root, string.Empty, "title");
            string text = OptionalString(root, string.Empty, "text") ?? string.Empty;

            AssignmentScenario practice = Scenario(Required(root, string.Empty, "practice", JsonValueKind.Object), "practice");

            IReadOnlyList<AssignmentScenario>? grading = null;
            if (root.TryGetProperty("grading", out JsonElement gradingElement))
            {
                grading = Grading(gradingElement);
            }

            return new Assignment(title, text, Goals(Required(root, string.Empty, "goals", JsonValueKind.Array)), practice, grading);
        }
    }

    private static IReadOnlyList<AssignmentGoal> Goals(JsonElement array)
    {
        var goals = new List<AssignmentGoal>();
        var ids = new HashSet<string>(StringComparer.Ordinal);
        int index = 0;
        foreach (JsonElement element in array.EnumerateArray())
        {
            AssignmentGoal goal = Goal(element, $"goals[{index++}]");
            if (!ids.Add(goal.Id))
            {
                throw Fail(AssignmentTexts.DuplicateId, goal.Id);
            }

            goals.Add(goal);
        }

        return goals.Count > 0 ? goals : throw Fail(AssignmentTexts.NoGoals);
    }

    private static AssignmentGoal Goal(JsonElement element, string path)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            throw Fail(AssignmentTexts.WrongType, path);
        }

        string typeName = RequiredString(element, path + ".", "type");
        if (!GoalKinds.TryParse(typeName, out GoalKind kind))
        {
            throw Fail(AssignmentTexts.GoalType, path, typeName);
        }

        string[] fields = kind switch
        {
            GoalKind.Removed => new[] { "id", "type", "text", "remover", "kinds", "min" },
            GoalKind.Wrong => new[] { "id", "type", "text", "remover", "kinds", "max" },
            GoalKind.Fallen => new[] { "id", "type", "text", "max" },
            GoalKind.Throughput => new[] { "id", "type", "text", "min" },
            _ => new[] { "id", "type", "text", "tags" },
        };
        Known(element, path + ".", fields);

        string id = RequiredString(element, path + ".", "id");
        string text = RequiredString(element, path + ".", "text");
        switch (kind)
        {
            case GoalKind.Removed:
                return new AssignmentGoal(id, kind, text, RequiredString(element, path + ".", "remover"), Kinds(element, path, required: false),
                    Whole(Required(element, path + ".", "min", JsonValueKind.Number), path + ".min", 1));
            case GoalKind.Wrong:
                return new AssignmentGoal(id, kind, text, RequiredString(element, path + ".", "remover"), Kinds(element, path, required: true),
                    OptionalWhole(element, path, "max"));
            case GoalKind.Fallen:
                return new AssignmentGoal(id, kind, text, Limit: OptionalWhole(element, path, "max"));
            case GoalKind.Throughput:
            {
                JsonElement min = Required(element, path + ".", "min", JsonValueKind.Number);
                if (!min.TryGetDouble(out double perMinute) || !(perMinute > 0.0) || double.IsInfinity(perMinute))
                {
                    throw Fail(AssignmentTexts.Number, path + ".min");
                }

                return new AssignmentGoal(id, kind, text, Limit: perMinute);
            }

            default:
                return new AssignmentGoal(id, kind, text, Tags: Tags(element, path, id));
        }
    }

    private static IReadOnlyList<ItemClass> Kinds(JsonElement goal, string path, bool required)
    {
        if (!goal.TryGetProperty("kinds", out JsonElement array))
        {
            return required ? throw Fail(AssignmentTexts.Missing, path + ".kinds") : Array.Empty<ItemClass>();
        }

        if (array.ValueKind != JsonValueKind.Array)
        {
            throw Fail(AssignmentTexts.WrongType, path + ".kinds");
        }

        var kinds = new List<ItemClass>();
        int index = 0;
        foreach (JsonElement element in array.EnumerateArray())
        {
            string where = $"{path}.kinds[{index++}]";
            if (element.ValueKind != JsonValueKind.String)
            {
                throw Fail(AssignmentTexts.WrongType, where);
            }

            string name = element.GetString() ?? string.Empty;
            if (!ItemClasses.TryParse(name, out ItemClass kind))
            {
                throw Fail(AssignmentTexts.ItemKind, where, name);
            }

            if (!kinds.Contains(kind))
            {
                kinds.Add(kind);
            }
        }

        return required && kinds.Count == 0 ? throw Fail(AssignmentTexts.Missing, path + ".kinds") : kinds;
    }

    private static IReadOnlyList<string> Tags(JsonElement goal, string path, string id)
    {
        JsonElement array = Required(goal, path + ".", "tags", JsonValueKind.Array);
        var tags = new List<string>();
        int index = 0;
        foreach (JsonElement element in array.EnumerateArray())
        {
            if (element.ValueKind != JsonValueKind.String)
            {
                throw Fail(AssignmentTexts.WrongType, $"{path}.tags[{index}]");
            }

            index++;
            string tag = element.GetString() ?? string.Empty;
            if (!tags.Contains(tag, StringComparer.Ordinal))
            {
                tags.Add(tag);
            }
        }

        return tags.Count >= 2 && tags.All(tag => tag.Trim().Length > 0) ? tags : throw Fail(AssignmentTexts.NeverTags, id);
    }

    private static IReadOnlyList<AssignmentScenario> Grading(JsonElement array)
    {
        if (array.ValueKind != JsonValueKind.Array)
        {
            throw Fail(AssignmentTexts.WrongType, "grading");
        }

        var scenarios = new List<AssignmentScenario>();
        foreach (JsonElement element in array.EnumerateArray())
        {
            scenarios.Add(Scenario(element, $"grading[{scenarios.Count}]"));
        }

        return scenarios.Count > 0 ? scenarios : throw Fail(AssignmentTexts.EmptyGrading);
    }

    private static AssignmentScenario Scenario(JsonElement element, string path)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            throw Fail(AssignmentTexts.WrongType, path);
        }

        Known(element, path + ".", ScenarioFields);

        JsonElement seed = Required(element, path + ".", "seed", JsonValueKind.Number);
        if (!seed.TryGetInt32(out int seedNumber) || seedNumber < AssignmentScenario.MinSeed || seedNumber > AssignmentScenario.MaxSeed)
        {
            throw Fail(AssignmentTexts.Seed, path + ".seed", AssignmentScenario.MinSeed, AssignmentScenario.MaxSeed);
        }

        JsonElement duration = Required(element, path + ".", "duration", JsonValueKind.Number);
        if (!duration.TryGetDouble(out double seconds) || !(seconds > 0.0) || seconds > AssignmentScenario.MaxDuration)
        {
            throw Fail(AssignmentTexts.Duration, path + ".duration", AssignmentScenario.MaxDuration.ToString("0", CultureInfo.InvariantCulture));
        }

        bool start = true;
        if (element.TryGetProperty("start", out JsonElement startElement))
        {
            start = startElement.ValueKind is JsonValueKind.True or JsonValueKind.False
                ? startElement.GetBoolean()
                : throw Fail(AssignmentTexts.WrongType, path + ".start");
        }

        string? name = OptionalString(element, path + ".", "name");
        return new AssignmentScenario(seedNumber, seconds, start, string.IsNullOrWhiteSpace(name) ? null : name);
    }

    /// <summary>A whole number of at least <paramref name="minimum"/>.</summary>
    private static double Whole(JsonElement element, string path, int minimum)
    {
        if (!element.TryGetDouble(out double value) || value < minimum || value != Math.Floor(value) || value > 1_000_000.0)
        {
            throw Fail(AssignmentTexts.Count, path, minimum);
        }

        return value;
    }

    /// <summary>A maximum that is a whole number of 0 or more; 0 when the field is not there.</summary>
    private static double OptionalWhole(JsonElement goal, string path, string name)
    {
        if (!goal.TryGetProperty(name, out JsonElement element))
        {
            return 0.0;
        }

        return element.ValueKind == JsonValueKind.Number ? Whole(element, $"{path}.{name}", 0) : throw Fail(AssignmentTexts.WrongType, $"{path}.{name}");
    }

    private static JsonElement Required(JsonElement parent, string prefix, string name, JsonValueKind kind)
    {
        if (!parent.TryGetProperty(name, out JsonElement element) || element.ValueKind == JsonValueKind.Null)
        {
            throw Fail(AssignmentTexts.Missing, prefix + name);
        }

        return element.ValueKind == kind ? element : throw Fail(AssignmentTexts.WrongType, prefix + name);
    }

    private static string RequiredString(JsonElement parent, string prefix, string name)
    {
        string value = Required(parent, prefix, name, JsonValueKind.String).GetString() ?? string.Empty;
        return value.Trim().Length > 0 ? value : throw Fail(AssignmentTexts.Missing, prefix + name);
    }

    private static string? OptionalString(JsonElement parent, string prefix, string name)
    {
        if (!parent.TryGetProperty(name, out JsonElement element) || element.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        return element.ValueKind == JsonValueKind.String ? element.GetString() : throw Fail(AssignmentTexts.WrongType, prefix + name);
    }

    private static void Known(JsonElement element, string prefix, string[] allowed)
    {
        foreach (JsonProperty property in element.EnumerateObject())
        {
            if (!allowed.Contains(property.Name, StringComparer.Ordinal))
            {
                throw Fail(AssignmentTexts.UnknownField, prefix + property.Name);
            }
        }
    }

    private static AssignmentException Fail(string key, params object?[] args) => new(new AssignmentProblem(key, args));
}

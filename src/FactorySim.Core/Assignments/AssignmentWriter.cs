using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace FactorySim.Core.Assignments;

/// <summary>Writes the assignment file, in the order of the fields in the documentation, so a file in a folder diffs well.</summary>
internal static class AssignmentWriter
{
    public static string Write(Assignment assignment)
    {
        using var stream = new MemoryStream();
        using (var json = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }))
        {
            json.WriteStartObject();
            json.WriteString("format", AssignmentFile.Format);
            json.WriteNumber("version", AssignmentFile.Version);
            json.WriteString("title", assignment.Title);
            json.WriteString("text", assignment.Text);

            json.WriteStartArray("goals");
            foreach (AssignmentGoal goal in assignment.Goals)
            {
                Goal(json, goal);
            }

            json.WriteEndArray();

            json.WritePropertyName("practice");
            Scenario(json, assignment.Practice);

            if (assignment.HasGrading)
            {
                json.WriteStartArray("grading");
                foreach (AssignmentScenario scenario in assignment.Grading!)
                {
                    Scenario(json, scenario);
                }

                json.WriteEndArray();
            }

            json.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.ToArray()) + "\n";
    }

    private static void Goal(Utf8JsonWriter json, AssignmentGoal goal)
    {
        json.WriteStartObject();
        json.WriteString("id", goal.Id);
        json.WriteString("type", GoalKinds.Name(goal.Kind));
        json.WriteString("text", goal.Text);
        if (goal.Remover is not null)
        {
            json.WriteString("remover", goal.Remover);
        }

        if (goal.Kinds.Count > 0)
        {
            json.WriteStartArray("kinds");
            foreach (ItemClass kind in goal.Kinds)
            {
                json.WriteStringValue(ItemClasses.Name(kind));
            }

            json.WriteEndArray();
        }

        switch (goal.Kind)
        {
            case GoalKind.Removed:
            case GoalKind.Throughput:
                json.WriteNumber("min", goal.Limit);
                break;
            case GoalKind.Wrong:
            case GoalKind.Fallen:
                json.WriteNumber("max", goal.Limit);
                break;
            default:
                json.WriteStartArray("tags");
                foreach (string tag in goal.Tags)
                {
                    json.WriteStringValue(tag);
                }

                json.WriteEndArray();
                break;
        }

        json.WriteEndObject();
    }

    private static void Scenario(Utf8JsonWriter json, AssignmentScenario scenario)
    {
        json.WriteStartObject();
        if (scenario.Name is not null)
        {
            json.WriteString("name", scenario.Name);
        }

        json.WriteNumber("seed", scenario.Seed);
        json.WriteNumber("duration", scenario.Duration);
        json.WriteBoolean("start", scenario.Start);
        json.WriteEndObject();
    }
}

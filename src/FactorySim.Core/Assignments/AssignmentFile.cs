using System.Text.Encodings.Web;
using System.Text.Json;
using FactorySim.Core.Scenes;
using FactorySim.Core.Tags;

namespace FactorySim.Core.Assignments;

/// <summary>
/// Plan 83: the assignment of a scene in a file next to it. The assignment of <c>&lt;folder&gt;/&lt;name&gt;.fsscene.json</c> is
/// <c>&lt;folder&gt;/&lt;name&gt;.fsassignment.json</c>; the scene file has no field for it and does not change because of it (so
/// the scene format stays at 1, and the scenarios to grade with stay apart from the scene). The file is JSON with the format name
/// <c>factorysim-assignment</c>, version 1; a file with a higher version is refused. The fields are in <c>SCENES.md</c>.
/// </summary>
/// <remarks>
/// Three steps, so a caller takes what it needs: <see cref="FromJson"/> reads the file alone, <see cref="Check"/> compares it with a
/// scene, and <see cref="Load"/> does both and throws on the first problem, which is what "an error at load" means.
/// </remarks>
public static class AssignmentFile
{
    public const string Format = "factorysim-assignment";
    public const int Version = 1;
    public const string Extension = ".fsassignment.json";

    /// <summary>The path of the assignment of the scene at this path: the same name with <see cref="Extension"/>.</summary>
    public static string PathFor(string scenePath) => ScenePaths.WithoutExtension(scenePath) + Extension;

    /// <summary>The scene of the assignment at this path: the same name with <see cref="ScenePaths.Extension"/>.</summary>
    public static string SceneFor(string assignmentPath) =>
        (assignmentPath.EndsWith(Extension, StringComparison.OrdinalIgnoreCase) ? assignmentPath[..^Extension.Length] : assignmentPath) + ScenePaths.Extension;

    /// <summary>The scene file next to the assignment at this path (file system path): <c>.fsscene.json</c>, or an old <c>.fslevel.json</c>; null when there is none.</summary>
    public static string? FindScene(string assignmentPath)
    {
        string scene = SceneFor(assignmentPath);
        if (File.Exists(scene))
        {
            return scene;
        }

        string legacy = scene[..^ScenePaths.Extension.Length] + ScenePaths.LegacyExtension;
        return File.Exists(legacy) ? legacy : null;
    }

    /// <summary>Reads an assignment from its text; throws an <see cref="AssignmentException"/> that names the field that is wrong.</summary>
    public static Assignment FromJson(string json) => AssignmentReader.Read(json);

    /// <summary>Writes an assignment as indented JSON that <see cref="FromJson"/> reads back.</summary>
    public static string ToJson(Assignment assignment) => AssignmentWriter.Write(assignment);

    /// <summary>
    /// Everything in the assignment that does not fit <paramref name="scene"/>: a remover that is not there (or twice), a tag that is
    /// not there or that carries a number. Empty when it fits. The tags of the scene are only worked out when a goal names tags.
    /// </summary>
    public static IReadOnlyList<AssignmentProblem> Check(Assignment assignment, Scene scene, AssetCatalog catalog)
    {
        var problems = new List<AssignmentProblem>();

        List<string> removers = scene.Items
            .Where(item => catalog.Find(item.Asset)?.Behaviour == AssetBehaviours.Remover)
            .Select(item => item.Name)
            .ToList();
        var reportedTwice = new HashSet<string>(StringComparer.Ordinal);
        foreach (AssignmentGoal goal in assignment.Goals.Where(goal => goal.Remover is not null))
        {
            int found = removers.Count(name => string.Equals(name, goal.Remover, StringComparison.Ordinal));
            if (found == 0)
            {
                problems.Add(new AssignmentProblem(AssignmentTexts.RemoverUnknown,
                    new object?[] { goal.Id, goal.Remover, removers.Count == 0 ? "-" : string.Join(", ", removers.Distinct(StringComparer.Ordinal)) }));
            }
            else if (found > 1 && reportedTwice.Add(goal.Remover!))
            {
                problems.Add(new AssignmentProblem(AssignmentTexts.RemoverDuplicate, new object?[] { goal.Remover }));
            }
        }

        if (assignment.Goals.Any(goal => goal.Kind == GoalKind.Never))
        {
            try
            {
                var tags = SceneTags.BuildWithNotes(scene, catalog).Entries.ToDictionary(entry => entry.Name, StringComparer.Ordinal);
                foreach (AssignmentGoal goal in assignment.Goals.Where(goal => goal.Kind == GoalKind.Never))
                {
                    foreach (string tag in goal.Tags)
                    {
                        if (!tags.TryGetValue(tag, out TagMapEntry? entry))
                        {
                            problems.Add(new AssignmentProblem(AssignmentTexts.TagUnknown, new object?[] { goal.Id, tag }));
                        }
                        else if (entry.IsAnalog)
                        {
                            problems.Add(new AssignmentProblem(AssignmentTexts.TagNotBool, new object?[] { goal.Id, tag }));
                        }
                    }
                }
            }
            catch (SceneException e)
            {
                problems.Add(new AssignmentProblem(AssignmentTexts.SceneBroken, new object?[] { e.Message }));
            }
        }

        return problems;
    }

    /// <summary>
    /// Reads the assignment and checks it against the scene; throws an <see cref="AssignmentException"/> with every problem
    /// (the first is its <see cref="AssignmentException.Key"/>). The one call to use when an assignment is opened.
    /// </summary>
    public static Assignment Load(string json, Scene scene, AssetCatalog catalog)
    {
        Assignment assignment = FromJson(json);
        IReadOnlyList<AssignmentProblem> problems = Check(assignment, scene, catalog);
        return problems.Count == 0 ? assignment : throw new AssignmentException(problems);
    }
}

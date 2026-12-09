using FactorySim.Core.Plc;
using FactorySim.Core.Scenes;

namespace FactorySim.Core.Assignments;

/// <summary>One program in the folder of a grading run (plan 84): the student's name and the file.</summary>
/// <param name="Name">The file name without <c>.fsplc.json</c>.</param>
/// <param name="Path">The file.</param>
public sealed record GradeSubmission(string Name, string Path);

/// <summary>Plan 84: the programs of a grading run.</summary>
public static class GradeFiles
{
    /// <summary>
    /// The <c>.fsplc.json</c> files in the folder (not in the folders below it), sorted by name without regard to case, so every run
    /// takes them in the same order. The program next to the scene of the assignment (<paramref name="assignmentPath"/>) is the
    /// teacher's own and is left out, in case the scene and the programs share a folder.
    /// </summary>
    public static IReadOnlyList<GradeSubmission> Submissions(string folder, string? assignmentPath)
    {
        string? teachers = assignmentPath is null ? null : System.IO.Path.GetFullPath(PlcProjectFile.PathFor(AssignmentFile.SceneFor(assignmentPath)));
        return Directory.GetFiles(folder)
            .Where(file => file.EndsWith(PlcProjectFile.Extension, StringComparison.OrdinalIgnoreCase))
            .Where(file => teachers is null || !string.Equals(System.IO.Path.GetFullPath(file), teachers, StringComparison.OrdinalIgnoreCase))
            .Select(file => new GradeSubmission(
                System.IO.Path.GetFileName(file)[..^PlcProjectFile.Extension.Length], file))
            .OrderBy(submission => submission.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(submission => submission.Name, StringComparer.Ordinal)
            .ToArray();
    }
}

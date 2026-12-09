namespace FactorySim.Core.Assignments;

/// <summary>
/// Plan 84: the assignment that belongs to a folder of programs: the <c>.fsassignment.json</c> in that folder or, when it has none, in
/// the folder above it, or the one above that. The nearest folder that has any wins; when it has more than one the caller has to choose.
/// </summary>
public static class AssignmentFinder
{
    /// <summary>How many folders above the one with the programs are looked in.</summary>
    public const int LevelsAbove = 2;

    /// <summary>The assignment files of the nearest folder that has any, sorted by name; empty when there are none.</summary>
    public static IReadOnlyList<string> Find(string submissionsFolder)
    {
        string? folder = Path.GetFullPath(submissionsFolder);
        if (!Directory.Exists(folder))
        {
            return Array.Empty<string>();
        }

        for (int level = 0; level <= LevelsAbove && folder is not null; level++)
        {
            string[] found = Directory.GetFiles(folder, "*" + AssignmentFile.Extension)
                .Where(file => file.EndsWith(AssignmentFile.Extension, StringComparison.OrdinalIgnoreCase))
                .OrderBy(file => file, StringComparer.OrdinalIgnoreCase)
                .ToArray();
            if (found.Length > 0)
            {
                return found;
            }

            folder = Path.GetDirectoryName(folder);
        }

        return Array.Empty<string>();
    }
}

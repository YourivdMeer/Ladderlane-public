using System;
using System.Collections.Generic;
using System.IO;

namespace FactorySim.Core.Settings;

/// <summary>
/// Plan 86: the app got a name of its own and with it a user data folder of its own. At the first start everything of
/// the folder Godot used under the old name comes along: copied, not moved, and never over a file that is already there.
/// The marker alone says that it has been done; a new folder that already exists (a log, a self-test) does not.
/// </summary>
public static class UserDataMigration
{
    /// <summary>Written in the new folder once every file of the old one is there.</summary>
    public const string MigratedMarker = ".migrated-from-old-folder";

    private const string SettingsFileName = "settings.cfg";

    /// <summary>The user data folder under the old name; <paramref name="dataDir"/> is <c>%APPDATA%</c> (<c>OS.GetDataDir()</c>).</summary>
    public static string OldFolder(string dataDir) => Path.Combine(dataDir, "Godot", "app_userdata", "FactorySim");

    /// <summary>
    /// Copies the old folder into the new one, once. A file that cannot be copied does not stop the others; it is in
    /// <see cref="UserDataCopy.Failed"/>, and without the marker the next start tries it again.
    /// </summary>
    public static UserDataCopy Migrate(string oldFolder, string newFolder)
    {
        string marker = Path.Combine(newFolder, MigratedMarker);
        var failed = new List<string>();
        if (File.Exists(marker) || !Directory.Exists(oldFolder))
        {
            return new UserDataCopy(0, failed);
        }

        int copied = 0;
        foreach (string file in Directory.GetFiles(oldFolder, "*", SearchOption.AllDirectories))
        {
            string relative = Path.GetRelativePath(oldFolder, file);
            string target = Path.Combine(newFolder, relative);
            if (File.Exists(target))
            {
                continue;
            }

            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                File.Copy(file, target);
                copied++;
                if (relative.Equals(SettingsFileName, StringComparison.OrdinalIgnoreCase))
                {
                    PointAtTheCopy(target, oldFolder);
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                failed.Add($"{relative}: {e.Message}");
            }
        }

        if (failed.Count == 0)
        {
            Directory.CreateDirectory(newFolder);
            File.WriteAllText(marker, "The files of the user data folder under the old name were copied here; that folder was left as it was.\n");
        }

        return new UserDataCopy(copied, failed);
    }

    /// <summary>
    /// A scene opened through the file dialog is kept as a full path. When that path lies in the old folder, the copied
    /// settings would go on opening and saving the old file; they get the same place under <c>user://</c> instead.
    /// </summary>
    private static void PointAtTheCopy(string settingsFile, string oldFolder)
    {
        string old = oldFolder.Replace('\\', '/').TrimEnd('/') + "/";
        string text = File.ReadAllText(settingsFile);
        string rewritten = text.Replace(old, "user://", StringComparison.OrdinalIgnoreCase);
        if (!string.Equals(text, rewritten, StringComparison.Ordinal))
        {
            File.WriteAllText(settingsFile, rewritten);
        }
    }
}

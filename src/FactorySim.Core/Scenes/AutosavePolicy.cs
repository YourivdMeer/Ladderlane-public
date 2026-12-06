using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace FactorySim.Core.Scenes;

/// <summary>
/// Plan 16: the rules for automatic copies of a scene. A copy is written every two minutes of real
/// time while designing, only when the scene changed. It is called
/// <c>&lt;name&gt;.&lt;hash&gt;.&lt;yyyyMMdd-HHmmss&gt;.fsscene.json</c>: the name of the scene file, a
/// short hash of its full path (so an example and an own scene with the same name keep apart) and
/// the local time. The newest three copies of a scene stay. Plan 68: a scene with a program (<see cref="Plc.PlcProject"/>) gets a program
/// copy with every scene copy, called <c>&lt;name&gt;.&lt;hash&gt;.&lt;yyyyMMdd-HHmmss&gt;.fsplc.json</c> (the name of the scene copy
/// with another extension); it stays as long as its scene copy does.
/// </summary>
public static class AutosavePolicy
{
    public const long IntervalMs = 120_000;
    public const int Keep = 3;
    public const string Extension = ScenePaths.Extension;

    /// <summary>Plan 68: the extension of a copy of the program that goes with a scene.</summary>
    public const string PlcExtension = Plc.PlcProjectFile.Extension;

    public const string TimeFormat = "yyyyMMdd-HHmmss";

    /// <summary>True when two minutes have passed since the last save or copy and the scene changed.</summary>
    public static bool IsDue(long nowMs, long lastSaveMs, bool changed) => changed && IsTimeDue(nowMs, lastSaveMs);

    /// <summary>Only the clock part of <see cref="IsDue"/>: lets the caller skip comparing the scene every frame.</summary>
    public static bool IsTimeDue(long nowMs, long lastSaveMs) => nowMs - lastSaveMs >= IntervalMs;

    /// <summary>
    /// Plan 68: true when the scene or its program differs from the last save or copy. A program of null is "no program". With
    /// <paramref name="sceneCounts"/> false (the scene cannot change while simulating) only the program is compared.
    /// </summary>
    public static bool IsChanged(string sceneJson, string savedSceneJson, string? programJson, string? savedProgramJson, bool sceneCounts = true) =>
        (sceneCounts && sceneJson != savedSceneJson) || programJson != savedProgramJson;

    /// <summary>Letters, digits, '-' and '_' stay; everything else becomes '_'. An empty name becomes "scene".</summary>
    public static string SafeName(string name)
    {
        string safe = new(name.Select(c => char.IsLetterOrDigit(c) || c is '-' or '_' ? c : '_').ToArray());
        return safe.Length == 0 ? "scene" : safe;
    }

    /// <summary>FNV-1a (32 bit) of the path with '/' as separator and in lower case, as 8 hex digits. Stable between runs.</summary>
    public static string PathHash(string path)
    {
        string normal = path.Replace('\\', '/').ToLowerInvariant();
        uint hash = 2166136261;
        foreach (byte b in Encoding.UTF8.GetBytes(normal))
        {
            hash ^= b;
            hash *= 16777619;
        }

        return hash.ToString("x8", CultureInfo.InvariantCulture);
    }

    /// <summary>What the copies of the scene at this path have in common: the safe file name and the hash of the path.</summary>
    public static string Key(string scenePath)
    {
        int slash = Math.Max(scenePath.LastIndexOf('/'), scenePath.LastIndexOf('\\'));
        string file = ScenePaths.WithoutExtension(scenePath[(slash + 1)..]);

        return $"{SafeName(file)}.{PathHash(scenePath)}";
    }

    /// <summary>The file name of a copy of the scene at this path, written at this (local) time.</summary>
    public static string FileName(string scenePath, DateTime time) =>
        $"{Key(scenePath)}.{time.ToString(TimeFormat, CultureInfo.InvariantCulture)}{Extension}";

    /// <summary>Reads a copy's file name (or full path) back; null for any other file, also a half-written ".tmp".</summary>
    public static AutosaveCopy? Parse(string fileName)
    {
        string name = FileNameOf(fileName);
        if (!name.EndsWith(Extension, StringComparison.Ordinal) && !name.EndsWith(ScenePaths.LegacyExtension, StringComparison.Ordinal))
        {
            return null;
        }

        return ParseStem(name, ScenePaths.WithoutExtension(name));
    }

    /// <summary>Plan 68: reads the file name (or full path) of a program copy back; null for any other file.</summary>
    public static AutosaveCopy? ParsePlc(string fileName)
    {
        string name = FileNameOf(fileName);
        return name.EndsWith(PlcExtension, StringComparison.Ordinal) ? ParseStem(name, name[..^PlcExtension.Length]) : null;
    }

    private static string FileNameOf(string fileName)
    {
        int slash = Math.Max(fileName.LastIndexOf('/'), fileName.LastIndexOf('\\'));
        return fileName[(slash + 1)..];
    }

    private static AutosaveCopy? ParseStem(string name, string stem)
    {
        string[] parts = stem.Split('.');
        if (parts.Length != 3 || parts[0].Length == 0 || parts[1].Length != 8 || !parts[1].All(Uri.IsHexDigit)
            || !DateTime.TryParseExact(parts[2], TimeFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime time))
        {
            return null;
        }

        return new AutosaveCopy(name, $"{parts[0]}.{parts[1]}", time);
    }

    /// <summary>Plan 68: the file name of the program copy that was written with this scene copy (same key and time, other extension).</summary>
    public static string PlcCopyOf(string sceneCopyFileName) => ScenePaths.WithoutExtension(FileNameOf(sceneCopyFileName)) + PlcExtension;

    /// <summary>Plan 68: the program copy that belongs to this scene copy, when it is among the files; null when there is none.</summary>
    public static string? PlcCopyFor(IEnumerable<string> files, AutosaveCopy sceneCopy)
    {
        string wanted = PlcCopyOf(sceneCopy.FileName);
        return files.Any(file => string.Equals(FileNameOf(file), wanted, StringComparison.Ordinal)) ? wanted : null;
    }

    /// <summary>Plan 68: the file name of a program copy of the scene at this path, written at this (local) time.</summary>
    public static string PlcFileName(string scenePath, DateTime time) =>
        $"{Key(scenePath)}.{time.ToString(TimeFormat, CultureInfo.InvariantCulture)}{PlcExtension}";

    /// <summary>The copies of one scene among these files, newest first.</summary>
    public static IReadOnlyList<AutosaveCopy> CopiesOf(IEnumerable<string> files, string key) =>
        files.Select(Parse).Where(c => c is not null && c.Key == key).Select(c => c!)
            .OrderByDescending(c => c.Time).ThenByDescending(c => c.FileName, StringComparer.Ordinal).ToList();

    /// <summary>The file names of the copies of this scene that may go: all but the newest <paramref name="keep"/>.</summary>
    public static IReadOnlyList<string> ToDelete(IEnumerable<string> files, string key, int keep = Keep) =>
        CopiesOf(files, key).Skip(Math.Max(0, keep)).Select(c => c.FileName).ToList();

    /// <summary>
    /// Plan 68: the program copies of this scene that may go: those whose scene copy is not among the newest <paramref name="keep"/>
    /// scene copies, also one that never had a scene copy. With <paramref name="keep"/> 0 all of them (a normal save).
    /// </summary>
    public static IReadOnlyList<string> PlcToDelete(IEnumerable<string> files, string key, int keep = Keep)
    {
        string[] all = files.ToArray();
        var kept = CopiesOf(all, key).Take(Math.Max(0, keep)).Select(c => c.Time).ToHashSet();
        return all.Select(ParsePlc).Where(c => c is not null && c.Key == key && !kept.Contains(c.Time)).Select(c => c!.FileName).ToList();
    }

    /// <summary>The newest copy of this scene written after the scene file, or null.</summary>
    public static AutosaveCopy? NewestNewerThan(IEnumerable<string> files, string key, DateTime sceneFileTime) =>
        CopiesOf(files, key).FirstOrDefault(c => c.Time > sceneFileTime);
}

using System.Text.Json;
using System.Text.Json.Serialization;
using FactorySim.Core.Scenes;
using FactorySim.Core.Tags;

namespace FactorySim.Core.Plc;

/// <summary>
/// A program file that cannot be read: not JSON, not a program, or from a newer version. <see cref="Exception.Message"/> is English, for the
/// log; the app shows <see cref="Key"/> with <see cref="Args"/> in the language of the UI (<see cref="PlcProjectFile.ReasonKeys"/>).
/// </summary>
public sealed class PlcProjectException : Exception
{
    public PlcProjectException(string key, string message, object?[]? args = null, Exception? inner = null)
        : base(message, inner)
    {
        Key = key;
        Args = args ?? Array.Empty<object?>();
    }

    /// <summary>The key of the text that says what is wrong, <c>plcfile.reason.*</c>.</summary>
    public string Key { get; }

    /// <summary>The values for the placeholders of that text.</summary>
    public object?[] Args { get; }
}

/// <summary>What a program file next to a scene is.</summary>
public enum PlcFileStatus
{
    /// <summary>There is no file.</summary>
    Missing,

    /// <summary>The file is a program this version reads.</summary>
    Valid,

    /// <summary>The file is there but cannot be read; <see cref="PlcFileCheck.Error"/> says why.</summary>
    Broken,
}

/// <summary>The result of looking at a program file; <see cref="Problem"/> says what is wrong with a broken one.</summary>
public readonly record struct PlcFileCheck(PlcFileStatus Status, PlcProjectException? Problem)
{
    /// <summary>The English text of the problem, or null.</summary>
    public string? Error => Problem?.Message;
}

/// <summary>
/// Plan 68: the program of the built-in PLC in a file next to the scene. The program of <c>&lt;folder&gt;/&lt;name&gt;.fsscene.json</c>
/// is <c>&lt;folder&gt;/&lt;name&gt;.fsplc.json</c> (also for an old <c>.fslevel.json</c>); the scene file has no field for it and never
/// changes because of it. The file is JSON with the format name <c>factorysim-plc</c>: the POUs (name, kind, language, declaration, body)
/// and the I/O variables of the last <em>Laden</em> (<see cref="PlcProject.LoadedIo"/>), so a later session can show what the scene
/// changed. Version 1 is the format of a project of programs only; a project with a function block (plan 76) is written as version 2, and one with
/// a function or a data type (plan 77, which also has the <c>returnType</c> of a function) as version 3, and one with a list of global variables (plan 78, kind
/// <c>globalList</c>) as version 4, so a version of the app that reads less says that the file is from a newer version, not that it is not a program. The default
/// list <c>Globaal</c> is not written as long as nothing is declared in it (<see cref="PlcProject.IsEmptyDefaultGlobalList"/>): a project without variables of its
/// own is written exactly as it was before the lists existed. An array needs nothing in the file; it is part of the text of a declaration. A file with a version higher than <see cref="MaxVersion"/> is refused.
/// </summary>
public static class PlcProjectFile
{
    public const string Format = "factorysim-plc";
    public const int Version = 1;

    /// <summary>The version of a file with a function block in it (plan 76). A project of programs only is still written as <see cref="Version"/>.</summary>
    public const int VersionWithBlocks = 2;

    /// <summary>The version of a file with a function or a data type in it (plan 77).</summary>
    public const int VersionWithFunctions = 3;

    /// <summary>The version of a file with a list of global variables in it (plan 78).</summary>
    public const int VersionWithGlobalLists = 4;

    /// <summary>The highest version this app reads.</summary>
    public const int MaxVersion = VersionWithGlobalLists;

    public const string Extension = ".fsplc.json";

    public const string ReasonNotJson = "plcfile.reason.notjson";
    public const string ReasonNotProgram = "plcfile.reason.notprogram";
    public const string ReasonNewer = "plcfile.reason.newer";
    public const string ReasonUnnamed = "plcfile.reason.unnamed";
    public const string ReasonNoKind = "plcfile.reason.nokind";
    public const string ReasonNoMain = "plcfile.reason.nomain";
    public const string ReasonDuplicate = "plcfile.reason.duplicate";
    public const string ReasonVariable = "plcfile.reason.variable";
    public const string ReasonUnreadable = "plcfile.reason.unreadable";

    /// <summary>The keys of every reason a program file can be refused; the language files must have a text for each.</summary>
    public static readonly IReadOnlyList<string> ReasonKeys = new[]
    {
        ReasonNotJson, ReasonNotProgram, ReasonNewer, ReasonUnnamed, ReasonNoKind, ReasonNoMain, ReasonDuplicate, ReasonVariable, ReasonUnreadable,
    };

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    /// <summary>The path of the program of the scene at this path: the same name with <see cref="Extension"/>. Any path form works (<c>user://</c> too).</summary>
    public static string PathFor(string scenePath) => ScenePaths.WithoutExtension(scenePath) + Extension;

    public static string ToJson(PlcProject project)
    {
        var file = new FileDto(
            Format,
            VersionOf(project),
            project.Pous.Where(pou => !PlcProject.IsEmptyDefaultGlobalList(pou)).Select(pou => new PouDto(pou.Name, pou.Kind, pou.Language, pou.Declaration, pou.Body, pou.ReturnType.Length > 0 ? pou.ReturnType : null)).ToArray(),
            project.LoadedIo?.Select(ToDto).ToArray());
        return JsonSerializer.Serialize(file, Options) + "\n";
    }

    /// <summary>The version a project is written as: the lowest one that holds everything in it.</summary>
    private static int VersionOf(PlcProject project) =>
        project.Pous.Any(pou => pou.Kind == PlcPouKind.GlobalList && !PlcProject.IsEmptyDefaultGlobalList(pou)) ? VersionWithGlobalLists
        : project.Pous.Any(pou => pou.Kind is PlcPouKind.Function or PlcPouKind.DataType) ? VersionWithFunctions
        : project.Pous.Any(pou => pou.Kind == PlcPouKind.FunctionBlock) ? VersionWithBlocks
        : Version;

    /// <summary>Reads a program; throws a <see cref="PlcProjectException"/> that says what is wrong.</summary>
    public static PlcProject FromJson(string json)
    {
        FileDto? file;
        try
        {
            file = JsonSerializer.Deserialize<FileDto>(json, Options);
        }
        catch (JsonException e)
        {
            throw new PlcProjectException(ReasonNotJson, $"The file is not valid JSON: {e.Message}", inner: e);
        }

        if (file is null || file.Format != Format)
        {
            throw new PlcProjectException(ReasonNotProgram, $"This is not a {AppInfo.Name} program file.");
        }

        if (file.Version > MaxVersion)
        {
            throw new PlcProjectException(
                ReasonNewer, $"This program was saved by a newer version (format {file.Version}); this app reads up to {MaxVersion}.",
                new object?[] { file.Version, MaxVersion });
        }

        var pous = new List<PlcPou>();
        foreach (PouDto dto in file.Pous ?? Array.Empty<PouDto>())
        {
            if (string.IsNullOrWhiteSpace(dto.Name))
            {
                throw new PlcProjectException(ReasonUnnamed, "A POU in the file has no name.");
            }

            if (dto.Kind is null || dto.Language is null)
            {
                throw new PlcProjectException(ReasonNoKind, $"POU '{dto.Name}' has no kind or no language.", new object?[] { dto.Name });
            }

            pous.Add(new PlcPou(dto.Name, dto.Kind.Value, dto.Language.Value, dto.Declaration ?? string.Empty, dto.Body ?? string.Empty, dto.ReturnType ?? string.Empty));
        }

        if (!pous.Any(pou => pou.Name == PlcProject.MainName && pou.Kind == PlcPouKind.Program))
        {
            throw new PlcProjectException(ReasonNoMain, $"The program has no POU named {PlcProject.MainName}.", new object?[] { PlcProject.MainName });
        }

        if (pous.Select(pou => pou.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count() != pous.Count)
        {
            throw new PlcProjectException(ReasonDuplicate, "A POU name occurs more than once.");
        }

        return PlcProject.FromPous(pous, file.Io?.Select(FromDto).ToArray());
    }

    /// <summary>Tells whether this text (null for a file that is not there) is a program this version reads.</summary>
    public static PlcFileCheck Inspect(string? text)
    {
        if (text is null)
        {
            return new PlcFileCheck(PlcFileStatus.Missing, null);
        }

        try
        {
            FromJson(text);
            return new PlcFileCheck(PlcFileStatus.Valid, null);
        }
        catch (PlcProjectException e)
        {
            return new PlcFileCheck(PlcFileStatus.Broken, e);
        }
    }

    /// <summary>Looks at the program file of the scene at this file system path.</summary>
    public static PlcFileCheck InspectBeside(string scenePath)
    {
        string file = PathFor(scenePath);
        if (!File.Exists(file))
        {
            return new PlcFileCheck(PlcFileStatus.Missing, null);
        }

        try
        {
            return Inspect(File.ReadAllText(file));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return new PlcFileCheck(PlcFileStatus.Broken, new PlcProjectException(ReasonUnreadable, e.Message, new object?[] { e.Message }, e));
        }
    }

    /// <summary>
    /// Writes the scene file and its program next to it (file system paths). The scene file gets exactly <paramref name="sceneJson"/>,
    /// with or without a program. The program is written when there is one (<see cref="PlcProject.HasProgram"/>) or when a program file
    /// is already there, so a program that was emptied does not come back; a scene without a program gets no file. The program is
    /// written to a temporary file and moved into place. Returns true when a program file was written.
    /// </summary>
    public static bool SaveWithScene(string scenePath, string sceneJson, PlcProject project)
    {
        string? folder = Path.GetDirectoryName(scenePath);
        if (!string.IsNullOrEmpty(folder))
        {
            Directory.CreateDirectory(folder);
        }

        File.WriteAllText(scenePath, sceneJson);
        string programPath = PathFor(scenePath);
        if (!project.HasProgram && !File.Exists(programPath))
        {
            return false;
        }

        WriteProgram(programPath, project);
        return true;
    }

    /// <summary>
    /// Plan 69: <em>Programma opslaan als…</em>. Writes the program alone, as a copy, to a file system path of the user's choice
    /// (<see cref="WithProgramExtension"/> gives it the right extension first); the program file of the scene is not touched and the
    /// project is not marked as saved. Creates the folder; the file is written to a temporary file and moved into place.
    /// </summary>
    public static void SaveCopy(string path, PlcProject project)
    {
        string? folder = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(folder))
        {
            Directory.CreateDirectory(folder);
        }

        WriteProgram(path, project);
    }

    /// <summary>
    /// The path of a program file of the user's choice with the extension of a program file: <c>kopie</c>, <c>kopie.json</c> and
    /// <c>kopie.fsscene.json</c> become <c>kopie.fsplc.json</c>; a name that has it already is not changed, so it never gets it twice.
    /// </summary>
    public static string WithProgramExtension(string path)
    {
        if (path.EndsWith(Extension, StringComparison.OrdinalIgnoreCase))
        {
            return path;
        }

        string bare = ScenePaths.WithoutExtension(path);
        if (bare == path && path.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
        {
            bare = path[..^".json".Length];
        }

        return bare + Extension;
    }

    private static void WriteProgram(string programPath, PlcProject project)
    {
        string temporary = programPath + ".tmp";
        File.WriteAllText(temporary, ToJson(project));
        File.Move(temporary, programPath, overwrite: true);
    }

    private static IoDto ToDto(IoVariable variable) => new(
        variable.Gvl, variable.Name, variable.Type, variable.IsInput, variable.Point.Tag, variable.Point.ItemId, variable.Point.Part,
        variable.Point.Signal, variable.Point.AssetName, variable.Error);

    private static IoVariable FromDto(IoDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.Gvl) || string.IsNullOrWhiteSpace(dto.Name) || string.IsNullOrWhiteSpace(dto.Type) || dto.Tag is null)
        {
            throw new PlcProjectException(ReasonVariable, "A variable in the file has no list, name, type or tag.");
        }

        return new IoVariable(
            dto.Gvl, dto.Name, dto.Type, dto.IsInput, new IoPoint(dto.Tag, dto.ItemId, dto.Part ?? string.Empty, dto.Signal ?? string.Empty, dto.AssetName),
            dto.Error);
    }

    private sealed record FileDto(string? Format, int Version, PouDto[]? Pous, IoDto[]? Io);

    private sealed record PouDto(string? Name, PlcPouKind? Kind, PlcLanguage? Language, string? Declaration, string? Body, string? ReturnType = null);

    private sealed record IoDto(
        string? Gvl, string? Name, string? Type, bool IsInput, TagMapEntry? Tag, string? ItemId, string? Part, string? Signal, string? AssetName, string? Error);
}

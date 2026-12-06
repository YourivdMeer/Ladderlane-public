using System.Text.Json;

namespace FactorySim.Core.Localization;

/// <summary>
/// One language: a flat JSON object of key → text, with its display name in the field <c>_name</c>.
/// The code is the file name without extension (<c>lang/nl.json</c> → <c>nl</c>).
/// </summary>
public sealed class LanguageFile
{
    /// <summary>The field that holds the name shown in the language choice.</summary>
    public const string NameField = "_name";

    private LanguageFile(string code, string name, IReadOnlyDictionary<string, string> texts)
    {
        Code = code;
        Name = name;
        Texts = texts;
    }

    /// <summary>The language code, such as <c>nl</c> or <c>en</c>.</summary>
    public string Code { get; }

    /// <summary>The name of the language in that language, such as <c>Nederlands</c>.</summary>
    public string Name { get; }

    /// <summary>The texts by key, without the fields that start with an underscore.</summary>
    public IReadOnlyDictionary<string, string> Texts { get; }

    /// <summary>Reads a language file; throws on JSON that is not a flat object of strings.</summary>
    public static LanguageFile Parse(string code, string json)
    {
        using JsonDocument document = JsonDocument.Parse(json, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
        if (document.RootElement.ValueKind != JsonValueKind.Object)
        {
            throw new FormatException($"Language file '{code}' is not a JSON object.");
        }

        var texts = new Dictionary<string, string>(StringComparer.Ordinal);
        string name = code;
        foreach (JsonProperty property in document.RootElement.EnumerateObject())
        {
            if (property.Value.ValueKind != JsonValueKind.String)
            {
                throw new FormatException($"Language file '{code}': '{property.Name}' is not a string.");
            }

            string value = property.Value.GetString() ?? string.Empty;
            if (property.Name == NameField)
            {
                name = value.Length > 0 ? value : code;
            }
            else if (!property.Name.StartsWith('_'))
            {
                texts[property.Name] = value;
            }
        }

        return new LanguageFile(code, name, texts);
    }

    /// <summary>Reads a language file, or null when it is broken (the app then skips it).</summary>
    public static LanguageFile? TryParse(string code, string json)
    {
        try
        {
            return Parse(code, json);
        }
        catch (Exception exception) when (exception is JsonException or FormatException)
        {
            return null;
        }
    }

    /// <summary>The language code of a file name: <c>nl.json</c> → <c>nl</c>; null for anything that is not a <c>.json</c>.</summary>
    public static string? CodeOf(string fileName)
    {
        if (!fileName.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        string code = fileName[..^".json".Length];
        return code.Length > 0 ? code.ToLowerInvariant() : null;
    }

    /// <summary>All language files in a folder; broken files are skipped.</summary>
    public static IReadOnlyList<LanguageFile> LoadFolder(string folder)
    {
        var files = new List<LanguageFile>();
        foreach (string path in Directory.GetFiles(folder).OrderBy(path => path, StringComparer.Ordinal))
        {
            string? code = CodeOf(Path.GetFileName(path));
            if (code is not null && TryParse(code, File.ReadAllText(path)) is { } file)
            {
                files.Add(file);
            }
        }

        return files;
    }
}

using System.Globalization;

namespace FactorySim.Core.Localization;

/// <summary>
/// Plan 36: the UI texts by key for the active language. A key missing in that language falls back to
/// English, then to the key itself, so a gap shows and nothing crashes. Texts may hold placeholders
/// <c>{0}</c>, <c>{1}</c>, … as in <see cref="string.Format(string, object[])"/>.
/// </summary>
public sealed class Strings
{
    /// <summary>The language every other one falls back to.</summary>
    public const string FallbackLanguage = "en";

    /// <summary>The language when neither the settings nor Windows give one that exists.</summary>
    public const string DefaultLanguage = "nl";

    private readonly Dictionary<string, LanguageFile> _languages;
    private readonly LanguageFile? _active;
    private readonly LanguageFile? _fallback;

    public Strings(IEnumerable<LanguageFile> languages, string active)
    {
        _languages = new Dictionary<string, LanguageFile>(StringComparer.OrdinalIgnoreCase);
        foreach (LanguageFile language in languages)
        {
            _languages[language.Code] = language;
        }

        _fallback = _languages.GetValueOrDefault(FallbackLanguage);
        _active = _languages.GetValueOrDefault(active) ?? _fallback ?? _languages.Values.FirstOrDefault();
        Languages = _languages.Values.OrderBy(language => language.Name, StringComparer.CurrentCultureIgnoreCase).ToArray();
        Culture = CultureOf(Active);
    }

    /// <summary>The culture numbers are written in for the active language: a decimal comma in Dutch.</summary>
    public CultureInfo Culture { get; }

    private static CultureInfo CultureOf(string code)
    {
        try
        {
            return code.Length == 0 ? CultureInfo.InvariantCulture : CultureInfo.GetCultureInfo(code);
        }
        catch (CultureNotFoundException)
        {
            return CultureInfo.InvariantCulture;
        }
    }

    /// <summary>No languages at all: every key gives itself.</summary>
    public static Strings Empty { get; } = new(Array.Empty<LanguageFile>(), DefaultLanguage);

    /// <summary>The texts the UI uses; the app sets it once at the start.</summary>
    public static Strings Current { get; set; } = Empty;

    /// <summary>The code of the active language; empty when there are no languages.</summary>
    public string Active => _active?.Code ?? string.Empty;

    /// <summary>The languages found, sorted by name.</summary>
    public IReadOnlyList<LanguageFile> Languages { get; }

    /// <summary>True when the active language or English has a text for the key.</summary>
    public bool Has(string key) =>
        (_active?.Texts.ContainsKey(key) ?? false) || (_fallback?.Texts.ContainsKey(key) ?? false);

    /// <summary>The text for the key, with the placeholders filled in.</summary>
    public string T(string key, params object?[] args)
    {
        string? text = null;
        if (_active is not null && _active.Texts.TryGetValue(key, out string? found))
        {
            text = found;
        }
        else if (_fallback is not null && _fallback.Texts.TryGetValue(key, out string? english))
        {
            text = english;
        }

        if (text is null)
        {
            return key;
        }

        if (args.Length == 0)
        {
            return text;
        }

        try
        {
            return string.Format(Culture, text, args);
        }
        catch (FormatException)
        {
            return text;
        }
    }

    /// <summary>
    /// For texts made in Core: the text for the key when a language has it, else <paramref name="dutch"/> (the text
    /// Core always had, so Core works and tests the same without language files). Placeholders as in <see cref="T"/>.
    /// </summary>
    public static string Or(string key, string dutch, params object?[] args) => Current.TOr(key, dutch, args);

    /// <summary>The text for the key when a language has it, else <paramref name="dutch"/> with the placeholders filled in.</summary>
    public string TOr(string key, string dutch, params object?[] args)
    {
        if (Has(key))
        {
            return T(key, args);
        }

        if (args.Length == 0)
        {
            return dutch;
        }

        try
        {
            return string.Format(Culture, dutch, args);
        }
        catch (FormatException)
        {
            return dutch;
        }
    }

    /// <summary>The text for the key, or null when no language has it (for optional texts such as tooltips).</summary>
    public string? TryT(string key) => Has(key) ? T(key) : null;

    /// <summary>
    /// The language to start in: the saved one when it exists; else the one of Windows (<c>nl-BE</c> → <c>nl</c>)
    /// when it exists; else Dutch.
    /// </summary>
    public static string StartLanguage(string? saved, string uiCulture, IEnumerable<string> available)
    {
        var codes = new HashSet<string>(available, StringComparer.OrdinalIgnoreCase);
        if (!string.IsNullOrWhiteSpace(saved) && codes.Contains(saved))
        {
            return saved.ToLowerInvariant();
        }

        string windows = uiCulture.Split('-', '_')[0];
        if (windows.Length > 0 && codes.Contains(windows))
        {
            return windows.ToLowerInvariant();
        }

        return DefaultLanguage;
    }
}

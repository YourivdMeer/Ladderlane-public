using System.Collections.Generic;
using System.Linq;
using FactorySim.Core.Localization;
using Godot;

namespace FactorySim.App;

/// <summary>
/// Plan 36: the languages of the UI are the files in <c>res://lang</c>; adding a language is adding a file.
/// The language is read once at the start; another choice applies after a restart.
/// </summary>
public partial class Main
{
    private const string LanguageFolder = "res://lang";

    /// <summary>Reads the language files and makes the start language active; call after the settings, before the UI.</summary>
    private void LoadLanguages()
    {
        var files = new List<LanguageFile>();
        foreach (string name in DirAccess.GetFilesAt(LanguageFolder))
        {
            if (LanguageFile.CodeOf(name) is not { } code)
            {
                continue;
            }

            string path = $"{LanguageFolder}/{name}";
            if (LanguageFile.TryParse(code, FileAccess.GetFileAsString(path)) is { } file)
            {
                files.Add(file);
            }
            else
            {
                GD.PushWarning($"Language file {path} is broken and is skipped.");
            }
        }

        // A self-test always runs in Dutch unless --lang= says otherwise, so it does not depend on Windows.
        string active = UserArgument("--lang=") is { Length: > 0 } wanted
            ? wanted
            : SelfTestRun ? Strings.DefaultLanguage : Strings.StartLanguage(_settings.Language, OS.GetLocale(), files.Select(file => file.Code));
        Strings.Current = new Strings(files, active);
    }

    /// <summary>The languages found, for the menu.</summary>
    public IReadOnlyList<LanguageFile> Languages => Strings.Current.Languages;

    /// <summary>The language the next start will use.</summary>
    public string ChosenLanguage => _settings.Language ?? Strings.Current.Active;

    /// <summary>Remembers another language; it applies after a restart. Returns the message to show, in that language.</summary>
    public string ChooseLanguage(string code)
    {
        _settings = _settings with { Language = code };
        WriteSettings(_settings);
        var chosen = new Strings(Strings.Current.Languages, code);
        return code == Strings.Current.Active ? chosen.T("language.same") : chosen.T("language.restart");
    }
}

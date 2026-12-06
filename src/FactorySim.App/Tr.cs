global using static FactorySim.App.Tr;

using FactorySim.Core.Localization;

namespace FactorySim.App;

/// <summary>Plan 36: the short way to a UI text, <c>T("toolbar.step")</c>, in every file of the app.</summary>
public static class Tr
{
    /// <summary>The text for the key in the active language, with the placeholders filled in.</summary>
    public static string T(string key, params object?[] args) => Strings.Current.T(key, args);
}

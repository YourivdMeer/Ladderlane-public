using FactorySim.Core.Tags;

namespace FactorySim.Core.Scenes;

/// <summary>
/// The outcome of choosing an address or a variable name (plan 43): the new list of tags, whether anything changed (nothing
/// changed means no step for undo), a line for the status bar when something is worth saying, or the reason it was refused.
/// </summary>
/// <param name="Tags">The tags after the change; the same tags as before when it was refused or nothing changed.</param>
/// <param name="Changed">True when the list is not the one that came in.</param>
/// <param name="Message">A short line for the status bar (a swap, a warning); null when there is nothing to say.</param>
/// <param name="Error">Why it was refused, in plain words; null when it went through.</param>
public sealed record IoResult(IReadOnlyList<TagMapEntry> Tags, bool Changed, string? Message, string? Error)
{
    /// <summary>True when it was not refused.</summary>
    public bool Ok => Error is null;
}

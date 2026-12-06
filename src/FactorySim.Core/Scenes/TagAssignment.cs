using FactorySim.Core.Tags;

namespace FactorySim.Core.Scenes;

/// <summary>
/// The tag map of a scene together with what the toekennen of addresses had to change on its own (plan 43): the tags
/// whose own address could not stay (a clash, outside the range, a kind that no longer fits the area) and the tags
/// whose variable name was replaced (a double name in a hand-edited file). The app shows them in the status line.
/// </summary>
/// <param name="Entries">The tag map, ordered by direction, area and offset.</param>
/// <param name="AddressesLost">Tags that had an address of their own that could not stay; they are automatic now.</param>
/// <param name="VariablesChanged">Tags whose saved variable name clashed with another and got a new one.</param>
public sealed record TagAssignment(
    IReadOnlyList<TagMapEntry> Entries,
    IReadOnlyList<string> AddressesLost,
    IReadOnlyList<string> VariablesChanged);

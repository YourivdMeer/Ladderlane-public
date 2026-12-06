namespace FactorySim.App.Ui.Plc;

/// <summary>
/// Plan 66: forcing a tag from the table <em>Live waarden</em>. Kept apart from <see cref="IPlcHost"/>: the main window answers both with
/// the same object, and the window asks for this one with a cast, so the two can grow without touching each other.
/// </summary>
public interface IPlcLiveHost
{
    /// <summary>
    /// Forces a tag the way the force column of the tag table does, so the tab <em>Tags</em> shows it too: a bool tag on (not zero) or off,
    /// an Int tag to a number that is clipped to its range.
    /// </summary>
    void ForceTag(string tag, long value);

    /// <summary>Releases the force of a tag.</summary>
    void ReleaseTag(string tag);
}

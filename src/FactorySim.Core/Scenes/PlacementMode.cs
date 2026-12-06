namespace FactorySim.Core.Scenes;

/// <summary>How the editor puts items on the floor (plan 41).</summary>
public enum PlacementMode
{
    /// <summary>Everything jumps to a grid (0.25 m by default). The standard.</summary>
    Grid,

    /// <summary>An item goes exactly where the mouse is, to the millimetre.</summary>
    Free,
}

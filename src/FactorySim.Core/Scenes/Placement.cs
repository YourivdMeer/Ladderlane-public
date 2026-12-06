using System.Globalization;

namespace FactorySim.Core.Scenes;

/// <summary>
/// The rules of placing in <see cref="PlacementMode.Grid"/> and <see cref="PlacementMode.Free"/> (plan 41): where a
/// value goes, how far the fields of the editor step, and how the mode and the size of the grid are written in the
/// settings. The size of the grid is a parameter everywhere; <see cref="Scene.GridStep"/> is the default.
/// </summary>
public static class Placement
{
    /// <summary>The sizes of the grid the editor offers, in metres; 0.25 is the default.</summary>
    public static readonly IReadOnlyList<double> GridSizes = new[] { 0.1, 0.25, 0.5, 1.0 };

    /// <summary>The step of the value of an X or Z field: a millimetre. What you type stays on the millimetre.</summary>
    public const double ValueStep = 0.001;

    /// <summary>The step of the value of the field Draaiing: a degree.</summary>
    public const double YawValueStep = 1.0;

    /// <summary>Step of the arrows of an X or Z field: the grid in <see cref="PlacementMode.Grid"/>, a centimetre in <see cref="PlacementMode.Free"/>.</summary>
    public static double ArrowStep(PlacementMode mode, double grid) => mode == PlacementMode.Free ? 0.01 : grid;

    /// <summary>Step of the arrows of the field Draaiing: 15° in <see cref="PlacementMode.Grid"/>, 1° in <see cref="PlacementMode.Free"/>.</summary>
    public static double YawArrowStep(PlacementMode mode) => mode == PlacementMode.Free ? 1.0 : 15.0;

    /// <summary>
    /// A place on the floor, in metres: on the grid, or to the millimetre in Free. The grid of a quarter metre (and
    /// every size that is a power of two) comes out as <see cref="Scene.Snap"/> gives it; a grid of 0.1 is rounded to
    /// the millimetre as well, so that 0.37 becomes 0.4 and not 0.4000000000000001.
    /// </summary>
    public static double Align(double value, PlacementMode mode, double grid = Scene.GridStep)
    {
        if (mode == PlacementMode.Free)
        {
            return Math.Round(value, 3) + 0.0;      // + 0.0 turns -0 into 0
        }

        double snapped = Scene.Snap(value, grid);
        return grid == Scene.GridStep ? snapped : Math.Round(snapped, 3) + 0.0;
    }

    /// <summary>An angle in degrees, between 0 and 360 (360 itself is 0): in steps of 15° in Grid, whole degrees in Free.</summary>
    public static double AlignYaw(double degrees, PlacementMode mode)
    {
        double step = mode == PlacementMode.Free ? 1.0 : 15.0;
        double aligned = Math.Round(degrees / step) * step;
        double wrapped = aligned % 360.0;
        if (wrapped < 0.0)
        {
            wrapped += 360.0;
        }

        return wrapped + 0.0;
    }

    /// <summary>The mode as the settings keep it: "free" or "grid".</summary>
    public static string ToText(PlacementMode mode) => mode == PlacementMode.Free ? "free" : "grid";

    /// <summary>"free" is <see cref="PlacementMode.Free"/>; anything else, also nothing, is <see cref="PlacementMode.Grid"/>.</summary>
    public static PlacementMode Parse(string? text) => text == "free" ? PlacementMode.Free : PlacementMode.Grid;

    /// <summary>A size of the grid as the settings keep it: with a point, whatever the culture.</summary>
    public static string GridText(double grid) => grid.ToString("R", CultureInfo.InvariantCulture);

    /// <summary>One of <see cref="GridSizes"/>; anything else (also "0,3" or nothing) is the default of 0.25 m.</summary>
    public static double ParseGrid(string? text) =>
        double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double value) && GridSizes.Contains(value)
            ? value
            : Scene.GridStep;
}

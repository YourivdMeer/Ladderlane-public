namespace FactorySim.Core;

/// <summary>
/// How the picture of a belt moves (plan 45): the texture shifts against its UV direction, so the stripes travel
/// with the items. Shared by the straight and the curved belt.
/// </summary>
public static class BeltScroll
{
    /// <summary>
    /// The new texture offset, in 0 to 1 (a fraction of one repeat). <paramref name="speed"/> is the surface speed in
    /// m/s, positive in the direction the UV <c>u</c> runs; <paramref name="period"/> is the metres per repeat.
    /// </summary>
    public static double Advance(double offset, double speed, double period, double deltaSeconds)
    {
        double value = offset - speed / period * deltaSeconds;
        double wrapped = value - Math.Floor(value);
        return wrapped >= 1.0 ? 0.0 : wrapped;
    }
}

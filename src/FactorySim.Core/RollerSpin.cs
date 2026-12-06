namespace FactorySim.Core;

/// <summary>How far a roller turns in one step (plan 45): the surface speed over the radius, with the sign of the straight belt.</summary>
public static class RollerSpin
{
    /// <summary>The angle in radians to rotate by; 0 for a roller without a radius.</summary>
    public static double Angle(double speed, double rollerRadius, double deltaSeconds)
    {
        return rollerRadius <= 0.0 ? 0.0 : -speed / rollerRadius * deltaSeconds;
    }
}

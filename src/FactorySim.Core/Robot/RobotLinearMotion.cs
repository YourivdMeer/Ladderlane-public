namespace FactorySim.Core.Robot;

/// <summary>
/// The gripper along a straight line (plan 44, part D2): from where it is to a point, with the tool pointing down, and the
/// turn of the gripper going evenly along with it. The whole line is solved ahead of the ride in steps of
/// <see cref="StepMetres"/>; if one point cannot be reached, an axis would leave its range, or an axis would jump more than
/// <see cref="MaxJumpDegrees"/> between two steps (a pose that flips over, as near the foot of the robot), the ride is refused
/// and nothing moves. So the arm never stops half way.
///
/// The gripper runs at the line speed times the speed percentage. If an axis would then turn faster than its top speed
/// (times the percentage), the whole ride takes longer, so that the line stays straight and no axis exceeds its limit.
/// During the ride every tick solves the next point of the line, with the previous angles as the seed.
/// </summary>
public sealed class RobotLinearMotion
{
    /// <summary>Distance between the points that are checked ahead of the ride, in metres.</summary>
    public const double StepMetres = 0.005;

    /// <summary>The most an axis may turn between two checked points, in degrees.</summary>
    public const double MaxJumpDegrees = 10.0;

    /// <summary>The most the tool may be tilted from straight down at the start, in degrees.</summary>
    public const double MaxTiltDegrees = 3.0;

    private const double SafetyFactor = 1.02;
    private const double StepTurnDegrees = 5.0;

    private readonly RobotGeometry _geometry;
    private readonly double _speedPercent;
    private readonly double _lineSpeed;
    private Vector3d _start;
    private Vector3d _goal;
    private double _rzFrom;
    private double _turn;
    private double _rzGoal;
    private double _elapsed;

    /// <param name="geometry">Sizes and axis limits of the robot.</param>
    /// <param name="speedPercent">Speed as a percentage of the top speeds, 5 to 100.</param>
    /// <param name="lineSpeed">Speed of the gripper along the line at 100 percent, in millimetres per second.</param>
    public RobotLinearMotion(RobotGeometry geometry, double speedPercent, double lineSpeed)
    {
        _geometry = geometry;
        _speedPercent = Math.Clamp(speedPercent, RobotMotion.MinSpeedPercent, RobotMotion.MaxSpeedPercent);
        _lineSpeed = Math.Max(1.0, lineSpeed);
    }

    public bool Busy { get; private set; }

    /// <summary>True when the ride stopped because a point of the line could not be solved after all.</summary>
    public bool Faulted { get; private set; }

    /// <summary>How long the ride takes, in seconds.</summary>
    public double Duration { get; private set; }

    /// <summary>The angles of the last tick, or the ones the ride started from.</summary>
    public RobotAngles Angles { get; private set; } = RobotAngles.Home;

    /// <summary>
    /// Checks the line and starts the ride. False, with nothing changed, when the line is refused or the start is not
    /// with the tool pointing down. <paramref name="rzGoal"/> is the turn of the gripper at the end, see
    /// <see cref="RobotKinematics.GripperAngle"/>.
    /// </summary>
    public bool TryStart(RobotAngles from, Vector3d goal, double rzGoal)
    {
        Busy = false;
        Faulted = false;
        if (rzGoal < _geometry.Min[5] - 1e-9 || rzGoal > _geometry.Max[5] + 1e-9)
        {
            return false;
        }

        RobotFrames frames = RobotKinematics.Forward(_geometry, from);
        double tilt = Math.Acos(Math.Clamp(-frames.ToolDirection.Normalized().Y, -1.0, 1.0)) * 180.0 / Math.PI;
        if (tilt > MaxTiltDegrees)
        {
            return false;
        }

        Vector3d start = frames.Tip;
        double rzFrom = RobotKinematics.GripperAngle(_geometry, from);
        double turn = Wrap(rzGoal - rzFrom);
        double length = (goal - start).Length;
        if (length < 1e-6 && Math.Abs(turn) < 1e-6)
        {
            Angles = from;
            return true;                                // already there: a ride that takes no time
        }

        int steps = Math.Max(1, Math.Max((int)Math.Ceiling(length / StepMetres), (int)Math.Ceiling(Math.Abs(turn) / StepTurnDegrees)));
        RobotAngles previous = from;
        double slowest = 0.0;                           // the largest share of its top speed any axis needs per step
        for (int i = 0; i <= steps; i++)
        {
            double s = (double)i / steps;
            Vector3d point = start + (goal - start) * s;
            RobotAngles? solved = RobotKinematics.SolveWithRz(_geometry, point, rzFrom + turn * s, previous);
            if (solved is not { } angles || previous.MaxDifference(angles) > MaxJumpDegrees)
            {
                return false;
            }

            if (i > 0)
            {
                for (int axis = 0; axis < RobotAngles.Count; axis++)
                {
                    double top = _geometry.MaxSpeed[axis] * _speedPercent / 100.0;
                    slowest = Math.Max(slowest, Math.Abs(angles[axis] - previous[axis]) / top);
                }
            }

            previous = angles;
        }

        double byLine = length / (_lineSpeed / 1000.0 * _speedPercent / 100.0);
        double byAxes = steps * slowest * SafetyFactor;
        Duration = Math.Max(Math.Max(byLine, byAxes), 1e-3);
        _start = start;
        _goal = goal;
        _rzFrom = rzFrom;
        _turn = turn;
        _rzGoal = rzGoal;
        _elapsed = 0.0;
        Angles = from;
        Busy = true;
        return true;
    }

    /// <summary>Moves on by <paramref name="deltaSeconds"/> and returns the angles; <see cref="Busy"/> goes off at the end.</summary>
    public RobotAngles Tick(double deltaSeconds)
    {
        if (!Busy)
        {
            return Angles;
        }

        _elapsed += deltaSeconds;
        bool last = _elapsed >= Duration;
        double s = last ? 1.0 : _elapsed / Duration;
        Vector3d point = last ? _goal : _start + (_goal - _start) * s;
        double rz = last ? _rzFrom + _turn : _rzFrom + _turn * s;
        RobotAngles? solved = RobotKinematics.SolveWithRz(_geometry, point, rz, Angles);
        if (solved is { } angles)
        {
            Angles = angles;
        }
        else
        {
            Faulted = true;
            Busy = false;
            return Angles;
        }

        if (last)
        {
            Busy = false;
        }

        return Angles;
    }

    /// <summary>Ends a ride where the arm stands.</summary>
    public void Stop()
    {
        Busy = false;
    }

    private static double Wrap(double degrees)
    {
        double value = degrees % 360.0;
        if (value > 180.0)
        {
            value -= 360.0;
        }
        else if (value <= -180.0)
        {
            value += 360.0;
        }

        return value;
    }
}

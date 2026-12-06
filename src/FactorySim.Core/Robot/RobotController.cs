namespace FactorySim.Core.Robot;

/// <summary>
/// The robot controller as the PLC sees it. The PLC sets a position number in four bits and
/// gives a rising flank on <see cref="Go"/>; the robot moves to the taught position on its own
/// and reports <see cref="Busy"/> and <see cref="AtPosition"/>. Position 0 is always home;
/// 1 to 15 are taught in the editor. A go to a position that was not taught sets
/// <see cref="Error"/> and the arm stays put. A go while the robot moves is ignored.
///
/// <see cref="Grip"/> is passed on to the gripper in the scene; the controller only stores it.
/// </summary>
public sealed class RobotController
{
    public const int MaxPosition = 15;

    /// <summary>How close every axis must be to a position for <see cref="AtPosition"/>, in degrees.</summary>
    public const double Window = 0.1;

    private readonly RobotMotion _motion;
    private readonly Dictionary<int, RobotAngles> _poses = new();
    private bool _commandError;
    private bool _overload;
    private bool _previousGo;
    private bool _previousGoPoint;
    private bool _previousGoLine;
    private RobotLinearMotion? _line;

    /// <summary>After a go point: where the gripper was sent, in metres from the foot; null after a go.</summary>
    private Vector3d? _pointGoal;
    private (int X, int Y, int Z, int Rz) _pointSent;

    public RobotController(RobotGeometry geometry, double speedPercent)
    {
        Geometry = geometry;
        _motion = new RobotMotion(geometry, speedPercent);
    }

    public RobotGeometry Geometry { get; }

    public bool Pos1 { get; set; }

    public bool Pos2 { get; set; }

    public bool Pos4 { get; set; }

    public bool Pos8 { get; set; }

    public bool Go { get; set; }

    /// <summary>
    /// The position as one number (plan 44). When it is set, the controller uses it instead of the four bits; a number that
    /// was not taught, or does not exist, gives <see cref="Error"/> at the next go. Null means the bits decide.
    /// </summary>
    public int? PositionNumber { get; set; }

    public bool Grip { get; set; }

    /// <summary>The point to go to, in millimetres from the foot, in the axes of the robot itself (plan 44).</summary>
    public int PointX { get; set; }

    public int PointY { get; set; }

    public int PointZ { get; set; }

    /// <summary>A rising flank sends the gripper, pointing down, to X, Y, Z in a point-to-point ride; out of reach gives <see cref="Error"/>.</summary>
    public bool GoPoint { get; set; }

    /// <summary>
    /// A rising flank sends the gripper to X, Y, Z (and the turn <see cref="Rz"/>) along a straight line (plan 44, part D2).
    /// The line is checked ahead of the ride; a line that cannot be driven gives <see cref="Error"/> and nothing moves.
    /// </summary>
    public bool GoLine { get; set; }

    /// <summary>Speed of the gripper along a line at 100 percent speed, in millimetres per second.</summary>
    public int LineSpeed { get; set; } = 250;

    /// <summary>The turn of the gripper at the point, in degrees (see <see cref="RobotKinematics.GripperAngle"/>); 0 is along the X axis of the robot.</summary>
    public int Rz { get; set; }

    public bool Busy => _motion.Busy || _line is { Busy: true };

    public bool Error
    {
        get => _commandError || _overload;
        private set => _commandError = value;
    }

    /// <summary>The heaviest item the suction cup holds, in kilograms (plan 47).</summary>
    public const double DefaultMaxLoad = 3.0;

    public double MaxLoad { get; set; } = DefaultMaxLoad;

    /// <summary>
    /// Asks to hold an item of <paramref name="mass"/> kilograms. False, with <see cref="Error"/> on until the grip goes
    /// off or the next valid go, when the item is heavier than <see cref="MaxLoad"/>.
    /// </summary>
    public bool TryHold(double mass)
    {
        _overload = mass > MaxLoad + 1e-9;
        return !_overload;
    }

    public RobotAngles Angles => _motion.Angles;

    /// <summary>The number the position bits (or <see cref="PositionNumber"/>) give now.</summary>
    public int SelectedNumber => PositionNumber ?? StackerPositions.FromBits(Pos1, Pos2, Pos4, Pos8);

    /// <summary>
    /// The robot stands still on the position the bits name; after a go point: on the point, within a millimetre, and
    /// X, Y and Z have not changed since the flank.
    /// </summary>
    public bool AtPosition => _pointGoal is { } goal
        ? !Busy && (PointX, PointY, PointZ, Rz) == _pointSent
            && (RobotKinematics.Forward(Geometry, Angles).Tip - goal).Length <= PointWindow
        : !Busy && HasPose(SelectedNumber) && Angles.MaxDifference(Pose(SelectedNumber)) <= Window;

    /// <summary>How close the gripper must be to a point for <see cref="AtPosition"/> after a go point, in metres.</summary>
    public const double PointWindow = 0.001;

    /// <summary>Replaces the taught positions; numbers outside 1 to 15 are ignored, 0 is always home.</summary>
    public void SetPoses(IReadOnlyDictionary<int, RobotAngles> poses)
    {
        _poses.Clear();
        foreach ((int number, RobotAngles angles) in poses)
        {
            if (number is >= 1 and <= MaxPosition)
            {
                _poses[number] = Geometry.Clamp(angles);
            }
        }
    }

    public bool HasPose(int number) => number == 0 || _poses.ContainsKey(number);

    public RobotAngles Pose(int number) => number == 0 ? RobotAngles.Home : _poses[number];

    /// <summary>Puts the arm on a pose at once, for the editor's "go to".</summary>
    public void Jump(RobotAngles angles)
    {
        _line?.Stop();
        _motion.Jump(angles);
    }

    public void Tick(double deltaSeconds)
    {
        if (Go && !_previousGo && !Busy)
        {
            int number = SelectedNumber;
            Error = !HasPose(number);
            _pointGoal = null;
            if (!_commandError)
            {
                _overload = false;
                _motion.MoveTo(Pose(number));
            }
        }

        if (GoPoint && !_previousGoPoint && !Busy)
        {
            StartPoint();
        }

        if (GoLine && !_previousGoLine && !Busy)
        {
            StartLine();
        }

        if (!Grip)
        {
            _overload = false;
        }

        _previousGo = Go;
        _previousGoPoint = GoPoint;
        _previousGoLine = GoLine;
        if (_line is { Busy: true })
        {
            // The line writes the arm's angles itself, tick by tick.
            _motion.Jump(_line.Tick(deltaSeconds));
            if (_line.Faulted)
            {
                Error = true;
                _pointGoal = null;
            }
        }

        _motion.Tick(deltaSeconds);
    }

    private void StartLine()
    {
        var goal = new Vector3d(PointX / 1000.0, PointY / 1000.0, PointZ / 1000.0);
        _line = new RobotLinearMotion(Geometry, _motion.SpeedPercent, LineSpeed);
        Error = !_line.TryStart(Angles, goal, Rz);
        if (_commandError)
        {
            return;
        }

        _overload = false;
        _pointGoal = goal;
        _pointSent = (PointX, PointY, PointZ, Rz);
    }

    private void StartPoint()
    {
        var goal = new Vector3d(PointX / 1000.0, PointY / 1000.0, PointZ / 1000.0);
        RobotAngles? angles = RobotKinematics.SolveWithRz(Geometry, goal, Rz, seed: Angles);
        Error = angles is null;
        if (angles is null)
        {
            return;
        }

        _overload = false;
        _pointGoal = goal;
        _pointSent = (PointX, PointY, PointZ, Rz);
        _motion.MoveTo(angles.Value);
    }

    public void Reset()
    {
        Pos1 = false;
        Pos2 = false;
        Pos4 = false;
        Pos8 = false;
        PositionNumber = PositionNumber.HasValue ? 0 : null;
        Go = false;
        GoPoint = false;
        GoLine = false;
        _previousGoLine = false;
        _line?.Stop();
        PointX = 0;
        PointY = 0;
        PointZ = 0;
        Rz = 0;
        Grip = false;
        Error = false;
        _overload = false;
        _previousGo = false;
        _previousGoPoint = false;
        _pointGoal = null;
        _motion.Jump(RobotAngles.Home);
    }
}

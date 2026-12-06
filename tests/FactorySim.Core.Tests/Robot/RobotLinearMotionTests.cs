using FactorySim.Core.Robot;

namespace FactorySim.Core.Tests.Robot;

/// <summary>Plan 44, part D2: the gripper along a straight line.</summary>
public class RobotLinearMotionTests
{
    private const double Dt = 0.01;

    private static readonly RobotGeometry Geometry = RobotGeometry.Default;

    private static readonly Vector3d Start = new(0.30, 0.15, 0.10);

    private static readonly Vector3d End = new(0.30, 0.15, -0.30);          // 400 mm further, at the same height

    private static RobotAngles At(Vector3d point, double rz = 0.0) =>
        RobotKinematics.SolveWithRz(Geometry, point, rz, RobotAngles.Home) ?? throw new InvalidOperationException("point out of reach");

    private static Vector3d Tip(RobotAngles angles) => RobotKinematics.Forward(Geometry, angles).Tip;

    /// <summary>Distance of a tip to the line x = 0.30, y = 0.15 (it runs along Z).</summary>
    private static double OffLine(Vector3d tip) => Math.Sqrt((tip.X - 0.30) * (tip.X - 0.30) + (tip.Y - 0.15) * (tip.Y - 0.15));

    [Fact]
    public void A_line_of_400_mm_at_a_fixed_height_stays_within_a_millimetre_of_the_line()
    {
        var motion = new RobotLinearMotion(Geometry, speedPercent: 100.0, lineSpeed: 250.0);
        Assert.True(motion.TryStart(At(Start), End, 0.0));
        int ticks = (int)Math.Ceiling(motion.Duration / Dt) + 2;

        double worst = 0.0;
        int measured = 0;
        for (int i = 1; i <= ticks && motion.Busy; i++)
        {
            worst = Math.Max(worst, OffLine(Tip(motion.Tick(Dt))));
            measured++;
        }

        Assert.True(measured >= 10);
        Assert.True(worst <= 0.001, $"the tip left the line by {worst * 1000:0.00} mm");
        Assert.False(motion.Busy);
        Assert.True((Tip(motion.Angles) - End).Length <= 0.001);
    }

    [Fact]
    public void The_duration_is_length_over_line_speed_unless_an_axis_would_be_too_fast()
    {
        // At 100 mm/s (40 percent of 250 mm/s) the 400 mm take 4 s, and the axes keep up.
        var slow = new RobotLinearMotion(Geometry, speedPercent: 40.0, lineSpeed: 250.0);
        Assert.True(slow.TryStart(At(Start), End, 0.0));
        Assert.True(Math.Abs(slow.Duration - 4.0) <= Dt, $"duration {slow.Duration}");

        // At 5000 mm/s some axis has to turn faster than it may, so the ride takes longer than the 0.08 s the speed says.
        var fast = new RobotLinearMotion(Geometry, speedPercent: 100.0, lineSpeed: 5000.0);
        Assert.True(fast.TryStart(At(Start), End, 0.0));
        Assert.True(fast.Duration > 0.08 + Dt, $"duration {fast.Duration}");
    }

    [Theory]
    [InlineData(100.0, 250.0)]
    [InlineData(100.0, 5000.0)]
    [InlineData(40.0, 5000.0)]
    public void No_axis_goes_faster_than_its_limit_and_the_line_stays_straight(double percent, double lineSpeed)
    {
        var motion = new RobotLinearMotion(Geometry, percent, lineSpeed);
        Assert.True(motion.TryStart(At(Start), End, 0.0));
        RobotAngles previous = At(Start);
        double worst = 0.0;
        double straight = 0.0;
        while (motion.Busy)
        {
            RobotAngles angles = motion.Tick(Dt);
            for (int axis = 0; axis < RobotAngles.Count; axis++)
            {
                double rate = Math.Abs(angles[axis] - previous[axis]) / Dt / (Geometry.MaxSpeed[axis] * percent / 100.0);
                worst = Math.Max(worst, rate);
            }

            straight = Math.Max(straight, OffLine(Tip(angles)));
            previous = angles;
        }

        Assert.True(worst <= 1.05, $"an axis went {worst:0.00} times its limit");
        Assert.True(straight <= 0.001);
    }

    [Fact]
    public void A_line_through_the_foot_is_refused_and_nothing_moves()
    {
        var motion = new RobotLinearMotion(Geometry, 100.0, 250.0);

        Assert.False(motion.TryStart(At(new Vector3d(0.25, 0.15, 0.0)), new Vector3d(-0.25, 0.15, 0.0), 0.0));
        Assert.False(motion.Busy);
    }

    [Fact]
    public void A_line_that_passes_close_beside_the_foot_is_refused_because_axis_1_would_flip()
    {
        var motion = new RobotLinearMotion(Geometry, 100.0, 250.0);

        Assert.False(motion.TryStart(At(new Vector3d(0.25, 0.15, 0.015)), new Vector3d(-0.25, 0.15, 0.015), 0.0));
        Assert.False(motion.Busy);
    }

    [Fact]
    public void An_end_point_out_of_reach_is_refused()
    {
        var motion = new RobotLinearMotion(Geometry, 100.0, 250.0);

        Assert.False(motion.TryStart(At(Start), new Vector3d(0.30, 0.15, -1.2), 0.0));
        Assert.False(motion.Busy);
    }

    [Fact]
    public void The_turn_of_the_gripper_goes_evenly_along_the_line()
    {
        var motion = new RobotLinearMotion(Geometry, 100.0, 250.0);
        Assert.True(motion.TryStart(At(Start), End, 90.0));
        int half = (int)Math.Round(motion.Duration / 2.0 / Dt);

        for (int i = 0; i < half; i++)
        {
            motion.Tick(Dt);
        }

        double rz = RobotKinematics.GripperAngle(Geometry, motion.Angles);
        Assert.True(Math.Abs(rz - 45.0) <= 3.0, $"half way the gripper stands at {rz}");
        while (motion.Busy)
        {
            motion.Tick(Dt);
        }

        Assert.True(Math.Abs(RobotKinematics.GripperAngle(Geometry, motion.Angles) - 90.0) <= 0.5);
    }

    [Fact]
    public void A_turn_without_a_move_is_a_ride_too()
    {
        var motion = new RobotLinearMotion(Geometry, 100.0, 250.0);

        Assert.True(motion.TryStart(At(Start), Start, 120.0));
        Assert.True(motion.Busy);
        while (motion.Busy)
        {
            motion.Tick(Dt);
        }

        Assert.True(Math.Abs(RobotKinematics.GripperAngle(Geometry, motion.Angles) - 120.0) <= 0.5);
        Assert.True((Tip(motion.Angles) - Start).Length <= 0.001);
    }

    [Fact]
    public void A_start_with_the_tool_tilted_is_refused()
    {
        var motion = new RobotLinearMotion(Geometry, 100.0, 250.0);
        RobotAngles tilted = At(Start) with { A5 = At(Start).A5 + 40.0 };

        Assert.False(motion.TryStart(tilted, End, 0.0));
    }

    // ---- through the controller

    private static RobotController NewRobot(RobotAngles at)
    {
        var robot = new RobotController(Geometry, speedPercent: 100.0) { LineSpeed = 250 };
        robot.Jump(at);
        return robot;
    }

    private static void GoLine(RobotController robot, Vector3d to, int rz = 0)
    {
        robot.PointX = (int)Math.Round(to.X * 1000.0);
        robot.PointY = (int)Math.Round(to.Y * 1000.0);
        robot.PointZ = (int)Math.Round(to.Z * 1000.0);
        robot.Rz = rz;
        robot.GoLine = true;
        robot.Tick(Dt);
        robot.GoLine = false;
        robot.Tick(Dt);
    }

    private static void RunUntilIdle(RobotController robot)
    {
        for (int i = 0; i < 20000 && robot.Busy; i++)
        {
            robot.Tick(Dt);
        }

        Assert.False(robot.Busy);
    }

    [Fact]
    public void Go_line_moves_the_gripper_in_a_straight_line_and_at_pos_comes_on()
    {
        RobotController robot = NewRobot(At(Start));

        GoLine(robot, End);
        Assert.True(robot.Busy);
        Assert.False(robot.AtPosition);
        double worst = 0.0;
        while (robot.Busy)
        {
            robot.Tick(Dt);
            worst = Math.Max(worst, OffLine(Tip(robot.Angles)));
        }

        Assert.False(robot.Error);
        Assert.True(robot.AtPosition);
        Assert.True(worst <= 0.001);
    }

    [Fact]
    public void Go_and_go_point_during_a_go_line_are_ignored()
    {
        RobotController robot = NewRobot(At(Start));
        robot.SetPoses(new Dictionary<int, RobotAngles> { [1] = new RobotAngles(90, 20, 10, 0, -30, 0) });
        GoLine(robot, End);
        for (int i = 0; i < 50; i++)
        {
            robot.Tick(Dt);
        }

        robot.PositionNumber = 1;
        robot.Go = true;
        robot.Tick(Dt);
        robot.Go = false;
        robot.Tick(Dt);
        robot.PointX = 250;
        robot.GoPoint = true;
        robot.Tick(Dt);
        robot.GoPoint = false;
        RunUntilIdle(robot);

        Assert.False(robot.Error);
        Assert.True((Tip(robot.Angles) - End).Length <= 0.002, $"ended at {Tip(robot.Angles)}");
    }

    [Fact]
    public void A_line_through_the_foot_gives_error_before_the_ride_and_the_arm_stays()
    {
        RobotAngles startAngles = At(new Vector3d(0.25, 0.15, 0.0));
        RobotController robot = NewRobot(startAngles);

        GoLine(robot, new Vector3d(-0.25, 0.15, 0.0));

        Assert.True(robot.Error);
        Assert.False(robot.Busy);
        Assert.Equal(startAngles, robot.Angles);
    }

    [Fact]
    public void A_good_go_line_after_an_error_clears_it()
    {
        RobotController robot = NewRobot(At(Start));
        GoLine(robot, new Vector3d(0.30, 0.15, -1.2));
        Assert.True(robot.Error);

        GoLine(robot, End);

        Assert.False(robot.Error);
        Assert.True(robot.Busy);
    }

    [Fact]
    public void Reset_stops_a_line_ride()
    {
        RobotController robot = NewRobot(At(Start));
        GoLine(robot, End);

        robot.Reset();

        Assert.False(robot.Busy);
        Assert.Equal(RobotAngles.Home, robot.Angles);
    }
}

using FactorySim.Core.Robot;

namespace FactorySim.Core.Tests.Robot;

public class RobotLargeTests
{
    private const double Dt = 0.01;

    private static readonly RobotGeometry Large = new(0.550, 0.680, 0.120, 0.700, 0.110, 0.080);

    private static readonly RobotGeometry Xl = new(0.750, 0.980, 0.170, 1.000, 0.150, 0.100);

    private static readonly Dictionary<string, double> XlParams = new()
    {
        ["baseHeight"] = 0.750, ["upperArm"] = 0.980, ["elbowOffset"] = 0.170, ["forearm"] = 1.000,
        ["wristToFlange"] = 0.150, ["toolLength"] = 0.100,
        ["axis1Speed"] = 130, ["axis2Speed"] = 115, ["axis3Speed"] = 120,
        ["axis4Speed"] = 180, ["axis5Speed"] = 180, ["axis6Speed"] = 260,
    };

    private static double Param(IReadOnlyDictionary<string, double> values, string name, double fallback) =>
        values.TryGetValue(name, out double v) ? v : fallback;

    public static IEnumerable<object[]> Geometries() => new[] { new object[] { Large, 1.39 }, new object[] { Xl, 1.99 } };

    [Theory]
    [MemberData(nameof(Geometries))]
    public void The_reach_is_that_of_the_design(RobotGeometry geometry, double reach)
    {
        Assert.InRange(geometry.Reach, reach - 0.01, reach + 0.01);
    }

    [Theory]
    [MemberData(nameof(Geometries))]
    public void Solve_then_forward_returns_the_point_over_a_grid_within_reach(RobotGeometry geometry, double reach)
    {
        int solved = 0;
        double step = reach / 8.0;
        for (double x = -reach; x <= reach; x += step)
        {
            for (double z = -reach; z <= reach; z += step)
            {
                for (double y = 0.0; y <= geometry.BaseHeight + 0.5; y += 0.2)
                {
                    var target = new Vector3d(x, y, z);
                    RobotAngles? angles = RobotKinematics.Solve(geometry, target, toolDown: true, RobotAngles.Home);
                    if (angles is null)
                    {
                        continue;
                    }

                    solved++;
                    RobotFrames frames = RobotKinematics.Forward(geometry, angles.Value);
                    Assert.True((target - frames.Tip).Length <= 0.001, $"{target}: tip at {frames.Tip}");
                    Assert.True(geometry.WithinLimits(angles.Value));
                }
            }
        }

        Assert.True(solved > 100, $"only {solved} points solved");
    }

    [Fact]
    public void The_far_edge_of_a_belt_is_reachable_for_the_large_arm()
    {
        // On a pedestal of 0.30 m, the far edge of a belt 0.8 m wide, 0.2 m away: 1.0 m from the foot,
        // a box of 0.3 m on a belt 0.8 m high: the tip at 1.1 m above the floor, 0.8 m above the pedestal.
        RobotAngles? angles = RobotKinematics.Solve(Large, new Vector3d(1.0, 0.8, 0.0), toolDown: true, RobotAngles.Home);

        Assert.NotNull(angles);
        Assert.True(Large.WithinLimits(angles.Value));
    }

    [Fact]
    public void The_far_belt_of_two_is_reachable_for_the_extra_large_arm()
    {
        RobotAngles? angles = RobotKinematics.Solve(Xl, new Vector3d(1.8, 1.1, 0.0), toolDown: true, RobotAngles.Home);

        Assert.NotNull(angles);
        Assert.True(Xl.WithinLimits(angles.Value));
    }

    [Fact]
    public void A_point_beyond_the_reach_has_no_solution()
    {
        Assert.Null(RobotKinematics.Solve(Large, new Vector3d(1.6, 0.3, 0.0), toolDown: true, RobotAngles.Home));
        Assert.Null(RobotKinematics.Solve(Xl, new Vector3d(2.3, 0.5, 0.0), toolDown: true, RobotAngles.Home));
    }

    [Fact]
    public void Without_speeds_in_the_params_the_speeds_are_those_of_the_small_robot()
    {
        RobotGeometry geometry = RobotGeometry.FromParams((name, fallback) => fallback);

        Assert.Equal(new[] { 250.0, 250.0, 250.0, 320.0, 320.0, 420.0 }, geometry.MaxSpeed);
    }

    [Fact]
    public void The_speeds_come_from_the_params()
    {
        RobotGeometry geometry = RobotGeometry.FromParams((name, fallback) => Param(XlParams, name, fallback));

        Assert.Equal(new[] { 130.0, 115.0, 120.0, 180.0, 180.0, 260.0 }, geometry.MaxSpeed);
    }

    private static int TicksFor(RobotGeometry geometry, double percent)
    {
        var motion = new RobotMotion(geometry, percent);
        motion.MoveTo(RobotAngles.Home with { A1 = 90.0 });
        int ticks = 0;
        while (motion.Busy && ticks < 100000)
        {
            motion.Tick(Dt);
            ticks++;
        }

        return ticks;
    }

    [Fact]
    public void A_quarter_turn_of_axis_one_takes_as_long_as_its_own_speed_says()
    {
        RobotGeometry geometry = RobotGeometry.FromParams((name, fallback) => Param(XlParams, name, fallback));

        int full = TicksFor(geometry, 100.0);
        int slow = TicksFor(geometry, 40.0);

        Assert.InRange(full * Dt, 90.0 / 130.0 - Dt, 90.0 / 130.0 + Dt);
        Assert.InRange(slow * Dt, 90.0 / 130.0 * 2.5 - Dt, 90.0 / 130.0 * 2.5 + Dt);
    }

    [Fact]
    public void A_linear_motion_respects_the_own_speeds()
    {
        RobotGeometry geometry = RobotGeometry.FromParams((name, fallback) => Param(XlParams, name, fallback));
        var motion = new RobotLinearMotion(geometry, 100.0, 5000.0);
        RobotAngles start = RobotKinematics.Solve(geometry, new Vector3d(1.2, 0.8, 0.0), true, RobotAngles.Home)!.Value;
        Assert.True(motion.TryStart(start, new Vector3d(1.2, 0.8, 0.6), 0.0));

        RobotAngles previous = start;
        double worst = 0.0;
        while (motion.Busy)
        {
            RobotAngles angles = motion.Tick(Dt);
            for (int axis = 0; axis < RobotAngles.Count; axis++)
            {
                worst = Math.Max(worst, Math.Abs(angles[axis] - previous[axis]) / Dt / geometry.MaxSpeed[axis]);
            }

            previous = angles;
        }

        Assert.True(worst <= 1.05, $"an axis went {worst:0.00} times its own limit");
    }
}

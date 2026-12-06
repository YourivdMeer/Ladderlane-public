using FactorySim.Core.Robot;
using FactorySim.Core.Scenes;
using FactorySim.Core.Tags;

namespace FactorySim.Core.Tests;

/// <summary>Plan 44, parts B and C: the robot with the position as one number, and (later) a target as a point.</summary>
public class RobotNumberTests
{
    private const double Dt = 0.01;

    private static readonly AssetCatalog Catalog =
        AssetCatalog.FromJson(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "catalog.json")));

    private static readonly RobotAngles PoseThree = new(-45.0, 10.0, 20.0, 0.0, -30.0, 0.0);

    private static RobotController NewRobot()
    {
        var robot = new RobotController(RobotGeometry.Default, speedPercent: 100.0);
        robot.SetPoses(new Dictionary<int, RobotAngles> { [1] = new RobotAngles(90, 20, 10, 0, -30, 0), [3] = PoseThree });
        return robot;
    }

    private static void RunUntilIdle(RobotController robot)
    {
        for (int i = 0; i < 10000 && robot.Busy; i++)
        {
            robot.Tick(Dt);
        }

        Assert.False(robot.Busy);
    }

    private static void GoNumber(RobotController robot, int number)
    {
        robot.PositionNumber = number;
        robot.Go = true;
        robot.Tick(Dt);
        robot.Go = false;
        robot.Tick(Dt);
    }

    // ---- part B: the position as a number

    [Fact]
    public void Go_with_a_taught_position_number_moves_there_and_at_pos_comes_on()
    {
        RobotController robot = NewRobot();

        GoNumber(robot, 3);
        Assert.True(robot.Busy);
        Assert.False(robot.AtPosition);
        RunUntilIdle(robot);

        Assert.False(robot.Error);
        Assert.True(robot.AtPosition);
        Assert.Equal(PoseThree, robot.Angles);
    }

    [Fact]
    public void Position_0_is_home()
    {
        RobotController robot = NewRobot();
        GoNumber(robot, 3);
        RunUntilIdle(robot);

        GoNumber(robot, 0);
        RunUntilIdle(robot);

        Assert.False(robot.Error);
        Assert.True(robot.AtPosition);
        Assert.Equal(RobotAngles.Home, robot.Angles);
    }

    [Theory]
    [InlineData(9)]
    [InlineData(16)]
    [InlineData(-1)]
    [InlineData(30000)]
    public void A_position_that_is_not_taught_or_does_not_exist_gives_error_and_the_arm_stays(int number)
    {
        RobotController robot = NewRobot();
        RobotAngles before = robot.Angles;

        GoNumber(robot, number);
        for (int i = 0; i < 100; i++)
        {
            robot.Tick(Dt);
        }

        Assert.True(robot.Error);
        Assert.False(robot.Busy);
        Assert.False(robot.AtPosition);
        Assert.Equal(before, robot.Angles);
    }

    [Fact]
    public void Another_number_during_the_ride_does_not_change_it_and_at_pos_goes_with_the_number()
    {
        RobotController robot = NewRobot();
        GoNumber(robot, 3);

        robot.PositionNumber = 1;
        RunUntilIdle(robot);

        Assert.Equal(PoseThree, robot.Angles);
        Assert.False(robot.AtPosition);
        robot.PositionNumber = 3;
        Assert.True(robot.AtPosition);
    }

    [Fact]
    public void Without_a_number_the_bits_still_decide()
    {
        RobotController robot = NewRobot();
        robot.Pos1 = true;
        robot.Pos2 = true;
        robot.Go = true;
        robot.Tick(Dt);
        robot.Go = false;
        RunUntilIdle(robot);

        Assert.True(robot.AtPosition);
        Assert.Null(robot.PositionNumber);
        Assert.Equal(PoseThree, robot.Angles);
    }

    [Fact]
    public void A_reset_sets_the_number_to_home()
    {
        RobotController robot = NewRobot();
        GoNumber(robot, 3);
        RunUntilIdle(robot);

        robot.Reset();

        Assert.Equal(0, robot.PositionNumber);
        Assert.True(robot.AtPosition);
    }

    private static string[] Names(SceneItem item, CatalogAsset asset) => SceneTags.TagsOf(item, asset).Select(tag => tag.Name).ToArray();

    [Fact]
    public void Without_the_setting_the_tags_are_the_ones_it_had_before()
    {
        var scene = new Scene();
        CatalogAsset asset = Catalog.Get("robot_6axis");
        SceneItem robot = scene.Add(asset, 0, 0);

        string[] names = Names(robot, asset);

        Assert.Contains(robot.Name + " pos 1", names);
        Assert.Contains(robot.Name + " pos 8", names);
        Assert.DoesNotContain(robot.Name + " pos", names);
        Assert.Contains(ItemParams.Editable(asset), field => field.Name == SceneTags.RobotPositionNumber && field.IsToggle && field.Default == 0.0);
    }

    [Fact]
    public void With_the_setting_one_Int_tag_replaces_the_four_bits_and_it_is_not_clipped()
    {
        var scene = new Scene();
        CatalogAsset asset = Catalog.Get("robot_6axis");
        SceneItem robot = scene.Add(asset, 0, 0);
        scene.Tags.AddRange(SceneTags.Build(scene, Catalog));
        TagMapEntry[] before = scene.Tags.ToArray();

        robot = scene.SetParam(robot.Id, SceneTags.RobotPositionNumber, 1);
        TagDefinition[] tags = SceneTags.TagsOf(robot, asset).ToArray();
        IReadOnlyList<TagMapEntry> after = SceneTags.Build(scene, Catalog);

        Assert.DoesNotContain(tags, tag => tag.Name.Contains(" pos 1", StringComparison.Ordinal));
        TagDefinition pos = tags.Single(tag => tag.Name == robot.Name + " pos");
        Assert.Equal(TagKind.Int, pos.Kind);
        Assert.Equal(short.MinValue, pos.Min);
        Assert.Equal(short.MaxValue, pos.Max);
        TagMapEntry entry = after.Single(tag => tag.Name == robot.Name + " pos");
        Assert.Equal(ModbusArea.InputRegister, entry.Area);
        Assert.Equal(0, entry.Offset);
        foreach (TagMapEntry tag in before.Where(tag => !tag.Name.Contains(" pos ", StringComparison.Ordinal)))
        {
            Assert.Equal(tag.Offset, after.Single(other => other.Name == tag.Name).Offset);
        }
    }

    // ---- part C: a target as a point X, Y, Z in millimetres

    private static void GoPoint(RobotController robot, int x, int y, int z)
    {
        robot.PointX = x;
        robot.PointY = y;
        robot.PointZ = z;
        robot.GoPoint = true;
        robot.Tick(Dt);
        robot.GoPoint = false;
        robot.Tick(Dt);
    }

    [Fact]
    public void Go_point_moves_the_gripper_to_the_point_within_a_millimetre()
    {
        RobotController robot = NewRobot();

        GoPoint(robot, 300, 150, 100);
        Assert.True(robot.Busy);
        Assert.False(robot.AtPosition);
        RunUntilIdle(robot);

        Assert.False(robot.Error);
        Assert.True(robot.AtPosition);
        Vector3d tip = RobotKinematics.Forward(robot.Geometry, robot.Angles).Tip;
        Assert.True((tip - new Vector3d(0.300, 0.150, 0.100)).Length <= 0.001, $"tip {tip}");
        Assert.Equal(new Vector3d(0.0, -1.0, 0.0).Y, RobotKinematics.Forward(robot.Geometry, robot.Angles).ToolDirection.Normalized().Y, 6);
    }

    [Theory]
    [InlineData(2000, 0, 0)]
    [InlineData(0, 2000, 0)]
    [InlineData(-1500, 300, -1500)]
    public void A_point_out_of_reach_gives_error_and_the_arm_stays(int x, int y, int z)
    {
        RobotController robot = NewRobot();
        RobotAngles before = robot.Angles;

        GoPoint(robot, x, y, z);
        for (int i = 0; i < 100; i++)
        {
            robot.Tick(Dt);
        }

        Assert.True(robot.Error);
        Assert.False(robot.Busy);
        Assert.Equal(before, robot.Angles);
    }

    [Fact]
    public void A_point_below_the_foot_is_what_the_solver_says()
    {
        RobotController robot = NewRobot();
        RobotAngles? expected = RobotKinematics.Solve(robot.Geometry, new Vector3d(0.3, -0.4, 0.0), true, robot.Angles);

        GoPoint(robot, 300, -400, 0);

        Assert.Equal(expected is null, robot.Error);
        Assert.Equal(expected is not null, robot.Busy);
    }

    [Fact]
    public void Go_and_go_point_each_do_their_own_ride_and_at_pos_follows_the_last_one()
    {
        RobotController robot = NewRobot();
        GoPoint(robot, 300, 150, 100);
        RunUntilIdle(robot);
        Assert.True(robot.AtPosition);

        GoNumber(robot, 3);
        Assert.False(robot.AtPosition);
        RunUntilIdle(robot);
        Assert.Equal(PoseThree, robot.Angles);
        Assert.True(robot.AtPosition);

        GoPoint(robot, 300, 150, 100);
        RunUntilIdle(robot);
        Assert.True(robot.AtPosition);
        Assert.False(robot.Error);
    }

    [Fact]
    public void Another_point_during_the_ride_does_not_change_it_and_at_pos_goes_with_the_numbers()
    {
        RobotController robot = NewRobot();
        GoPoint(robot, 300, 150, 100);

        robot.PointX = 250;
        RunUntilIdle(robot);

        Vector3d tip = RobotKinematics.Forward(robot.Geometry, robot.Angles).Tip;
        Assert.True((tip - new Vector3d(0.300, 0.150, 0.100)).Length <= 0.001);
        Assert.False(robot.AtPosition);
        robot.PointX = 300;
        Assert.True(robot.AtPosition);
    }

    [Fact]
    public void An_error_goes_out_at_the_next_good_go_point()
    {
        RobotController robot = NewRobot();
        GoPoint(robot, 2000, 0, 0);
        Assert.True(robot.Error);

        GoPoint(robot, 300, 150, 100);

        Assert.False(robot.Error);
        Assert.True(robot.Busy);
    }

    [Fact]
    public void Go_point_while_the_arm_moves_is_ignored()
    {
        RobotController robot = NewRobot();
        GoNumber(robot, 3);

        GoPoint(robot, 300, 150, 100);
        RunUntilIdle(robot);

        Assert.Equal(PoseThree, robot.Angles);
        Assert.False(robot.Error);
    }

    [Fact]
    public void Without_the_setting_the_tags_are_the_ones_it_had_before_and_with_it_x_y_z_and_go_point_come_on_top()
    {
        var scene = new Scene();
        CatalogAsset asset = Catalog.Get("robot_6axis");
        SceneItem robot = scene.Add(asset, 0, 0);
        scene.Tags.AddRange(SceneTags.Build(scene, Catalog));
        TagMapEntry[] before = scene.Tags.ToArray();
        Assert.DoesNotContain(Names(robot, asset), name => name.EndsWith(" go point", StringComparison.Ordinal));
        Assert.Contains(ItemParams.Editable(asset), field => field.Name == SceneTags.RobotPointTarget && field.IsToggle && field.Default == 0.0);

        robot = scene.SetParam(robot.Id, SceneTags.RobotPointTarget, 1);
        IReadOnlyList<TagMapEntry> after = SceneTags.Build(scene, Catalog);

        Assert.Equal(new[] { "x", "y", "z", "rz" }.Select(axis => robot.Name + " " + axis).Append(robot.Name + " go point").Append(robot.Name + " go line").OrderBy(name => name),
            after.Select(tag => tag.Name).Except(before.Select(tag => tag.Name)).OrderBy(name => name));
        foreach (string axis in new[] { "x", "y", "z", "rz" })
        {
            TagMapEntry entry = after.Single(tag => tag.Name == robot.Name + " " + axis);
            Assert.Equal(TagKind.Int, entry.Kind);
            Assert.Equal(ModbusArea.InputRegister, entry.Area);
            Assert.Equal(axis == "rz" ? "°" : "mm", entry.Unit);
            Assert.Equal(short.MinValue, entry.Min ?? short.MinValue);
            Assert.Equal(short.MaxValue, entry.Max ?? short.MaxValue);
        }

        TagMapEntry goPoint = after.Single(tag => tag.Name == robot.Name + " go point");
        Assert.Equal(ModbusArea.DiscreteInput, goPoint.Area);
        Assert.All(before, tag => Assert.Equal(tag.Offset, after.Single(other => other.Name == tag.Name).Offset));
    }

    // ---- part D1: the turn of the gripper

    private static double FlangeAngle(RobotController robot) => RobotKinematics.GripperAngle(robot.Geometry, robot.Angles);

    private static void GoPointRz(RobotController robot, int x, int y, int z, int rz)
    {
        robot.Rz = rz;
        GoPoint(robot, x, y, z);
    }

    private static double WrapDegrees(double degrees)
    {
        double value = degrees % 360.0;
        return value > 180.0 ? value - 360.0 : value <= -180.0 ? value + 360.0 : value;
    }

    [Theory]
    [InlineData(0)]
    [InlineData(90)]
    [InlineData(-45)]
    [InlineData(170)]
    [InlineData(-200)]
    public void The_flange_stands_under_the_given_rz_and_the_gripper_point_stays_where_it_was_sent(int rz)
    {
        RobotController robot = NewRobot();

        GoPointRz(robot, 300, 150, 100, rz);
        RunUntilIdle(robot);

        Assert.False(robot.Error);
        Assert.True(robot.AtPosition);
        Assert.True(Math.Abs(WrapDegrees(FlangeAngle(robot) - rz)) <= 0.5, $"flange {FlangeAngle(robot)}, wanted {rz}");
        Vector3d tip = RobotKinematics.Forward(robot.Geometry, robot.Angles).Tip;
        Assert.True((tip - new Vector3d(0.300, 0.150, 0.100)).Length <= 0.001, $"tip {tip}");
    }

    [Fact]
    public void Rz_is_measured_from_the_x_axis_of_the_robot_and_positive_goes_the_way_axis_1_turns()
    {
        // At home the flange is along +X, so rz 0 is "as before" there, and a positive rz turns +X towards -Z like a positive axis 1.
        Assert.Equal(0.0, RobotKinematics.GripperAngle(RobotGeometry.Default, RobotAngles.Home), 6);
        Assert.Equal(40.0, RobotKinematics.GripperAngle(RobotGeometry.Default, RobotAngles.Home with { A1 = 40.0 }), 6);
    }

    [Theory]
    [InlineData(401)]
    [InlineData(-500)]
    [InlineData(20000)]
    public void An_rz_outside_the_range_of_axis_6_gives_error_and_no_ride(int rz)
    {
        RobotController robot = NewRobot();
        RobotAngles before = robot.Angles;

        GoPointRz(robot, 300, 150, 100, rz);

        Assert.True(robot.Error);
        Assert.False(robot.Busy);
        Assert.Equal(before, robot.Angles);
    }

    [Fact]
    public void Axis_6_takes_the_way_that_stays_closest_to_where_it_is()
    {
        RobotController robot = NewRobot();
        GoPointRz(robot, 300, 150, 100, 170);
        RunUntilIdle(robot);
        double a6 = robot.Angles.A6;

        GoPointRz(robot, 300, 150, 100, -170);        // 20 degrees further the same way round, not 340 back
        RunUntilIdle(robot);

        Assert.True(Math.Abs(robot.Angles.A6 - a6) < 30.0, $"axis 6 went from {a6} to {robot.Angles.A6}");
    }
}

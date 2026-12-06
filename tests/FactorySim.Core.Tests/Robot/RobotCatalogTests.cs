using FactorySim.Core.Scenes;
using FactorySim.Core.Robot;

namespace FactorySim.Core.Tests.Robot;

public class RobotCatalogTests
{
    private static readonly AssetCatalog Catalog =
        AssetCatalog.FromJson(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "catalog.json")));

    private static CatalogAsset Robot => Catalog.Get("robot_6axis");

    [Fact]
    public void The_robot_is_a_placeable_station()
    {
        Assert.Equal(AssetBehaviours.Robot, Robot.Behaviour);
        Assert.Equal("Robotarm 6 assen", Robot.Name);
        Assert.Equal("stations", Robot.Category);
        Assert.True(Robot.IsPlaceable);
        Assert.DoesNotContain("ABB", Robot.Name, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void The_model_has_the_seven_parts_and_a_pedestal()
    {
        foreach (string part in RobotKinematics.PartNames.Append("Pedestal"))
        {
            Assert.Contains(part, Robot.Parts);
        }

        Assert.InRange(Robot.Triangles, 1, 4999);
    }

    [Fact]
    public void The_sizes_in_the_catalogue_are_those_of_the_kinematics()
    {
        RobotGeometry fromCatalog = RobotGeometry.FromParams(Robot.Param);
        RobotGeometry expected = RobotGeometry.Default;

        foreach (string name in RobotGeometry.ParamNames)
        {
            Assert.True(Robot.Params.ContainsKey(name), $"the catalogue has no '{name}'");
        }

        Assert.Equal(expected.BaseHeight, fromCatalog.BaseHeight, 6);
        Assert.Equal(expected.UpperArm, fromCatalog.UpperArm, 6);
        Assert.Equal(expected.ElbowOffset, fromCatalog.ElbowOffset, 6);
        Assert.Equal(expected.Forearm, fromCatalog.Forearm, 6);
        Assert.Equal(expected.WristToFlange, fromCatalog.WristToFlange, 6);
        Assert.Equal(expected.ToolLength, fromCatalog.ToolLength, 6);
    }

    [Fact]
    public void The_robot_starts_slow_on_a_pedestal_at_belt_height()
    {
        Assert.Equal(40.0, Robot.Param("speed", 0.0));
        Assert.Equal(0.75, Robot.Param("pedestal", 0.0));
    }

    [Theory]
    [InlineData("robot_6axis_large", 0.55, 0.68, 0.12, 0.70, 0.11, 0.08, 0.30, 12.0, 200.0, 400.0)]
    [InlineData("robot_6axis_xl", 0.75, 0.98, 0.17, 1.00, 0.15, 0.10, 0.00, 25.0, 130.0, 260.0)]
    public void The_larger_robots_have_the_sizes_of_the_design(string id, double baseHeight, double upperArm, double elbow, double forearm,
        double wrist, double tool, double pedestal, double maxLoad, double axis1, double axis6)
    {
        CatalogAsset asset = Catalog.Get(id);
        Assert.Equal(AssetBehaviours.Robot, asset.Behaviour);
        Assert.Equal("stations", asset.Category);
        Assert.True(asset.IsPlaceable);
        foreach (string part in RobotKinematics.PartNames.Append("Pedestal"))
        {
            Assert.Contains(part, asset.Parts);
        }

        Assert.InRange(asset.Triangles, 1, 4999);
        RobotGeometry geometry = RobotGeometry.FromParams(asset.Param);
        Assert.Equal(baseHeight, geometry.BaseHeight, 6);
        Assert.Equal(upperArm, geometry.UpperArm, 6);
        Assert.Equal(elbow, geometry.ElbowOffset, 6);
        Assert.Equal(forearm, geometry.Forearm, 6);
        Assert.Equal(wrist, geometry.WristToFlange, 6);
        Assert.Equal(tool, geometry.ToolLength, 6);
        Assert.Equal(pedestal, asset.Param("pedestal", -1.0), 6);
        Assert.Equal(maxLoad, asset.Param("maxLoad", 0.0), 6);
        Assert.Equal(axis1, geometry.MaxSpeed[0], 6);
        Assert.Equal(axis6, geometry.MaxSpeed[5], 6);
        Assert.Equal(40.0, asset.Param("speed", 0.0));
    }

    [Fact]
    public void The_small_robot_keeps_its_speeds_and_has_a_load_of_3_kg()
    {
        Assert.Equal(3.0, Robot.Param("maxLoad", 0.0));
        Assert.Equal(RobotGeometry.Default.MaxSpeed, RobotGeometry.FromParams(Robot.Param).MaxSpeed);
    }
}

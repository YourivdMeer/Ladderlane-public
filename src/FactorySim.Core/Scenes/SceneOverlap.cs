namespace FactorySim.Core.Scenes;

/// <summary>
/// Finds transport parts that stand through each other. Only conveyors, curves, sorters and
/// turntables are compared: sensors, emitters, removers, rails and stops are meant to stand
/// on or over a conveyor, and stations take conveyors inside their frame.
/// </summary>
public static class SceneOverlap
{
    /// <summary>Parts may share this much, in metres, before it counts: they are meant to touch end to end.</summary>
    public const double Tolerance = 0.15;

    public static IReadOnlyList<(SceneItem First, SceneItem Second)> Find(Scene scene, AssetCatalog catalog)
    {
        var shapes = new List<(SceneItem Item, (double X, double Z)[] Corners, double MinY, double MaxY)>();
        foreach (SceneItem item in scene.Items)
        {
            if (catalog.Find(item.Asset) is { } asset && IsTransport(asset))
            {
                (double minY, double maxY) = (item.Y + asset.BoundsMin[1], item.Y + asset.BoundsMax[1]);
                shapes.Add((item, Corners(item, asset), minY, maxY));
            }
        }

        var pairs = new List<(SceneItem, SceneItem)>();
        for (int i = 0; i < shapes.Count; i++)
        {
            for (int j = i + 1; j < shapes.Count; j++)
            {
                if (Math.Min(shapes[i].MaxY, shapes[j].MaxY) - Math.Max(shapes[i].MinY, shapes[j].MinY) > Tolerance
                    && Overlaps(shapes[i].Corners, shapes[j].Corners)
                    && !EndsMeet(shapes[i].Item, shapes[j].Item, catalog))
                {
                    pairs.Add((shapes[i].Item, shapes[j].Item));
                }
            }
        }

        return pairs;
    }

    /// <summary>
    /// Plan 53: an out of one item lies on an in of the other (within <see cref="ScenePorts.SamePlace"/>, at the same height, in
    /// line): they are clicked together on purpose. A belt on the slanted exit of a wheel sorter then reaches into its corner,
    /// which is not an overlap.
    /// </summary>
    private static bool EndsMeet(SceneItem first, SceneItem second, AssetCatalog catalog)
    {
        CatalogAsset a = catalog.Get(first.Asset);
        CatalogAsset b = catalog.Get(second.Asset);
        if (!ScenePorts.HasPorts(a) || !ScenePorts.HasPorts(b))
        {
            return false;
        }

        var portsA = ScenePorts.Ports(first, a);
        var portsB = ScenePorts.Ports(second, b);
        return portsA.Any(o => !o.IsIn && portsB.Any(i => Joined(o, i))) || portsB.Any(o => !o.IsIn && portsA.Any(i => Joined(o, i)));
    }

    private static bool Joined(ScenePort end, ScenePort start) =>
        start.IsIn && Math.Abs(end.X - start.X) < ScenePorts.SamePlace && Math.Abs(end.Z - start.Z) < ScenePorts.SamePlace
        && Math.Abs(end.Y - start.Y) <= ScenePorts.HeightTolerance && end.DirX * start.DirX + end.DirZ * start.DirZ > 0.999;

    /// <summary>
    /// Plan 48: two turned rectangles overlap by more than the tolerance when that holds on each side of both
    /// (the separating axis test). On the quarter turns that is the old test on the floor box; at any other angle a belt
    /// no longer claims the larger box around it.
    /// </summary>
    private static bool Overlaps((double X, double Z)[] first, (double X, double Z)[] second)
    {
        foreach ((double X, double Z)[] shape in new[] { first, second })
        {
            for (int edge = 0; edge < 2; edge++)
            {
                double axisX = shape[edge + 1].X - shape[edge].X;
                double axisZ = shape[edge + 1].Z - shape[edge].Z;
                double length = Math.Sqrt(axisX * axisX + axisZ * axisZ);
                if (length < 1e-9)
                {
                    continue;
                }

                axisX /= length;
                axisZ /= length;
                (double minA, double maxA) = Project(first, axisX, axisZ);
                (double minB, double maxB) = Project(second, axisX, axisZ);
                if (Math.Min(maxA, maxB) - Math.Max(minA, minB) <= Tolerance)
                {
                    return false;
                }
            }
        }

        return true;
    }

    private static (double Min, double Max) Project((double X, double Z)[] corners, double axisX, double axisZ)
    {
        double min = double.MaxValue;
        double max = double.MinValue;
        foreach ((double x, double z) in corners)
        {
            double value = x * axisX + z * axisZ;
            min = Math.Min(min, value);
            max = Math.Max(max, value);
        }

        return (min, max);
    }

    /// <summary>The items that stand through another one: what the editor marks. Each item once, in the order of the scene.</summary>
    public static IReadOnlyList<SceneItem> Involved(Scene scene, AssetCatalog catalog)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach ((SceneItem first, SceneItem second) in Find(scene, catalog))
        {
            ids.Add(first.Id);
            ids.Add(second.Id);
        }

        return scene.Items.Where(item => ids.Contains(item.Id)).ToArray();
    }

    private static bool IsTransport(CatalogAsset asset) => asset.Behaviour
        is AssetBehaviours.Conveyor or AssetBehaviours.Curve or AssetBehaviours.WheelSorter or AssetBehaviours.Turntable;

    /// <summary>The four corners of the floor rectangle of the item in scene space, in order around it, after its yaw.</summary>
    internal static (double X, double Z)[] Corners(SceneItem item, CatalogAsset asset)
    {
        double yaw = item.Yaw * Math.PI / 180.0;
        double cos = Math.Cos(yaw);
        double sin = Math.Sin(yaw);
        var corners = new List<(double, double)>();
        foreach ((double x, double z) in new[]
        {
            (asset.BoundsMin[0], asset.BoundsMin[2]), (asset.BoundsMax[0], asset.BoundsMin[2]),
            (asset.BoundsMax[0], asset.BoundsMax[2]), (asset.BoundsMin[0], asset.BoundsMax[2]),
        })
        {
            // A positive yaw turns local +X towards -Z.
            corners.Add((item.X + x * cos + z * sin, item.Z - x * sin + z * cos));
        }

        return corners.ToArray();
    }
}

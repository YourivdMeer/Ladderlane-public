namespace FactorySim.Core.Scenes;

/// <summary>
/// Plan 17: the ends of straight belts and curves, and clicking one onto another while dragging.
/// <list type="bullet">
/// <item>A straight belt takes in at local (-length/2, 0) and puts out at (+length/2, 0), travelling +X; an inclined belt is
/// rise/2 lower at the in and higher at the out. <c>reverse</c> swaps in and out; <c>twoWay</c> gives each end both.</item>
/// <item>A curve takes in at local (radius, 0) travelling -Z and puts out at (0, -radius) travelling -X.</item>
/// <item>Plan 46: a turntable has four ends, each both in and out (at radius along ±X and ±Z); a chain transfer or wheel sorter
/// takes in at the back and puts out at the front and at two side ends, which lie at (<see cref="WheelExitAlong"/>, ∓width/2) and run
/// at the angle of the sorter (at 90 degrees: straight out of the sides).</item>
/// </list>
/// Only an out clicks onto an in, with the travel in line, at the same height (± 1 cm), within 0.25 m, and onto an end
/// nothing is attached to yet. A curve may be turned in quarter turns to fit (from the angle of the end, plan 48: any angle).
/// A straight belt takes the angle of the end it clicks onto when that end is off the axes, or when the belt itself is; a belt
/// on the quarter turns across an end along an axis is not turned, so it does not click.
/// </summary>
public static class ScenePorts
{
    /// <summary>How close the ends must be to click, in metres.</summary>
    public const double Reach = 0.25;

    /// <summary>Largest height difference between two ends that still click, in metres.</summary>
    public const double HeightTolerance = 0.01;

    /// <summary>Two ends closer than this are attached to each other.</summary>
    public const double SamePlace = 0.01;

    /// <summary>Only items with their origin this close to the dragged one are looked at (longest belt plus margin).</summary>
    public const double SearchRadius = 10.0;

    /// <summary>
    /// Plans 53 and 72: how far past the in end of the deck the centre of a box is when it has turned onto the raised wheels, in
    /// metres: half the width of the standard box (0.30 m). A box starts to turn as soon as its front is on the wheels and goes on
    /// in a straight line at the wheel angle from the point where it lies wholly on them. Measured with the self-tests <c>snap</c>
    /// and <c>sorterangle</c> (deck 1 m long and 0.8 m wide, wheels at 30, 45, 60 and 75 degrees): the line starts 0.13, 0.15, 0.16
    /// and 0.16 m past the in end; with a deck of 1.4 m, 0.15 m. A larger box turns later.
    /// </summary>
    public const double WheelTurnStart = 0.15;

    /// <summary>
    /// Plans 53 and 72: where a box crosses the side edge of a wheel sorter, and so where its side exits lie, as x from the middle
    /// of the deck: (width/2) ÷ tan(angle) − length/2 + <see cref="WheelTurnStart"/>. At 90 degrees (a chain transfer: the box
    /// stands still in the middle when it is carried off sideways) the exits lie straight out of the sides, at 0. Measured from
    /// 30 to 75 degrees; between 75 and 90 degrees nothing is measured, and below 30 degrees the point lies past the front end of the deck.
    /// </summary>
    public static double WheelExitAlong(double length, double width, double angleDegrees)
    {
        if (angleDegrees >= 90.0 - 1e-9)
        {
            return 0.0;
        }

        return width / 2.0 / Math.Tan(angleDegrees * Math.PI / 180.0) - length / 2.0 + WheelTurnStart;
    }

    private const string NewItemId = "\u0000new";

    /// <summary>True for the kinds of part that have ends to click (a belt, a curve, a turntable, a chain transfer or wheel sorter).</summary>
    public static bool HasPorts(CatalogAsset asset) =>
        asset.Behaviour is AssetBehaviours.Conveyor or AssetBehaviours.Curve or AssetBehaviours.Turntable or AssetBehaviours.WheelSorter;

    /// <summary>The ends of an item in world coordinates; empty for a part without ends (see <see cref="HasPorts"/>).</summary>
    public static IReadOnlyList<ScenePort> Ports(SceneItem item, CatalogAsset asset)
    {
        var local = new List<(double X, double Z, double Y, double DirX, double DirZ, bool IsIn)>();
        switch (asset.Behaviour)
        {
            case AssetBehaviours.Conveyor:
            {
                double half = asset.Param("length", 0.0) / 2.0;
                double rise = asset.Param("rise", 0.0);
                bool reverse = item.Param(SceneTags.Reverse, asset, 0.0) >= 0.5;
                bool twoWay = item.Param(SceneTags.TwoWay, asset, 0.0) >= 0.5;
                double low = item.Y - rise / 2.0;
                double high = item.Y + rise / 2.0;
                if (!reverse || twoWay)
                {
                    local.Add((-half, 0.0, low, 1.0, 0.0, true));
                    local.Add((half, 0.0, high, 1.0, 0.0, false));
                }

                if (reverse || twoWay)
                {
                    local.Add((half, 0.0, high, -1.0, 0.0, true));
                    local.Add((-half, 0.0, low, -1.0, 0.0, false));
                }

                break;
            }

            case AssetBehaviours.Curve:
            {
                double radius = asset.Param("radius", 0.0);
                local.Add((radius, 0.0, item.Y, 0.0, -1.0, true));
                local.Add((0.0, -radius, item.Y, -1.0, 0.0, false));
                break;
            }

            case AssetBehaviours.Turntable:
            {
                // Four ends, each in and out: the table runs forward and back and turns a quarter.
                double radius = asset.Param("radius", 0.0);
                foreach ((double x, double z, double dx, double dz) in new[]
                {
                    (-radius, 0.0, 1.0, 0.0), (radius, 0.0, -1.0, 0.0), (0.0, -radius, 0.0, 1.0), (0.0, radius, 0.0, -1.0),
                })
                {
                    // (dx, dz) points into the table: that is the travel of an in; an out travels the other way.
                    local.Add((x, z, item.Y, dx, dz, true));
                    local.Add((x, z, item.Y, -dx, -dz, false));
                }

                break;
            }

            case AssetBehaviours.WheelSorter:
            {
                // Plan 72: from the item, as the part in the scene does, so that an "angle" in the params of the item counts.
                double length = item.Param("length", asset, 0.0);
                double width = item.Param("width", asset, 0.0);
                double degrees = item.Param("angle", asset, 90.0);
                double half = length / 2.0;
                double halfWidth = width / 2.0;
                double angle = degrees * Math.PI / 180.0;
                double along = WheelExitAlong(length, width, degrees);
                local.Add((-half, 0.0, item.Y, 1.0, 0.0, true));
                local.Add((half, 0.0, item.Y, 1.0, 0.0, false));
                local.Add((along, -halfWidth, item.Y, Math.Cos(angle), -Math.Sin(angle), false));
                local.Add((along, halfWidth, item.Y, Math.Cos(angle), Math.Sin(angle), false));
                break;
            }

            default:
                return Array.Empty<ScenePort>();
        }

        // A positive yaw turns local +X towards -Z (as everywhere in the scene).
        double yaw = item.Yaw * Math.PI / 180.0;
        double cos = Math.Cos(yaw);
        double sin = Math.Sin(yaw);
        return local.Select(p => new ScenePort(
            item.Id,
            Clean(item.X + p.X * cos + p.Z * sin),
            p.Y,
            Clean(item.Z - p.X * sin + p.Z * cos),
            Clean(p.DirX * cos + p.DirZ * sin),
            Clean(-p.DirX * sin + p.DirZ * cos),
            p.IsIn)).ToList();
    }

    /// <summary>
    /// Where the item <paramref name="anchorId"/> clicks when dragged to (x, z), or null. The items in
    /// <paramref name="movingIds"/> (its group) move along and are not something to click onto.
    /// </summary>
    public static PortSnap? Snap(Scene scene, AssetCatalog catalog, IEnumerable<string> movingIds, string anchorId, double x, double z,
        PlacementMode mode = PlacementMode.Grid, double grid = Scene.GridStep)
    {
        if (scene.Find(anchorId) is not { } anchor || catalog.Find(anchor.Asset) is not { } asset)
        {
            return null;
        }

        var moving = new HashSet<string>(movingIds, StringComparer.Ordinal) { anchorId };
        return SnapProbe(scene, catalog, anchor, asset, x, z, moving, mode, grid);
    }

    /// <summary>Where a new item from the library, turned to <paramref name="yaw"/> and held at (x, z), clicks; or null.</summary>
    public static PortSnap? SnapNew(Scene scene, AssetCatalog catalog, CatalogAsset asset, double yaw, double x, double z,
        PlacementMode mode = PlacementMode.Grid, double grid = Scene.GridStep)
    {
        var probe = new SceneItem(NewItemId, asset.Id, string.Empty, x, asset.OriginHeight, z, yaw);
        return SnapProbe(scene, catalog, probe, asset, x, z, new HashSet<string>(StringComparer.Ordinal), mode, grid);
    }

    private static PortSnap? SnapProbe(Scene scene, AssetCatalog catalog, SceneItem item, CatalogAsset asset, double x, double z,
        HashSet<string> moving, PlacementMode mode = PlacementMode.Grid, double grid = Scene.GridStep)
    {
        if (asset.Behaviour == AssetBehaviours.ArmSorter)
        {
            return SnapBeside(scene, catalog, item, asset, x, z, mode, grid, moving);
        }

        if (!HasPorts(asset))
        {
            return null;
        }

        var others = new List<ScenePort>();
        foreach (SceneItem other in scene.Items)
        {
            if (moving.Contains(other.Id) || catalog.Find(other.Asset) is not { } otherAsset
                || Math.Abs(other.X - x) > SearchRadius || Math.Abs(other.Z - z) > SearchRadius)
            {
                continue;
            }

            others.AddRange(Ports(other, otherAsset));
        }

        // Turns to try about the item's own origin: none, except for a curve, which tries the four quarter turns from its own
        // yaw and from the angle of each end in reach (plan 48: the ends may lie at any angle).
        var turns = new List<double> { 0.0 };
        if (asset.Behaviour == AssetBehaviours.Curve)
        {
            var yaws = new List<double>();
            foreach (double k in new[] { 0.0, 90.0, 180.0, 270.0 })
            {
                yaws.Add(Normalize(item.Yaw + k));
                foreach (ScenePort theirs in others)
                {
                    if (Math.Abs(theirs.X - x) <= Reach + 2.0 && Math.Abs(theirs.Z - z) <= Reach + 2.0)
                    {
                        yaws.Add(Normalize(Math.Round(YawOf(theirs.DirX, theirs.DirZ) + k, 6) + 0.0));
                    }
                }
            }

            turns = yaws.Select(yaw => Normalize(yaw - item.Yaw)).Select(t => t > 359.9999 ? 0.0 : t).Distinct()
                .OrderBy(t => t).ToList();
            turns = turns.Where((t, i) => i == 0 || t - turns[i - 1] > 1e-6).ToList();
        }

        PortSnap? best = null;
        double bestDistance = double.MaxValue;
        foreach (double turn in turns)
        {
            SceneItem probe = item with { X = x, Z = z, Yaw = Normalize(item.Yaw + turn) };
            foreach (ScenePort mine in Ports(probe, asset))
            {
                foreach (ScenePort theirs in others)
                {
                    double distance = Math.Sqrt((mine.X - theirs.X) * (mine.X - theirs.X) + (mine.Z - theirs.Z) * (mine.Z - theirs.Z));
                    if (theirs.IsIn == mine.IsIn
                        || Math.Abs(theirs.Y - mine.Y) > HeightTolerance
                        || mine.DirX * theirs.DirX + mine.DirZ * theirs.DirZ < 0.999999
                        || distance > Reach + 1e-9
                        || distance >= bestDistance - 1e-9                        // the nearest wins; on a tie, the smaller turn
                        || !IsFree(theirs, others))
                    {
                        continue;
                    }

                    bestDistance = distance;
                    best = new PortSnap(x + theirs.X - mine.X, z + theirs.Z - mine.Z, probe.Yaw, turn, theirs.X, theirs.Y, theirs.Z, theirs.ItemId);
                }
            }
        }

        // Plan 46 and 48: a straight belt held near an end at another angle turns about its own end to that angle and clicks.
        // On the quarter turns it only does so for an end that is not along an axis (a belt across another one stays where
        // it is); a belt that was left off the quarter turns turns to every end, also an axis end.
        if (asset.Behaviour == AssetBehaviours.Conveyor)
        {
            PortSnap? turned = SnapToAngledEnd(item, asset, x, z, others, bestDistance, best?.TurnDegrees ?? 0.0);
            if (turned is not null)
            {
                best = turned;
            }
        }

        return best;
    }

    /// <summary>
    /// A belt held near an end that points another way (a side exit of a 45-degree sorter, the end of a belt at 30 degrees)
    /// turns about its own end to that angle and clicks. The distance that counts is the one at the yaw it has now, so it
    /// clicks from where you hold it. A belt on a quarter turn only does this for an end off the axes.
    /// </summary>
    private static PortSnap? SnapToAngledEnd(SceneItem item, CatalogAsset asset, double x, double z, List<ScenePort> others,
        double bestDistance, double bestTurn)
    {
        bool quarter = OnQuarterTurn(item.Yaw);
        SceneItem here = item with { X = x, Z = z };
        SceneItem flat = item with { X = 0.0, Z = 0.0, Yaw = 0.0 };
        var local = Ports(flat, asset);
        var current = Ports(here, asset);
        PortSnap? best = null;
        double nearest = bestDistance;
        double nearestTurn = bestTurn;
        for (int i = 0; i < local.Count; i++)
        {
            ScenePort mine = current[i];
            foreach (ScenePort theirs in others)
            {
                double distance = Math.Sqrt((mine.X - theirs.X) * (mine.X - theirs.X) + (mine.Z - theirs.Z) * (mine.Z - theirs.Z));
                if ((quarter && !IsSlanted(theirs)) || theirs.IsIn == mine.IsIn
                    || Math.Abs(theirs.Y - mine.Y) > HeightTolerance
                    || distance > Reach + 1e-9 || !IsFree(theirs, others))
                {
                    continue;
                }

                // Yaw that turns the local travel of this end onto the travel of the other end, and the origin that puts the ends together.
                double yaw = Normalize(Math.Round(YawOf(theirs.DirX, theirs.DirZ) - YawOf(local[i].DirX, local[i].DirZ), 6) + 0.0);
                double turn = Normalize(yaw - item.Yaw);
                double smallTurn = Math.Min(turn, 360.0 - turn);
                bool nearer = distance < nearest - 1e-9;
                bool tie = !nearer && distance <= nearest + 1e-9 && smallTurn < Math.Min(nearestTurn, 360.0 - nearestTurn) - 1e-9;
                if (!nearer && !tie)
                {
                    continue;
                }

                double radians = yaw * Math.PI / 180.0;
                double cos = Math.Cos(radians);
                double sin = Math.Sin(radians);
                double originX = theirs.X - (local[i].X * cos + local[i].Z * sin);
                double originZ = theirs.Z - (-local[i].X * sin + local[i].Z * cos);
                nearest = Math.Min(nearest, distance);
                nearestTurn = turn;
                best = new PortSnap(Clean(originX), Clean(originZ), yaw, turn, theirs.X, theirs.Y, theirs.Z, theirs.ItemId);
            }
        }

        return best;
    }

    /// <summary>
    /// Plan 49: a pivot arm sorter held near the edge of a straight, flat belt stands beside it: its pivot goes to the line
    /// beside the edge (half the width of the belt plus the setting gap), turned so that the arm points downstream, and
    /// follows the mouse along the belt (on the grid, in Free to the millimetre) but never so far that the arm reaches past the
    /// end of the belt. Left of the travel it pushes right (side 0), right of the travel it pushes left (side 1; the result says
    /// so in <see cref="PortSnap.Right"/>). A belt with two directions offers both directions; the arm then points the way
    /// that suits the side, and on a tie the left one wins. The nearest edge of all belts wins. Null when nothing is in reach.
    /// </summary>
    public static PortSnap? SnapBeside(Scene scene, AssetCatalog catalog, SceneItem item, CatalogAsset asset, double x, double z,
        PlacementMode mode = PlacementMode.Grid, double grid = Scene.GridStep, ISet<string>? moving = null)
    {
        double armLength = asset.Param("length", 1.2);
        double gap = item.Param(SceneTags.Gap, asset, SceneTags.DefaultGap);
        PortSnap? best = null;
        double bestDistance = double.MaxValue;
        foreach (SceneItem belt in scene.Items)
        {
            if (belt.Id == item.Id || (moving?.Contains(belt.Id) ?? false)
                || Math.Abs(belt.X - x) > SearchRadius || Math.Abs(belt.Z - z) > SearchRadius
                || Math.Abs(belt.Y - item.Y) > HeightTolerance
                || catalog.Find(belt.Asset) is not { Behaviour: AssetBehaviours.Conveyor } beltAsset
                || beltAsset.Param("rise", 0.0) > 0.0)
            {
                continue;
            }

            double half = beltAsset.Param("length", 0.0) / 2.0;
            double offset = beltAsset.Param("width", 0.0) / 2.0 + gap;
            bool reverse = belt.Param(SceneTags.Reverse, beltAsset, 0.0) >= 0.5;
            bool twoWay = belt.Param(SceneTags.TwoWay, beltAsset, 0.0) >= 0.5;
            double radians = belt.Yaw * Math.PI / 180.0;
            double cos = Math.Cos(radians);
            double sin = Math.Sin(radians);
            double along = (x - belt.X) * cos - (z - belt.Z) * sin;       // the mouse in the frame of the belt
            double across = (x - belt.X) * sin + (z - belt.Z) * cos;
            foreach (double d in new[] { 1.0, -1.0 })
            {
                if (d > 0.0 ? reverse && !twoWay : !reverse && !twoWay)
                {
                    continue;
                }

                double t = d * along;                                    // the mouse along the travel
                if (t < -half - Reach - 1e-9 || t > half + Reach + 1e-9)
                {
                    continue;
                }

                foreach (bool right in new[] { false, true })
                {
                    double line = (right ? d : -d) * offset;
                    double distance = Math.Abs(across - line);
                    bool tieForLeft = !right && best is { Right: true } && Math.Abs(distance - bestDistance) <= 1e-9;
                    if (distance > Reach + 1e-9 || (distance >= bestDistance - 1e-9 && !tieForLeft))       // on a tie, left wins
                    {
                        continue;
                    }

                    double placed = Math.Clamp(Placement.Align(t, mode, grid), -half, Math.Max(-half, half - armLength));
                    double localX = d * placed;
                    double yaw = Normalize(belt.Yaw + (d < 0.0 ? 180.0 : 0.0));
                    double pivotX = Clean(belt.X + localX * cos + line * sin);
                    double pivotZ = Clean(belt.Z - localX * sin + line * cos);
                    bestDistance = distance;
                    best = new PortSnap(pivotX, pivotZ, yaw, Normalize(yaw - item.Yaw), pivotX, item.Y, pivotZ, belt.Id, right);
                }
            }
        }

        return best;
    }

    /// <summary>Yaw in degrees of a travel direction: a positive yaw turns +X towards -Z.</summary>
    private static double YawOf(double dirX, double dirZ) => Math.Atan2(-dirZ, dirX) * 180.0 / Math.PI;

    /// <summary>True for an end whose travel is not along an axis (a side exit of a sorter at 45 degrees).</summary>
    private static bool IsSlanted(ScenePort port) => Math.Abs(port.DirX * port.DirZ) > 1e-6;

    /// <summary>True when no other item has an end at the same place.</summary>
    private static bool IsFree(ScenePort port, List<ScenePort> all) =>
        !all.Any(other => other.ItemId != port.ItemId
            && Math.Abs(other.X - port.X) < SamePlace && Math.Abs(other.Z - port.Z) < SamePlace
            && Math.Abs(other.Y - port.Y) < HeightTolerance);

    private static bool OnQuarterTurn(double yaw)
    {
        double rest = Math.Abs(yaw % 90.0);
        return rest < 0.01 || rest > 89.99;
    }

    private static double Normalize(double yaw)
    {
        double value = yaw % 360.0;
        return value < 0.0 ? value + 360.0 : value;
    }

    private static double Clean(double value) => Math.Round(value, 9) + 0.0;
}

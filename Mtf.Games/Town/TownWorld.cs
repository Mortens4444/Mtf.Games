using System.Numerics;

namespace Mtf.Games.Town;

/// <summary>
/// The solid things of the town for the vehicles the player drives: the buildings, the trees, the island of the
/// roundabout, the edge of the map, and the other vehicles (each one a capsule: a segment along its length with
/// half its width round it).
/// </summary>
public sealed class TownWorld(TownMap town, IReadOnlyList<TownBuilding> buildings, IReadOnlyList<Vector2> trees)
{
    private const float TreeRadius = 0.9f;
    private const float Margin = 40f;

    private readonly List<(TownObstacle Obstacle, object Owner)> movers = [];

    public TownMap Town { get; } = town ?? throw new ArgumentNullException(nameof(town));

    public IReadOnlyList<TownBuilding> Buildings { get; } = buildings ?? throw new ArgumentNullException(nameof(buildings));

    public IReadOnlyList<Vector2> Trees { get; } = trees ?? throw new ArgumentNullException(nameof(trees));

    /// <summary>What the last hit of a vehicle was: a traffic car, another vehicle, or null.</summary>
    public object? LastHit { get; private set; }

    /// <summary>Sets the moving things of this step: the traffic and the other vehicles.</summary>
    public void SetMovers(IEnumerable<(TownObstacle Obstacle, object Owner)> others)
    {
        ArgumentNullException.ThrowIfNull(others);
        movers.Clear();
        movers.AddRange(others);
    }

    public TownBump Collides(TownVehicle vehicle)
    {
        ArgumentNullException.ThrowIfNull(vehicle);
        LastHit = null;
        var (a, b, radius) = Capsule(vehicle.Obstacle);
        var middle = vehicle.Position;
        var extent = Town.Extent;
        if (middle.X < extent.Left || middle.Y < extent.Top || middle.X > extent.Right || middle.Y > extent.Bottom)
        {
            return TownBump.Edge;
        }

        // The guard rails of the motorway.
        if (middle.X > Town.Size + Margin && (Town.Motorway.HitsRail(a, radius) || Town.Motorway.HitsRail(b, radius)))
        {
            return TownBump.Building;
        }

        if (SegmentToPoint(a, b, Town.Ring.Position) < TownMap.Island + radius - 0.4f)
        {
            return TownBump.Building;
        }

        foreach (var building in Buildings)
        {
            var reach = building.Radius + 8f;
            if (MathF.Abs(building.X - middle.X) > reach || MathF.Abs(building.Z - middle.Y) > reach)
            {
                continue;
            }

            var steps = (int)MathF.Ceiling(Vector2.Distance(a, b)) + 1;
            for (var k = 0; k <= steps; k++)
            {
                if (building.DistanceTo(Vector2.Lerp(a, b, k / (float)steps)) < radius * 0.9f)
                {
                    return TownBump.Building;
                }
            }
        }

        foreach (var tree in Trees)
        {
            if (Vector2.DistanceSquared(tree, middle) < 100f && SegmentToPoint(a, b, tree) < radius + TreeRadius)
            {
                return TownBump.Building;
            }
        }

        foreach (var (obstacle, owner) in movers)
        {
            if (owner == vehicle || Vector2.DistanceSquared(obstacle.Position, middle) > 225f)
            {
                continue;
            }

            var (c, d, other) = Capsule(obstacle);
            if (SegmentToSegment(a, b, c, d) < (radius + other) * 0.92f)
            {
                LastHit = owner;
                return TownBump.Vehicle;
            }
        }

        return TownBump.None;
    }

    private static (Vector2 A, Vector2 B, float Radius) Capsule(TownObstacle obstacle)
    {
        var half = MathF.Max(0f, obstacle.Length / 2f - obstacle.Width / 2f);
        return (obstacle.Position - obstacle.Heading * half, obstacle.Position + obstacle.Heading * half, obstacle.Width / 2f);
    }

    public static float SegmentToPoint(Vector2 a, Vector2 b, Vector2 point)
    {
        var ab = b - a;
        var length = ab.LengthSquared();
        var t = length > 0f ? Math.Clamp(Vector2.Dot(point - a, ab) / length, 0f, 1f) : 0f;
        return Vector2.Distance(a + ab * t, point);
    }

    public static float SegmentToSegment(Vector2 a, Vector2 b, Vector2 c, Vector2 d)
    {
        if (Cross(a, b, c) * Cross(a, b, d) < 0f && Cross(c, d, a) * Cross(c, d, b) < 0f)
        {
            return 0f;
        }

        return MathF.Min(MathF.Min(SegmentToPoint(a, b, c), SegmentToPoint(a, b, d)), MathF.Min(SegmentToPoint(c, d, a), SegmentToPoint(c, d, b)));
    }

    private static float Cross(Vector2 p, Vector2 q, Vector2 r) => (q.X - p.X) * (r.Y - p.Y) - (q.Y - p.Y) * (r.X - p.X);
}

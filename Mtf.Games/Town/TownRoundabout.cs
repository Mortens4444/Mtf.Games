using System.Numerics;

namespace Mtf.Games.Town;

/// <summary>
/// The roundabout of the town (right-hand traffic: driven anticlockwise seen from above), of any number of arms, and
/// the turning circles at the ends of the dead ends, driven the same way. Angles grow from the south toward the east,
/// as the arms' (<see cref="TownJunction.AngleOf"/>). Two short curves join a lane to the circle with matching tangents.
/// </summary>
public static class TownRoundabout
{
    private const float Lead = 0.53f;

    /// <summary>The arc driven against the circle's way that counts as driving round it the wrong way.</summary>
    public const float Back = 0.5f;

    private static Vector2 Polar(float angle, float radius) => new(radius * MathF.Sin(angle), radius * MathF.Cos(angle));

    /// <summary>The angle of a point round the roundabout's middle.</summary>
    public static float AngleOf(TownJunction ring, Vector2 point)
    {
        ArgumentNullException.ThrowIfNull(ring);
        return MathF.Atan2(point.X - ring.X, point.Y - ring.Z);
    }

    /// <summary>The way round the roundabout from an arm to the arm it leaves by (the same one: once round).</summary>
    public static Vector2[] Path(TownJunction ring, int arm, int exit)
    {
        ArgumentNullException.ThrowIfNull(ring);
        var start = ring.ArmOf(arm).Angle;
        var end = ring.ArmOf(exit).Angle;
        while (end <= start + 0.1f)
        {
            end += 2f * MathF.PI;
        }

        var points = new List<Vector2>();
        points.AddRange(Ramp(start, 1));
        var span = end - start - 2 * Lead;
        var count = (int)MathF.Ceiling(span * TownMap.RingRadius);
        for (var i = 0; i <= count; i++)
        {
            points.Add(Polar(start + Lead + span * i / count, TownMap.RingRadius));
        }

        var leave = Ramp(end, -1);
        leave.Reverse();
        points.AddRange(leave);
        return [.. points.Select(point => point + ring.Position)];
    }

    /// <summary>
    /// The way round the turning circle at the end of a dead end: from the end of the lane that arrives, round the far
    /// side of the circle, to the start of the lane that leaves.
    /// </summary>
    public static Vector2[] TurnAround(TownJunction end)
    {
        ArgumentNullException.ThrowIfNull(end);
        var arm = end.Arms.First();
        var way = end.Outbound(arm);
        var start = way * end.StopOf(arm) + TownMap.RightOf(-way) * TownMap.Lane;
        var finish = way * end.StopOf(arm) + TownMap.RightOf(way) * TownMap.Lane;
        var from = TownJunction.AngleOf(start);
        var to = TownJunction.AngleOf(finish);
        while (to <= from)
        {
            to += 2f * MathF.PI;
        }

        const int count = 24;
        var points = new Vector2[count + 1];
        for (var k = 0; k <= count; k++)
        {
            var t = k / (float)count;
            var radius = start.Length() + (finish.Length() - start.Length()) * t + MathF.Sin(t * MathF.PI) * 0.4f;
            points[k] = end.Position + Polar(from + (to - from) * t, radius);
        }

        return points;
    }

    /// <summary>
    /// Whether a car at the arm may enter: no car coming round from the left close to its merge,
    /// and a car length clear beyond it. A car leaving down this arm is no contender.
    /// </summary>
    public static bool EntryFree(TownJunction ring, int arm, IEnumerable<TownContender> others)
    {
        ArgumentNullException.ThrowIfNull(ring);
        ArgumentNullException.ThrowIfNull(others);
        var mine = ring.ArmOf(arm).Angle;
        return !others.Any(other =>
        {
            if (other.Junction != ring || !other.Inside)
            {
                return false;
            }

            if (other.Pose is not { } pose)
            {
                // Committed, not yet across the line.
                return true;
            }

            var angle = AngleOf(ring, pose.Position) - mine;
            var ahead = MathF.Atan2(MathF.Sin(angle), MathF.Cos(angle)) * TownMap.RingRadius;
            if (!other.Player && other.Exit == arm && ahead < 0)
            {
                return false;
            }

            return ahead < Lead * TownMap.RingRadius + 6f && ahead > -MathF.Max(7f, 2.5f * MathF.Abs(other.Speed));
        });
    }

    private static List<Vector2> Ramp(float angle, int side)
    {
        var direction = Polar(angle, 1f);
        var bent = angle + side * Lead;
        Vector2 LaneAt(float distance) => new(distance * direction.X + side * TownMap.Lane * direction.Y, distance * direction.Y - side * TownMap.Lane * direction.X);
        var p = LaneAt(TownMap.Entry);
        var q = LaneAt(12f);
        var s = Polar(bent, TownMap.RingRadius);
        var r = new Vector2(s.X - side * 2.4f * MathF.Cos(bent), s.Y + side * 2.4f * MathF.Sin(bent));
        var points = new List<Vector2>(10);
        for (var k = 0; k < 10; k++)
        {
            var t = k / 10f;
            var u = 1f - t;
            points.Add(u * u * u * p + 3f * t * u * (u * q + t * r) + t * t * t * s);
        }

        return points;
    }
}

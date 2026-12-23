using System.Numerics;

namespace Mtf.Games.Town;

/// <summary>A place and a heading (a unit vector) in the town.</summary>
public readonly record struct TownPose(Vector2 Position, Vector2 Heading);

/// <summary>
/// Polylines of the town: lanes and the ways through the crossroads.
/// </summary>
public static class TownPath
{
    public static float Length(IReadOnlyList<Vector2> points)
    {
        ArgumentNullException.ThrowIfNull(points);
        var length = 0f;
        for (var i = 1; i < points.Count; i++)
        {
            length += Vector2.Distance(points[i - 1], points[i]);
        }

        return length;
    }

    /// <summary>The point a distance along the polyline and the heading there.</summary>
    public static TownPose Along(IReadOnlyList<Vector2> points, float distance)
    {
        ArgumentNullException.ThrowIfNull(points);
        var left = MathF.Max(0f, distance);
        for (var i = 1; i < points.Count; i++)
        {
            var a = points[i - 1];
            var b = points[i];
            var length = Vector2.Distance(a, b);
            if (left <= length || i == points.Count - 1)
            {
                var u = length > 0f ? MathF.Min(1f, left / length) : 0f;
                var heading = length > 0f ? (b - a) / length : Vector2.UnitX;
                return new TownPose(Vector2.Lerp(a, b, u), heading);
            }

            left -= length;
        }

        return new TownPose(points.Count > 0 ? points[0] : Vector2.Zero, Vector2.UnitX);
    }

    /// <summary>
    /// Where a point is beside a polyline: the metres along it to the place nearest the point (its ends run on straight,
    /// so the metres may be negative or more than its length) and the metres to its right there.
    /// </summary>
    public static (float Along, float Side) Locate(IReadOnlyList<Vector2> points, Vector2 point)
    {
        ArgumentNullException.ThrowIfNull(points);
        var best = float.MaxValue;
        var along = 0f;
        var side = 0f;
        var walked = 0f;
        for (var k = 1; k < points.Count; k++)
        {
            var a = points[k - 1];
            var length = Vector2.Distance(a, points[k]);
            if (length <= 0f)
            {
                continue;
            }

            var way = (points[k] - a) / length;
            var relative = point - a;
            var onLine = MathF.Max(k == 1 ? float.MinValue : 0f, MathF.Min(k == points.Count - 1 ? float.MaxValue : length, Vector2.Dot(relative, way)));
            var distance = Vector2.DistanceSquared(relative, way * onLine);
            if (distance < best)
            {
                best = distance;
                along = walked + onLine;
                side = Vector2.Dot(relative, TownMap.RightOf(way));
            }

            walked += length;
        }

        return (along, side);
    }

    /// <summary>The angle of a heading on the screen (x to the right, y down), in radians.</summary>
    public static float AngleOf(Vector2 heading) => MathF.Atan2(heading.Y, heading.X);

    /// <summary>The heading of an angle on the screen.</summary>
    public static Vector2 HeadingOf(float angle) => new(MathF.Cos(angle), MathF.Sin(angle));

    /// <summary>An angle wrapped into [-pi, pi].</summary>
    public static float Wrap(float angle) => MathF.Atan2(MathF.Sin(angle), MathF.Cos(angle));
}

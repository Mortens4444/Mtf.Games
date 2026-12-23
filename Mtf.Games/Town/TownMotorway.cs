using System.Drawing;
using System.Numerics;

namespace Mtf.Games.Town;

/// <summary>The part of the motorway a car is on.</summary>
public enum TownMotorwayPart
{
    Ring,
    Exit,
    Entry
}

/// <summary>The strip of the motorway a car is in.</summary>
public enum TownMotorwayLane
{
    /// <summary>On a ramp.</summary>
    Ramp,

    /// <summary>On the median, between the carriageways.</summary>
    Median,

    /// <summary>On the other carriageway, against its way.</summary>
    Inner,

    Left,
    Right,

    /// <summary>The acceleration or the deceleration lane.</summary>
    Extra,

    /// <summary>The hard shoulder.</summary>
    Shoulder
}

/// <summary>
/// Where a car is on the motorway: the part, the place along the ring (s, metres from the north end of its west
/// straight) and across it (d, metres from the median, + toward the outer carriageway's right), the lane, how far its
/// heading goes the carriageway's way (1 along it, -1 against it), the speed limit there and, on a ramp, the part of
/// the ramp behind it (0 to 1).
/// </summary>
public sealed record TownMotorwayPlace(TownMotorwayPart Part, float S, float D, TownMotorwayLane Lane, float Along, float Limit, float T = 0f);

/// <summary>
/// The motorway beside the town, ported from the browser version: a closed ring behind the main road's loop, two
/// straights of <see cref="Straight"/> metres and two half circles of <see cref="Radius"/> (about 5.8 km), 2 + 2 lanes of
/// <see cref="LaneWidth"/> metres, a hard shoulder, a median with its guard rail; <see cref="Limit"/> km/h. The link road
/// ends <see cref="Gap"/> metres west of the ring's west straight; the exit ramp leaves the outer carriageway through a
/// deceleration lane and curves into the link's westbound lane, the entry ramp leaves the link's eastbound lane and
/// curves onto an acceleration lane of <see cref="Acceleration"/> metres with its taper. Right-hand traffic: the outer
/// carriageway runs south on the west straight (anticlockwise on the map), the inner one the other way.
/// </summary>
public sealed class TownMotorway
{
    public const float Straight = 1500f;
    public const float Radius = 450f;
    public const float LaneWidth = 3.75f;
    public const float Median = 2.5f;
    public const float Shoulder = 2.5f;
    public const float Acceleration = 250f;
    public const float Limit = 130f;
    public const float RampLimit = 70f;
    public const float Gap = 160f;

    /// <summary>The middle of the left lane, from the median.</summary>
    public const float LeftLane = Median + LaneWidth / 2f;

    /// <summary>The middle of the right lane.</summary>
    public const float RightLane = Median + 1.5f * LaneWidth;

    /// <summary>The edge line of the right lane.</summary>
    public const float Edge = Median + 2f * LaneWidth;

    /// <summary>The middle of the acceleration and the deceleration lane.</summary>
    public const float ExtraLane = Edge + LaneWidth / 2f;

    /// <summary>The edge line beyond the acceleration and the deceleration lane.</summary>
    public const float ExtraEdge = Edge + LaneWidth - 0.2f;

    /// <summary>The thick broken line between an acceleration or a deceleration lane and the right lane: half paint, half gap, over these metres.</summary>
    public const float ExtraDashes = 8f;

    /// <summary>The outer guard rail.</summary>
    public const float Outer = Edge + Shoulder + 0.6f;

    private readonly float west;
    private readonly float north;
    private readonly float south;
    private readonly float middle;

    public TownMotorway(Vector2 link)
    {
        Link = link;
        west = link.X + Gap;
        north = link.Y - Straight / 2f;
        south = link.Y + Straight / 2f;
        middle = west + Radius;
        Total = 2f * Straight + 2f * MathF.PI * Radius;
        Junction = Straight / 2f;
        var exitAt = Junction - 170f;
        var entryAt = Junction + 170f;
        Deceleration = (exitAt - Acceleration, exitAt);
        Accelerating = (entryAt, entryAt + Acceleration);
        Taper = (entryAt + Acceleration, entryAt + Acceleration + 60f);
        const float lane = TownMap.Lane;
        ExitRamp = Bezier(PointAt(exitAt, ExtraLane).Position, Vector2.UnitY, link - new Vector2(0f, lane), -Vector2.UnitX);
        EntryRamp = Bezier(link + new Vector2(0f, lane), Vector2.UnitX, PointAt(entryAt, ExtraLane).Position, Vector2.UnitY);
    }

    /// <summary>The east end of the link road.</summary>
    public Vector2 Link { get; }

    /// <summary>The length of the ring along its median.</summary>
    public float Total { get; }

    /// <summary>Where along the ring the junction with the link road is.</summary>
    public float Junction { get; }

    /// <summary>The deceleration lane before the exit: from, to (along the ring).</summary>
    public (float From, float To) Deceleration { get; }

    /// <summary>The acceleration lane after the entry.</summary>
    public (float From, float To) Accelerating { get; }

    /// <summary>The end of the acceleration lane, narrowing into the right lane.</summary>
    public (float From, float To) Taper { get; }

    /// <summary>The exit ramp from the deceleration lane to the link road's westbound lane.</summary>
    public IReadOnlyList<Vector2> ExitRamp { get; }

    /// <summary>The entry ramp from the link road's eastbound lane to the acceleration lane.</summary>
    public IReadOnlyList<Vector2> EntryRamp { get; }

    /// <summary>The box of the ring with its rails and some country round it.</summary>
    public RectangleF Bounds => RectangleF.FromLTRB(Link.X - 20f, north - Radius - Outer - 150f, middle + Radius + Outer + 150f, south + Radius + Outer + 150f);

    /// <summary>The point at (s, d) and the outer carriageway's heading there.</summary>
    public TownPose PointAt(float s, float d)
    {
        var (point, heading) = Base(s);
        return new TownPose(point + TownMap.RightOf(heading) * d, heading);
    }

    /// <summary>How much longer a lane at d is than the median between two places along the ring (the curves).</summary>
    public float Stretch(float s, float d)
    {
        s = Wrap(s);
        var arc = MathF.PI * Radius;
        var curve = (s > Straight && s < Straight + arc) || s > 2f * Straight + arc;
        return curve ? (Radius + d) / Radius : 1f;
    }

    /// <summary>A place in the ring's frame: along it (s) and across it (d).</summary>
    public (float S, float D) FrameOf(Vector2 point)
    {
        if (point.Y >= north && point.Y <= south)
        {
            return point.X < middle ? (point.Y - north, west - point.X) : (Straight + MathF.PI * Radius + south - point.Y, point.X - (middle + Radius));
        }

        var isSouth = point.Y > south;
        var angle = MathF.Atan2(point.Y - (isSouth ? south : north), point.X - middle);
        var distance = Vector2.Distance(point, new Vector2(middle, isSouth ? south : north));
        return (isSouth ? Straight + (MathF.PI - angle) * Radius : 2f * Straight + MathF.PI * Radius - angle * Radius, distance - Radius);
    }

    /// <summary>Wraps a place along the ring into [0, Total).</summary>
    public float Wrap(float s) => ((s % Total) + Total) % Total;

    /// <summary>The metres from a to b along the ring, the outer carriageway's way.</summary>
    public float Ahead(float from, float to) => Wrap(to - from);

    /// <summary>True when the place along the ring has a deceleration or an acceleration lane beside it.</summary>
    public bool HasExtraLane(float s) => (s > Deceleration.From && s < Deceleration.To + 20f) || (s > Accelerating.From - 20f && s < Taper.To);

    /// <summary>True where the outer rail is open for the ramps: along their curves to and from the extra lanes.</summary>
    public bool RailOpen(float s) => (s > Deceleration.From && s < Deceleration.To + 150f) || (s > Accelerating.From - 150f && s < Taper.To);

    /// <summary>Where a car at a place, heading so, is on the motorway, or null off it.</summary>
    public TownMotorwayPlace? PlaceOf(Vector2 point, Vector2 heading)
    {
        foreach (var (part, ramp) in (ReadOnlySpan<(TownMotorwayPart, IReadOnlyList<Vector2>)>)[(TownMotorwayPart.Exit, ExitRamp), (TownMotorwayPart.Entry, EntryRamp)])
        {
            var (t, off, way) = OnRamp(ramp, point);
            if (off < 3.5f && t > 0.02f && t < 0.98f)
            {
                return new TownMotorwayPlace(part, 0f, 0f, TownMotorwayLane.Ramp, Vector2.Dot(heading, way), RampLimit, t);
            }
        }

        var (s, d) = FrameOf(point);
        var side = MathF.Abs(d);
        var extra = d > 0f && HasExtraLane(s);
        if (side > (extra ? ExtraLane + LaneWidth / 2f + 0.5f : Outer + 0.4f))
        {
            return null;
        }

        var lane = side < Median ? TownMotorwayLane.Median
            : d < 0f ? TownMotorwayLane.Inner
            : side < Median + LaneWidth ? TownMotorwayLane.Left
            : side < Edge ? TownMotorwayLane.Right
            : extra ? TownMotorwayLane.Extra
            : TownMotorwayLane.Shoulder;
        var along = Vector2.Dot(heading, PointAt(s, 0f).Heading) * (d < 0f ? -1f : 1f);
        return new TownMotorwayPlace(TownMotorwayPart.Ring, s, d, lane, along, Limit);
    }

    /// <summary>True when a place is on the asphalt of the ring, its extra lanes or its ramps.</summary>
    public bool IsOnRoad(Vector2 point)
    {
        foreach (var ramp in (ReadOnlySpan<IReadOnlyList<Vector2>>)[ExitRamp, EntryRamp])
        {
            if (OnRamp(ramp, point).Off < 3f)
            {
                return true;
            }
        }

        var (s, d) = FrameOf(point);
        var side = MathF.Abs(d);
        return side < Edge + Shoulder || (d > 0f && HasExtraLane(s) && side < ExtraLane + LaneWidth / 2f);
    }

    /// <summary>
    /// True when a place hits a guard rail: the one of the median, or the outer ones (open where the ramps leave and
    /// join the ring).
    /// </summary>
    public bool HitsRail(Vector2 point, float radius)
    {
        var (s, d) = FrameOf(point);
        if (MathF.Abs(d) > Outer + 30f)
        {
            return false;
        }

        if (MathF.Abs(d) < 0.25f + radius)
        {
            return true;
        }

        var open = d > 0f && RailOpen(s);
        return !open && MathF.Abs(d) > Outer - radius && MathF.Abs(d) < Outer + 0.4f + radius;
    }

    private (Vector2 Point, Vector2 Heading) Base(float s)
    {
        s = Wrap(s);
        var arc = MathF.PI * Radius;
        if (s < Straight)
        {
            return (new Vector2(west, north + s), Vector2.UnitY);
        }

        if (s < Straight + arc)
        {
            var angle = MathF.PI - (s - Straight) / Radius;
            return (new Vector2(middle + Radius * MathF.Cos(angle), south + Radius * MathF.Sin(angle)), new Vector2(MathF.Sin(angle), -MathF.Cos(angle)));
        }

        if (s < 2f * Straight + arc)
        {
            return (new Vector2(middle + Radius, south - (s - Straight - arc)), -Vector2.UnitY);
        }

        var back = -(s - 2f * Straight - arc) / Radius;
        return (new Vector2(middle + Radius * MathF.Cos(back), north + Radius * MathF.Sin(back)), new Vector2(MathF.Sin(back), -MathF.Cos(back)));
    }

    // A ramp: a cubic curve from p0 heading h0 to p1 heading h1, as 81 points.
    private static Vector2[] Bezier(Vector2 p0, Vector2 h0, Vector2 p1, Vector2 h1)
    {
        var k = Vector2.Distance(p0, p1) * 0.45f;
        Vector2[] c = [p0, p0 + h0 * k, p1 - h1 * k, p1];
        var points = new Vector2[81];
        for (var i = 0; i <= 80; i++)
        {
            var t = i / 80f;
            var u = 1f - t;
            points[i] = u * u * u * c[0] + 3f * u * u * t * c[1] + 3f * u * t * t * c[2] + t * t * t * c[3];
        }

        return points;
    }

    // The nearest point of a ramp: the part of it behind, the distance from its middle, its heading there.
    private static (float T, float Off, Vector2 Way) OnRamp(IReadOnlyList<Vector2> ramp, Vector2 point)
    {
        var best = 0;
        var nearest = float.MaxValue;
        for (var i = 0; i < ramp.Count; i++)
        {
            var distance = Vector2.DistanceSquared(ramp[i], point);
            if (distance < nearest)
            {
                nearest = distance;
                best = i;
            }
        }

        var next = ramp[Math.Min(best + 1, ramp.Count - 1)] - ramp[Math.Max(0, best - 1)];
        return (best / (float)(ramp.Count - 1), TownWorld.SegmentToPoint(ramp[Math.Max(0, best - 1)], ramp[Math.Min(best + 1, ramp.Count - 1)], point),
            next.LengthSquared() > 0f ? Vector2.Normalize(next) : Vector2.UnitX);
    }
}

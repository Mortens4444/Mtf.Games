using System.Numerics;

namespace Mtf.Games.Town;

/// <summary>
/// The ground of the scenery: what the views paint on it (the pavements, the kerbs, the streets and their crossroads,
/// the car park, the bus bays, the roundabout, the motorway with its ramps, and all the paint on them), laid out once
/// as triangles.
/// </summary>
public sealed partial class TownScenery
{
    private const float MotorwayStep = 10f;

    // The triangles of one kind of ground.
    private sealed class Mesh
    {
        private readonly List<Vector2> points = [];
        private readonly List<int> triangles = [];

        public TownSurface Surface(TownSurfaceKind kind) => new(kind, points, triangles);

        private int Add(Vector2 point)
        {
            points.Add(point);
            return points.Count - 1;
        }

        // A triangle of three points of the mesh, turned to face up; one without an area is left out.
        private void Triangle(int a, int b, int c)
        {
            var turn = (points[b].X - points[a].X) * (points[c].Y - points[a].Y) - (points[b].Y - points[a].Y) * (points[c].X - points[a].X);
            if (MathF.Abs(turn) < 1e-5f)
            {
                return;
            }

            triangles.Add(a);
            triangles.Add(turn > 0f ? c : b);
            triangles.Add(turn > 0f ? b : c);
        }

        /// <summary>A polygon whose every corner turns the same way: a fan of triangles from its first corner.</summary>
        public void Convex(params ReadOnlySpan<Vector2> corners)
        {
            var first = points.Count;
            foreach (var corner in corners)
            {
                points.Add(corner);
            }

            for (var k = 1; k + 1 < corners.Length; k++)
            {
                Triangle(first, first + k, first + k + 1);
            }
        }

        /// <summary>The corners round a middle point, in the order of their angles: a fan of triangles from the middle.</summary>
        public void Star(Vector2 middle, IReadOnlyList<Vector2> round)
        {
            var hub = Add(middle);
            var first = points.Count;
            points.AddRange(round);
            for (var k = 0; k < round.Count; k++)
            {
                Triangle(hub, first + k, first + (k + 1) % round.Count);
            }
        }

        public void Disc(Vector2 middle, float radius) => Star(middle, Circle(middle, radius));

        /// <summary>The ring between two circles.</summary>
        public void Ring(Vector2 middle, float inner, float outer)
        {
            var inside = Circle(middle, inner, CornersOf(outer));
            var outside = Circle(middle, outer);
            Ribbon(inside, outside, true);
        }

        public void Box(float left, float top, float right, float bottom) =>
            Convex(new Vector2(left, top), new Vector2(right, top), new Vector2(right, bottom), new Vector2(left, bottom));

        /// <summary>A line so wide; one without a length is left out.</summary>
        public void Line(Vector2 a, Vector2 b, float width)
        {
            var along = b - a;
            if (along.LengthSquared() < 1e-6f)
            {
                return;
            }

            var side = TownMap.RightOf(Vector2.Normalize(along)) * (width / 2f);
            Convex(a - side, b - side, b + side, a + side);
        }

        /// <summary>The strip between two lines of as many points, closed round when it is a ring.</summary>
        public void Ribbon(Vector2[] left, Vector2[] right, bool closed = false)
        {
            var first = points.Count;
            for (var k = 0; k < left.Length; k++)
            {
                points.Add(left[k]);
                points.Add(right[k]);
            }

            for (var k = closed ? 0 : 1; k < left.Length; k++)
            {
                var before = first + 2 * ((k + left.Length - 1) % left.Length);
                var here = first + 2 * k;
                Triangle(before, here, here + 1);
                Triangle(before, here + 1, before + 1);
            }
        }

        private static int CornersOf(float radius) => Math.Clamp((int)(radius * 3f), 12, 48);

        private static Vector2[] Circle(Vector2 middle, float radius, int corners = 0)
        {
            var round = new Vector2[corners > 0 ? corners : CornersOf(radius)];
            for (var k = 0; k < round.Length; k++)
            {
                var angle = k * MathF.Tau / round.Length;
                round[k] = middle + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * radius;
            }

            return round;
        }
    }

    private static List<TownSurface> GroundOf(TownMap town, TownCrossing? zebra)
    {
        var pavement = new Mesh();
        var kerb = new Mesh();
        var road = new Mesh();
        var median = new Mesh();
        var marking = new Mesh();
        var island = new Mesh();
        var half = TownMap.Road / 2f;
        var outer = half + TownMap.Pavement;
        var edge = half + 0.3f;
        var park = TownMap.CarPark;
        var ring = town.Ring.Position;

        // The streets of the town with their pavements and kerbs; a road outside it has neither.
        foreach (var street in town.Streets)
        {
            if (!street.Highway)
            {
                Strip(pavement, street, outer);
                Strip(kerb, street, edge);
            }

            Strip(road, street, half);
            Markings(marking, street);
            if (street.Stop != 0)
            {
                BusBay(street, kerb, road, marking);
            }
        }

        foreach (var junction in town.Junctions)
        {
            if (!junction.Highway)
            {
                Area(pavement, town, junction, outer);
                Area(kerb, town, junction, edge);
            }

            Area(road, town, junction, half);
            StopLines(marking, junction);
        }

        // The car park with the lines of its bays.
        pavement.Box(park.Left - 2f, park.Top - 2f, park.Right + 2f, park.Bottom + 2f);
        road.Box(park.Left, park.Top, park.Right, park.Bottom);
        for (var x = park.Left + 1f; x < park.Right - 1f; x += 3f)
        {
            marking.Line(new Vector2(x, park.Top + 1f), new Vector2(x, park.Top + 6f), 0.15f);
            marking.Line(new Vector2(x, park.Bottom - 6f), new Vector2(x, park.Bottom - 1f), 0.15f);
        }

        // The roundabout: its lane round the island, a white line round the island's edge.
        pavement.Disc(ring, TownMap.Entry + TownMap.Pavement - 2f);
        kerb.Disc(ring, TownMap.Entry - 1.7f);
        road.Disc(ring, TownMap.Entry - 2f);
        marking.Ring(ring, TownMap.Island, TownMap.Island + 0.6f);
        island.Disc(ring, TownMap.Island);
        if (zebra is not null)
        {
            for (var u = -half + 0.5f; u < half; u += 1f)
            {
                var at = zebra.Position + zebra.Across * u;
                marking.Line(at - zebra.Along * 1.6f, at + zebra.Along * 1.6f, 0.5f);
            }
        }

        Motorway(town.Motorway, road, median, marking);
        var (tramBed, ballast, rail) = (new Mesh(), new Mesh(), new Mesh());
        RailGround(town, tramBed, ballast, rail, marking);
        return
        [
            pavement.Surface(TownSurfaceKind.Pavement), kerb.Surface(TownSurfaceKind.Kerb), road.Surface(TownSurfaceKind.Road),
            median.Surface(TownSurfaceKind.Median), marking.Surface(TownSurfaceKind.Marking), island.Surface(TownSurfaceKind.Island),
            tramBed.Surface(TownSurfaceKind.TramBed), ballast.Surface(TownSurfaceKind.Ballast), rail.Surface(TownSurfaceKind.Rail)
        ];
    }

    // The rail lines: their beds, the rails of their tracks (and the crossovers of the tram line), the stop lines
    // before the crossings.
    private static void RailGround(TownMap town, Mesh tramBed, Mesh ballast, Mesh rail, Mesh marking)
    {
        foreach (var line in town.RailLines)
        {
            var bed = line.Kind == TownRailKind.Tram ? tramBed : ballast;
            var hw = line.HalfWidth;
            bed.Convex(line.PointAt(0f, -hw), line.PointAt(line.Length, -hw), line.PointAt(line.Length, hw), line.PointAt(0f, hw));
            foreach (var track in line.Tracks)
            {
                foreach (var side in (ReadOnlySpan<float>)[-TownRailLine.Gauge / 2f, TownRailLine.Gauge / 2f])
                {
                    rail.Line(line.PointAt(0f, track + side), line.PointAt(line.Length, track + side), 0.1f);
                }
            }

            if (line.Kind == TownRailKind.Tram)
            {
                foreach (var way in (ReadOnlySpan<int>)[1, -1])
                {
                    var (from, to) = TownRailTraffic.Crossover(line, TownRailTraffic.TramLength, way);
                    for (var k = 0; k < 12; k++)
                    {
                        float Across(float u) => way * TownRailLine.TrackSpread * (-1f + 2f * u * u * (3f - 2f * u));
                        var (u0, u1) = (k / 12f, (k + 1) / 12f);
                        var (a, b) = way > 0 ? (u0, u1) : (1f - u0, 1f - u1);
                        foreach (var side in (ReadOnlySpan<float>)[-TownRailLine.Gauge / 2f, TownRailLine.Gauge / 2f])
                        {
                            rail.Line(line.PointAt(from + (to - from) * u0, Across(a) + side), line.PointAt(from + (to - from) * u1, Across(b) + side), 0.1f);
                        }
                    }
                }
            }

            foreach (var crossing in line.Crossings)
            {
                foreach (var (way, _, _, _) in crossing.Approaches())
                {
                    var at = crossing.Point - way * crossing.StopLine;
                    var right = TownMap.RightOf(way);
                    if (line.Kind == TownRailKind.Train)
                    {
                        marking.Line(at + right * 0.1f, at + right * (TownMap.Road / 2f - 0.2f), 0.4f);
                    }
                    else
                    {
                        for (var dash = 0.1f; dash < TownMap.Road / 2f - 0.3f; dash += 1f)
                        {
                            marking.Line(at + right * dash, at + right * (dash + 0.5f), 0.3f);
                        }
                    }
                }
            }
        }
    }

    // The middle line of a street without points that lie on one another.
    private static List<Vector2> LineOf(TownStreet street)
    {
        var line = new List<Vector2>();
        foreach (var point in street.Points)
        {
            if (line.Count == 0 || Vector2.DistanceSquared(line[^1], point) > 1e-6f)
            {
                line.Add(point);
            }
        }

        return line;
    }

    // A line beside the middle line of a street, so far to its right: at a bend between the ways of its two pieces.
    private static Vector2[] Beside(List<Vector2> line, float aside)
    {
        var beside = new Vector2[line.Count];
        for (var k = 0; k < line.Count; k++)
        {
            var before = k > 0 ? Vector2.Normalize(line[k] - line[k - 1]) : Vector2.Normalize(line[1] - line[0]);
            var after = k + 1 < line.Count ? Vector2.Normalize(line[k + 1] - line[k]) : before;
            var way = before + after;
            beside[k] = line[k] + TownMap.RightOf(way.LengthSquared() > 1e-6f ? Vector2.Normalize(way) : before) * aside;
        }

        return beside;
    }

    // A street so wide to both sides of its middle line, from the middle of one crossroads to the middle of the other.
    private static void Strip(Mesh mesh, TownStreet street, float half)
    {
        var line = LineOf(street);
        if (line.Count > 1)
        {
            mesh.Ribbon(Beside(line, -half), Beside(line, half));
        }
    }

    // The paved area of a crossroads, its road half that wide: a turning circle at a dead end, a square on the grid,
    // else the mouths of its arms joined round it.
    private static void Area(Mesh mesh, TownMap town, TownJunction junction, float half)
    {
        if (junction.DeadEnd)
        {
            mesh.Disc(junction.Position, TownMap.TurnRadius + half - TownMap.Road / 2f);
            return;
        }

        if (town.Layout == TownLayout.Grid || junction.ArmCount < 2)
        {
            mesh.Box(junction.X - half, junction.Z - half, junction.X + half, junction.Z + half);
            return;
        }

        mesh.Star(junction.Position, TownView.MouthsOf(junction, half));
        mesh.Disc(junction.Position, half);
    }

    // The paint of a street between its stop lines: the arrows of a one-way street; else the edge lines of a road
    // outside the town, and the solid line where overtaking is forbidden or the dashed one.
    private static void Markings(Mesh marking, TownStreet street)
    {
        var start = street.From.StopOf(street.Arm) + 0.5f;
        var end = street.Length - street.To.StopOf(street.ToArm) - 0.5f;
        if (street.OneWay != 0)
        {
            for (var d = start + 15f; d < end - 10f; d += 25f)
            {
                var pose = street.PoseAt(d);
                var at = pose.Position;
                var way = street.OneWay == 1 ? pose.Heading : -pose.Heading;
                marking.Line(at - way * 2f, at + way * 1.2f, 0.3f);
                marking.Convex(at + way * 2.2f, at + way * 1.1f + TownMap.RightOf(way) * 0.7f, at + way * 1.1f - TownMap.RightOf(way) * 0.7f);
            }

            return;
        }

        var line = LineOf(street);
        if (street.Highway && line.Count > 1)
        {
            foreach (var aside in (ReadOnlySpan<float>)[TownMap.Road / 2f - 0.35f, -(TownMap.Road / 2f - 0.35f)])
            {
                marking.Ribbon(Beside(line, aside - 0.075f), Beside(line, aside + 0.075f));
            }
        }

        if (street.NoOvertaking)
        {
            // Along the pieces of the street between its stop lines (its first and last points are the crossroads).
            var between = line.Count > 3 ? line.GetRange(1, line.Count - 2) : line;
            if (between.Count > 1)
            {
                marking.Ribbon(Beside(between, -0.1f), Beside(between, 0.1f));
            }

            return;
        }

        for (var d = start; d < end; d += 6f)
        {
            marking.Line(street.PoseAt(d).Position, street.PoseAt(MathF.Min(end, d + 3f)).Position, 0.16f);
        }
    }

    // The line across the lane of every arm that has to stop or to give way: a row of teeth for a give way sign.
    private static void StopLines(Mesh marking, TownJunction junction)
    {
        foreach (var arm in junction.Arms)
        {
            var control = junction.ControlOf(arm);
            if (!junction.Lights && control is TownControl.None or TownControl.Main)
            {
                continue;
            }

            var inbound = junction.Inbound(arm);
            var right = TownMap.RightOf(inbound);
            var line = junction.Position - inbound * (junction.StopOf(arm) + 0.3f);
            if (control == TownControl.Yield && !junction.Lights)
            {
                for (var u = 0.3f; u < TownMap.Road / 2f - 0.3f; u += 1.2f)
                {
                    marking.Line(line + right * u, line + right * (u + 0.6f), 0.35f);
                }
            }
            else
            {
                marking.Line(line + right * 0.2f, line + right * (TownMap.Road / 2f - 0.3f), 0.5f);
            }
        }
    }

    // A bus stop: its bay paved beside the road with a kerb round it, a dashed line between the bay and the lane.
    private static void BusBay(TownStreet street, Mesh kerb, Mesh road, Mesh marking)
    {
        var bay = TownMap.BayOf(street);
        var along = bay.Heading;
        var outward = TownMap.RightOf(along);
        var middle = street.Middle;
        Vector2 At(float a, float across) => middle + along * a + outward * across;
        var inner = TownMap.Road / 2f - 0.1f;
        var outer = TownMap.BayOffset + 1.75f;
        kerb.Convex(At(-TownMap.BayHalf - 4f, inner), At(TownMap.BayHalf + 4f, inner), At(TownMap.BayHalf, outer + 0.3f), At(-TownMap.BayHalf, outer + 0.3f));
        road.Convex(At(-TownMap.BayHalf - 3.5f, inner), At(TownMap.BayHalf + 3.5f, inner), At(TownMap.BayHalf - 0.3f, outer), At(-TownMap.BayHalf + 0.3f, outer));
        for (var d = -TownMap.BayHalf + 2f; d < TownMap.BayHalf - 1f; d += 2f)
        {
            marking.Line(At(d, inner + 0.1f), At(d + 1f, inner + 0.1f), 0.15f);
        }
    }

    // The motorway: its two carriageways with the lanes to and from the ramps, the median, the edge lines and the
    // dashed lines between the lanes; the ramps with their edge lines.
    private static void Motorway(TownMotorway motorway, Mesh road, Mesh median, Mesh marking)
    {
        var width = TownMotorway.Edge + TownMotorway.Shoulder;
        Vector2 At(float along, float across) => motorway.PointAt(along, across).Position;
        for (var s = 0f; s < motorway.Total; s += MotorwayStep)
        {
            var next = MathF.Min(s + MotorwayStep, motorway.Total);
            var extra = motorway.HasExtraLane(s + MotorwayStep / 2f);
            road.Convex(At(s, -width), At(next, -width), At(next, width), At(s, width));
            if (extra)
            {
                var lane = TownMotorway.ExtraLane + TownMotorway.LaneWidth / 2f;
                road.Convex(At(s, width - 0.5f), At(next, width - 0.5f), At(next, lane), At(s, lane));
            }

            median.Convex(At(s, -TownMotorway.Median + 0.4f), At(next, -TownMotorway.Median + 0.4f), At(next, TownMotorway.Median - 0.4f), At(s, TownMotorway.Median - 0.4f));
            foreach (var way in (ReadOnlySpan<float>)[-1f, 1f])
            {
                marking.Line(At(s, way * (TownMotorway.Median + 0.15f)), At(next, way * (TownMotorway.Median + 0.15f)), 0.15f);
                if (way > 0f && extra)
                {
                    // Beside a lane to or from a ramp the edge line is a broad one of short dashes, and the lane has
                    // its own edge line.
                    for (var dash = MathF.Ceiling(s / TownMotorway.ExtraDashes) * TownMotorway.ExtraDashes; dash < s + MotorwayStep; dash += TownMotorway.ExtraDashes)
                    {
                        marking.Line(At(dash, TownMotorway.Edge), At(dash + TownMotorway.ExtraDashes / 2f, TownMotorway.Edge), 0.3f);
                    }

                    marking.Line(At(s, TownMotorway.ExtraEdge), At(next, TownMotorway.ExtraEdge), 0.15f);
                }
                else
                {
                    marking.Line(At(s, way * TownMotorway.Edge), At(next, way * TownMotorway.Edge), 0.15f);
                }

                // Between the lanes: 6 m of paint, 9 m of gap.
                var line = way * (TownMotorway.Median + TownMotorway.LaneWidth);
                for (var dash = MathF.Ceiling(s / 15f) * 15f; dash < s + MotorwayStep; dash += 15f)
                {
                    marking.Line(At(dash, line), At(dash + 6f, line), 0.15f);
                }
            }
        }

        foreach (var ramp in (ReadOnlySpan<IReadOnlyList<Vector2>>)[motorway.ExitRamp, motorway.EntryRamp])
        {
            var line = new List<Vector2>();
            foreach (var point in ramp)
            {
                if (line.Count == 0 || Vector2.DistanceSquared(line[^1], point) > 1e-6f)
                {
                    line.Add(point);
                }
            }

            if (line.Count < 2)
            {
                continue;
            }

            road.Ribbon(Beside(line, -2.6f), Beside(line, 2.6f));
            foreach (var aside in (ReadOnlySpan<float>)[-2.3f, 2.3f])
            {
                marking.Ribbon(Beside(line, aside - 0.075f), Beside(line, aside + 0.075f));
            }
        }
    }
}

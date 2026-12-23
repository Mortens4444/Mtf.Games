using System.Numerics;

namespace Mtf.Games.Town;

/// <summary>What runs on a rail line.</summary>
public enum TownRailKind
{
    /// <summary>Trams on two tracks through the town, both ways, crossing the streets between the crossroads.</summary>
    Tram,

    /// <summary>Trains on one track across the country road, with level crossings with lights and half barriers.</summary>
    Train
}

/// <summary>
/// A rail line of the town: a straight bed from <see cref="From"/> to <see cref="To"/> with its tracks (two for the
/// trams, one for the trains) and its crossings with the roads. The places on it are told along it (metres from
/// <see cref="From"/>) and across it (metres from its middle, + to the right of <see cref="Direction"/>).
/// </summary>
public sealed class TownRailLine
{
    /// <summary>The middles of a tram line's two tracks from the line's middle.</summary>
    public const float TrackSpread = 1.6f;

    /// <summary>The distance between the two rails of a track.</summary>
    public const float Gauge = 1.435f;

    private readonly List<TownRailCrossing> crossings = [];

    internal TownRailLine(TownRailKind kind, Vector2 from, Vector2 to)
    {
        Kind = kind;
        From = from;
        To = to;
        Length = Vector2.Distance(from, to);
        Direction = Vector2.Normalize(to - from);
        Across = TownMap.RightOf(Direction);
    }

    public TownRailKind Kind { get; }

    public Vector2 From { get; }

    public Vector2 To { get; }

    public float Length { get; }

    /// <summary>The way from <see cref="From"/> to <see cref="To"/> (a unit vector).</summary>
    public Vector2 Direction { get; }

    /// <summary>The right of <see cref="Direction"/>.</summary>
    public Vector2 Across { get; }

    /// <summary>The middles of the tracks across the line: the right one is driven along <see cref="Direction"/>.</summary>
    public IReadOnlyList<float> Tracks => Kind == TownRailKind.Tram ? [-TrackSpread, TrackSpread] : [0f];

    /// <summary>The half width of the bed of the tracks.</summary>
    public float HalfWidth => Kind == TownRailKind.Tram ? 3.4f : 2.2f;

    /// <summary>Where the line crosses the roads, along it.</summary>
    public IReadOnlyList<TownRailCrossing> Crossings => crossings;

    /// <summary>The point so far along the line and so far across it.</summary>
    public Vector2 PointAt(float along, float across) => From + Direction * along + Across * across;

    /// <summary>A place in the frame of the line: along it and across it.</summary>
    public (float Along, float Across) FrameOf(Vector2 point)
    {
        var relative = point - From;
        return (Vector2.Dot(relative, Direction), Vector2.Dot(relative, Across));
    }

    /// <summary>True when a point lies on the bed of the line (grown by a margin).</summary>
    public bool OnBed(Vector2 point, float margin = 0f)
    {
        var (along, across) = FrameOf(point);
        return along > -margin && along < Length + margin && MathF.Abs(across) < HalfWidth + margin;
    }

    internal void Add(TownRailCrossing crossing) => crossings.Add(crossing);

    // The crossings of the line with the streets' middle lines: the point, the place along the line and along the
    // street, and the street's way there.
    internal static List<(TownStreet Street, Vector2 Point, float Along, float StreetAlong, Vector2 Way)> Cuts(TownRailLine line, IEnumerable<TownStreet> streets)
    {
        var cuts = new List<(TownStreet, Vector2, float, float, Vector2)>();
        foreach (var street in streets)
        {
            var points = street.Points;
            var walked = 0f;
            for (var k = 1; k < points.Count; k++)
            {
                var a = points[k - 1];
                var b = points[k];
                var piece = Vector2.Distance(a, b);
                if (Intersect(line.From, line.To, a, b) is { } t)
                {
                    var point = Vector2.Lerp(a, b, t);
                    var way = piece > 0f ? (b - a) / piece : Vector2.UnitX;
                    cuts.Add((street, point, line.FrameOf(point).Along, walked + piece * t, way));
                }

                walked += piece;
            }
        }

        return cuts;
    }

    // Where segment c-d crosses segment a-b: the part of c-d behind the point, or null.
    private static float? Intersect(Vector2 a, Vector2 b, Vector2 c, Vector2 d)
    {
        var r = b - a;
        var s = d - c;
        var cross = r.X * s.Y - r.Y * s.X;
        if (MathF.Abs(cross) < 1e-6f)
        {
            return null;
        }

        var q = c - a;
        var t = (q.X * s.Y - q.Y * s.X) / cross;
        var u = (q.X * r.Y - q.Y * r.X) / cross;
        return t is >= 0f and <= 1f && u is >= 0f and < 1f ? u : null;
    }
}

/// <summary>
/// A crossing of a rail line with a street: its middle, its place along the line and along the street (metres from
/// the street's <see cref="TownStreet.From"/>), and the street's way there (from its From to its To). A train's
/// crossing has lights and half barriers; a tram's has warning signs, and the tram has the right of way.
/// </summary>
public sealed record TownRailCrossing(TownRailLine Line, TownStreet Street, Vector2 Point, float Along, float StreetAlong, Vector2 Road)
{
    /// <summary>The number of the crossing among all the crossings of the town (<see cref="TownMap.RailCrossings"/>).</summary>
    public int Number { get; init; }

    /// <summary>The half length of the crossing along the road: the bed, longer when the road crosses it askew.</summary>
    public float Half => Line.HalfWidth / MathF.Max(0.3f, MathF.Abs(Road.X * Line.Direction.Y - Road.Y * Line.Direction.X));

    /// <summary>The metres before the crossing's middle where the drivers stop: its stop line.</summary>
    public float StopLine => Half + (Line.Kind == TownRailKind.Train ? 4f : 1.5f);

    /// <summary>
    /// How far a driver at a place, heading so, is from the stop line before the crossing along the road (negative
    /// past it), or null when the crossing is not ahead on the driver's way (beside it, behind it, crossed already).
    /// </summary>
    public float? ToStopLine(Vector2 position, Vector2 heading)
    {
        var relative = Point - position;
        var way = Vector2.Dot(heading, Road) >= 0f ? Road : -Road;
        if (Vector2.Dot(heading, way) < 0.5f)
        {
            return null;
        }

        var ahead = Vector2.Dot(relative, way);
        var aside = MathF.Abs(relative.X * way.Y - relative.Y * way.X);
        if (aside > TownMap.Road / 2f + 1f || ahead < -Half)
        {
            return null;
        }

        return ahead - StopLine;
    }

    /// <summary>The length of a half barrier: from beyond the right edge of the road to just past its middle.</summary>
    public const float ArmLength = TownMap.Road / 2f + 0.4f;

    /// <summary>
    /// The two ways onto the crossing (the road's way toward it, along the street and against it), each with the post on
    /// its right before the crossing (the St Andrew's cross and, at a level crossing, the lamps), the pivot of its half
    /// barrier and the way the barrier lies when it is down (across the right half of the road).
    /// </summary>
    public IEnumerable<(Vector2 Way, Vector2 Post, Vector2 Pivot, Vector2 Arm)> Approaches()
    {
        foreach (var way in new[] { Road, -Road })
        {
            var right = TownMap.RightOf(way);
            yield return (way, Point - way * (Half + 2.2f) + right * (TownMap.Road / 2f + 1.3f), Point - way * (Half + 1.6f) + right * (TownMap.Road / 2f + 0.6f), -right);
        }
    }

    /// <summary>True when a point is on the crossing: on the bed of the line and on the road.</summary>
    public bool Holds(Vector2 point, float margin = 0f)
    {
        var (along, across) = Line.FrameOf(point);
        return MathF.Abs(across) < Line.HalfWidth + margin && MathF.Abs(along - Along) < TownMap.Road / 2f / MathF.Max(0.3f, MathF.Abs(Vector2.Dot(Road, Line.Across))) + 1f;
    }
}

/// <summary>Laying the rail lines of a town.</summary>
internal static class TownRailway
{
    // The tram line runs on beyond the town's edges to its termini.
    private const float Beyond = 80f;

    // A crossing keeps this far from the crossroads; the line this far from any crossroads.
    private const float FromJunction = 24f;
    private const float JunctionClear = 22f;

    /// <summary>
    /// The tram line across the town, west to east between two rows of crossroads (not the first, with the market and
    /// the start), crossing the streets between their crossroads, square enough, away from the school, the bus stops and
    /// every crossroads; null when no row has room for it. The candidates are tried in an order drawn from the seed.
    /// </summary>
    public static TownRailLine? Tram(TownMap town, TownRandom random)
    {
        var candidates = new List<float>();
        for (var row = 1; row < town.Span - 1; row++)
        {
            if (town.JunctionAt(0, row) is { } a && town.JunctionAt(0, row + 1) is { } b)
            {
                var middle = (a.Z + b.Z) / 2f;
                foreach (var shift in (ReadOnlySpan<float>)[0f, -9f, 9f, -18f, 18f])
                {
                    candidates.Add(middle + shift);
                }
            }
        }

        var order = candidates.Select(z => (Z: z, Key: random.Next())).OrderBy(item => item.Key).Select(item => item.Z).ToList();
        var streets = town.Streets.Where(street => street != town.Hill && !street.Highway).ToList();
        foreach (var z in order)
        {
            var line = new TownRailLine(TownRailKind.Tram, new Vector2(-Beyond, z), new Vector2(town.Size + Beyond, z));
            if (Fits(town, line, streets) is { } cuts)
            {
                AddCrossings(town, line, cuts);
                return line;
            }
        }

        return null;
    }

    /// <summary>The railway: north to south across the country road's loop, between its third and fourth crossroads.</summary>
    public static TownRailLine Train(TownMap town)
    {
        var x = town.Size + 3.5f * TownMap.Block;
        var extent = town.Extent;
        var line = new TownRailLine(TownRailKind.Train, new Vector2(x, extent.Top + 1f), new Vector2(x, extent.Bottom - 1f));
        AddCrossings(town, line, TownRailLine.Cuts(line, town.Streets.Where(street => street != town.Hill)));
        return line;
    }

    private static void AddCrossings(TownMap town, TownRailLine line, IEnumerable<(TownStreet Street, Vector2 Point, float Along, float StreetAlong, Vector2 Way)> cuts)
    {
        foreach (var cut in cuts.OrderBy(cut => cut.Along))
        {
            line.Add(new TownRailCrossing(line, cut.Street, cut.Point, cut.Along, cut.StreetAlong, cut.Way) { Number = town.RailCrossingCount++ });
        }
    }

    // The crossings of a candidate line, or null when it does not fit the town: a crossing near a crossroads, askew, on
    // the school's street or a street with a bus stop, a street crossed twice, or a street or a crossroads too near the
    // line away from its crossings.
    private static List<(TownStreet Street, Vector2 Point, float Along, float StreetAlong, Vector2 Way)>? Fits(TownMap town, TownRailLine line, List<TownStreet> streets)
    {
        var cuts = TownRailLine.Cuts(line, streets);
        if (cuts.Count < 3 || cuts.GroupBy(cut => cut.Street).Any(group => group.Count() > 1))
        {
            return null;
        }

        foreach (var cut in cuts)
        {
            var street = cut.Street;
            if (street.School || street.Stop != 0 || cut.StreetAlong < FromJunction || cut.StreetAlong > street.Length - FromJunction ||
                MathF.Abs(Vector2.Dot(cut.Way, line.Direction)) > 0.6f)
            {
                return null;
            }
        }

        if (town.Junctions.Any(junction => !junction.Highway && Near(line, junction.Position, JunctionClear + (junction.DeadEnd ? TownMap.TurnRadius : 0f))))
        {
            return null;
        }

        if (TownMap.CarPark.IntersectsWith(new System.Drawing.RectangleF(line.From.X, line.From.Y - line.HalfWidth - 4f, line.Length, 2f * line.HalfWidth + 8f)))
        {
            return null;
        }

        // Away from its crossings no street comes near the line.
        var room = line.HalfWidth + TownMap.Road / 2f + TownMap.Pavement;
        foreach (var street in streets)
        {
            var crossing = cuts.Where(cut => cut.Street == street).Select(cut => (Vector2?)cut.Point).FirstOrDefault();
            foreach (var point in Along(street))
            {
                if (Near(line, point, room) && (crossing is not { } at || Vector2.Distance(at, point) > room * 1.8f))
                {
                    return null;
                }
            }
        }

        return cuts;
    }

    // Points along a street's middle line, a few metres apart.
    private static IEnumerable<Vector2> Along(TownStreet street)
    {
        for (var d = 0f; d <= street.Length; d += 3f)
        {
            yield return street.PoseAt(d).Position;
        }
    }

    private static bool Near(TownRailLine line, Vector2 point, float distance)
    {
        var (along, across) = line.FrameOf(point);
        return along > -distance && along < line.Length + distance && MathF.Abs(across) < distance;
    }
}

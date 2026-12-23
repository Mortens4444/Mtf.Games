using System.Drawing;
using System.Numerics;

namespace Mtf.Games.Town;

/// <summary>
/// A house or another building of the town, seen from above: its footprint (<see cref="Width"/> along
/// <see cref="Facing"/>, <see cref="Depth"/> across it), its height and its colours.
/// </summary>
public sealed record TownBuilding(string Key, float X, float Z, float Width, float Depth, float Height, Color Wall, Color Roof)
{
    /// <summary>A flat roof instead of the houses' pyramid one.</summary>
    public bool FlatRoof { get; init; }

    /// <summary>The way its width runs (a unit vector): east for the buildings of the grid.</summary>
    public Vector2 Facing { get; init; } = Vector2.UnitX;

    /// <summary>The point of the middle line of its street in front of it, or null when it stands by no street.</summary>
    public Vector2? Front { get; init; }

    public Vector2 Middle => new(X, Z);

    /// <summary>The half of its diagonal: no point of it is farther from its middle.</summary>
    public float Radius => MathF.Sqrt(Width * Width + Depth * Depth) / 2f;

    /// <summary>The corners of the footprint, grown by a margin, round it.</summary>
    public Vector2[] Corners(float margin = 0f)
    {
        var along = Facing * (Width / 2f + margin);
        var across = TownMap.RightOf(Facing) * (Depth / 2f + margin);
        return [Middle - along - across, Middle + along - across, Middle + along + across, Middle - along + across];
    }

    /// <summary>A point of the building's own frame (along its width, across it) in the town.</summary>
    public Vector2 At(float along, float across) => Middle + Facing * along + TownMap.RightOf(Facing) * across;

    /// <summary>Whether its footprint and another's, both grown by a margin, overlap: no axis of either separates them.</summary>
    public bool Overlaps(TownBuilding other, float room = 0f)
    {
        ArgumentNullException.ThrowIfNull(other);
        if (Vector2.Distance(Middle, other.Middle) > Radius + other.Radius + 2f * room)
        {
            return false;
        }

        var first = Corners(room);
        var second = other.Corners(room);
        foreach (var axis in (ReadOnlySpan<Vector2>)[Facing, TownMap.RightOf(Facing), other.Facing, TownMap.RightOf(other.Facing)])
        {
            var (min1, max1) = Project(first, axis);
            var (min2, max2) = Project(second, axis);
            if (max1 < min2 || max2 < min1)
            {
                return false;
            }
        }

        return true;
    }

    private static (float Min, float Max) Project(Vector2[] corners, Vector2 axis)
    {
        var min = float.MaxValue;
        var max = float.MinValue;
        foreach (var corner in corners)
        {
            var value = Vector2.Dot(corner, axis);
            min = MathF.Min(min, value);
            max = MathF.Max(max, value);
        }

        return (min, max);
    }

    /// <summary>The distance from a point to the footprint, 0 inside it.</summary>
    public float DistanceTo(Vector2 point)
    {
        var relative = point - Middle;
        return new Vector2(
            MathF.Max(0f, MathF.Abs(Vector2.Dot(relative, Facing)) - Width / 2f),
            MathF.Max(0f, MathF.Abs(Vector2.Dot(relative, TownMap.RightOf(Facing))) - Depth / 2f)).Length();
    }
}

/// <summary>A lot with a house (or none) and a tree: four in every block of the grid, along the streets otherwise.</summary>
public sealed record TownLot(string Key, int Column, int Row, float X, float Z, TownBuilding? House, Vector2 Tree)
{
    /// <summary>The point of the middle line of the lot's street in front of it.</summary>
    public Vector2 Front { get; init; }

    /// <summary>The street the lot lies along (the varied town), or null.</summary>
    public TownStreet? Street { get; init; }

    /// <summary>The metres along <see cref="Street"/> from the middle of its first crossroads to <see cref="Front"/>.</summary>
    public float Along { get; init; }
}

/// <summary>How the streets of a town are laid out.</summary>
public enum TownLayout
{
    /// <summary>The browser version's grid of square blocks: a seed gives the same town as there.</summary>
    Grid,

    /// <summary>
    /// A bigger town of blocks of many sizes, its streets winding in smooth curves, some cut (T crossroads, bends, dead
    /// ends with a turning circle), an avenue across it with crossroads of five and six arms.
    /// </summary>
    Varied
}

/// <summary>
/// The small town of the driving games. On the <see cref="TownLayout.Grid"/> it is the browser version's KRESZ town: a
/// grid of <see cref="Grid"/> x <see cref="Grid"/> crossroads <see cref="Block"/> metres apart, and the random draws
/// follow the browser version, so a seed gives the same town (without its road out to the country). The
/// <see cref="TownLayout.Varied"/> town is bigger and irregular. Both have, from the seed: a main road across the town
/// (its side arms give way, some with a STOP sign), one crossroads with traffic lights, a roundabout, a 30 zone by a
/// school with a zebra crossing, a one-way street, a stretch without overtaking and an arm where turning left is
/// forbidden. The other crossroads keep the rule of the right hand.
/// </summary>
public sealed class TownMap
{
    public const int Grid = 6;
    public const float Block = 90f;
    public const float Road = 9f;
    public const float Lane = 2.2f;
    public const float TownLimit = 50f;

    /// <summary>The metres from the middle of a crossroads of right angles to its stop lines.</summary>
    public const float Box = 3 * Lane;

    /// <summary>The pavement beyond the edge of the road.</summary>
    public const float Pavement = 2.6f;

    /// <summary>The radius of the lane round the roundabout.</summary>
    public const float RingRadius = 10.5f;

    /// <summary>The radius of the roundabout's island.</summary>
    public const float Island = 7f;

    /// <summary>The metres from the middle of the roundabout to the ends of its arms' lanes.</summary>
    public const float Entry = 16f;

    /// <summary>The radius of the turning circle at the end of a dead end.</summary>
    public const float TurnRadius = 9.5f;

    /// <summary>The metres from the middle of a turning circle to where its street's lanes end.</summary>
    public const float TurnStop = 6f;

    /// <summary>The seconds one axis of the traffic lights is green (the last <see cref="Amber"/> of them amber).</summary>
    public const float LightPhase = 14f;

    public const float Amber = 3f;

    /// <summary>The market's car park in the north-west block.</summary>
    public static readonly RectangleF CarPark = RectangleF.FromLTRB(5f, 3f, 50f, 32f);

    private static readonly (int Column, int Row)[] ArmSteps = [(0, 1), (1, 0), (0, -1), (-1, 0)];
    private static readonly int[] LotOffsets = [23, 67];
    private static readonly Color[] Walls = [Hex(0xe6c793), Hex(0xc98e72), Hex(0xe9dfce), Hex(0x9fb8c8), Hex(0xe1a067), Hex(0x97b5a3)];
    private static readonly Color[] Roofs = [Hex(0x965342), Hex(0x515e6b), Hex(0xac563f), Hex(0x5d6c77)];
    private static readonly int[] Floors = [2, 2, 3, 4, 5];
    private const float Storey = 3.2f;
    private const int GlassColours = 4;

    // The varied town: its crossroads per side, its size, and how far its dead ends reach out of it.
    private const int VariedSpan = 9;
    private const float VariedSize = 760f;
    private const float Spur = 46f;

    // The hill road out of the north edge: its three stretches, joined by two hairpin bends of this radius.
    private const float HairpinRadius = 13f;
    private static readonly float[] HillStretches = [84f, 44f, 38f];

    /// <summary>The speed limit of the hill road in km/h.</summary>
    public const float HillLimit = 30f;

    /// <summary>The blocks the main road runs out of the town before it turns back.</summary>
    public const int Out = 8;

    /// <summary>The speed limit outside the built-up area in km/h.</summary>
    public const float HighwayLimit = 90f;

    private readonly List<TownJunction> junctions = [];
    private readonly Dictionary<(int Column, int Row), TownJunction> byPlace = [];
    private readonly List<TownStreet> streets = [];
    private readonly List<TownLot> lots = [];
    private readonly float margin;

    /// <summary>
    /// The town of a seed, laid out so. With <paramref name="rails"/> it has a tram line across it (the houses and the
    /// trees in its way left out) and a railway across its country road (<see cref="RailLines"/>); its streets and
    /// their rules are the same either way.
    /// </summary>
    public TownMap(int seed = 1, TownLayout layout = TownLayout.Grid, bool rails = false)
    {
        Seed = seed;
        Layout = layout;
        var random = new TownRandom((uint)seed);
        if (layout == TownLayout.Grid)
        {
            Span = Grid;
            Size = (Grid - 1) * Block;
            margin = 40f;
            BuildGrid(random);
        }
        else
        {
            Span = VariedSpan;
            Size = VariedSize;
            margin = Box + HillStretches[0] + HairpinRadius + Road / 2f + 24f;
            BuildVaried(random);
        }

        // Added after every random draw, so the towns of the seeds stay as they were.
        AddHighway();
        foreach (var junction in junctions)
        {
            junction.Seal();
        }

        foreach (var street in streets)
        {
            street.Shape();
        }

        Motorway = new TownMotorway(LinkEnd.Position);
        if (layout == TownLayout.Grid)
        {
            BuildLots(new TownRandom((uint)(seed + 99)));
        }
        else
        {
            BuildFrontages(new TownRandom((uint)(seed + 99)));
        }

        if (rails)
        {
            LayRails(new TownRandom((uint)(seed * 7 + 11)));
        }
    }

    private readonly List<TownRailLine> railLines = [];

    /// <summary>The rail lines: the tram line through the town and the railway across the country road (none without rails).</summary>
    public IReadOnlyList<TownRailLine> RailLines => railLines;

    /// <summary>Every crossing of a rail line with a road, numbered (<see cref="TownRailCrossing.Number"/>) in this order.</summary>
    public IReadOnlyList<TownRailCrossing> RailCrossings => [.. railLines.SelectMany(line => line.Crossings).OrderBy(crossing => crossing.Number)];

    internal int RailCrossingCount { get; set; }

    /// <summary>The rail line whose bed a point lies on (grown by a margin), or null.</summary>
    public TownRailLine? RailAt(Vector2 point, float margin = 0f) => railLines.FirstOrDefault(line => line.OnBed(point, margin));

    // The rail lines; the houses on the tram's bed are left out, its trees moved beside it.
    private void LayRails(TownRandom random)
    {
        if (TownRailway.Tram(this, random) is { } tram)
        {
            railLines.Add(tram);
            for (var k = 0; k < lots.Count; k++)
            {
                var lot = lots[k];
                var house = lot.House is { } building && building.Corners(2f).Any(corner => tram.OnBed(corner)) ||
                    lot.House is { } wide && Spans(tram, wide.Corners(2f)) ? null : lot.House;
                var tree = lot.Tree;
                var (along, across) = tram.FrameOf(tree);
                if (along > -5f && along < tram.Length + 5f && MathF.Abs(across) < tram.HalfWidth + 3.5f)
                {
                    tree = tram.PointAt(along, (across < 0f ? -1f : 1f) * (tram.HalfWidth + 3.5f));
                }

                lots[k] = lot with { House = house, Tree = tree };
            }
        }

        railLines.Add(TownRailway.Train(this));
    }

    // Whether a footprint lies across a rail line's bed (its corners on both sides of it, along the line).
    private static bool Spans(TownRailLine line, Vector2[] corners)
    {
        var frames = corners.Select(line.FrameOf).ToList();
        return frames.Any(frame => frame.Across < 0f) && frames.Any(frame => frame.Across > 0f) &&
            frames.Any(frame => frame.Along > 0f && frame.Along < line.Length);
    }

    public int Seed { get; }

    public TownLayout Layout { get; }

    /// <summary>The crossroads along each side of the town's lattice.</summary>
    public int Span { get; }

    /// <summary>The edge of the town: the crossroads lie between 0 and this many metres on both axes.</summary>
    public float Size { get; }

    public bool MainAlongX { get; private set; }

    public int MainLine { get; private set; }

    public TownJunction Ring { get; private set; } = null!;

    public TownStreet School { get; private set; } = null!;

    public TownStreet? OneWayStreet { get; private set; }

    public TownJunction? NoLeftJunction { get; private set; }

    /// <summary>A crossroads of six arms with no signs (the varied town): the rule of the right hand among them all.</summary>
    public TownJunction? Star { get; private set; }

    /// <summary>
    /// The hill road of the varied town: out of its north edge, up three stretches joined by two hairpin bends to a
    /// viewpoint with a turning circle; 30 km/h, a solid line along it.
    /// </summary>
    public TownStreet? Hill { get; private set; }

    /// <summary>The ends of the dead end streets.</summary>
    public IReadOnlyList<TownJunction> DeadEnds => [.. junctions.Where(junction => junction.DeadEnd)];

    public IReadOnlyList<TownJunction> Junctions => junctions;

    /// <summary>The streets of the main road through the town, from one edge to the other.</summary>
    public IReadOnlyList<TownStreet> MainStreets => [.. streets.Where(street => street.Main)];

    /// <summary>The rows the main road runs out of the town on.</summary>
    public (int North, int South) HighwayRows { get; private set; }

    /// <summary>The dead end of the link road where the motorway's ramps start.</summary>
    public TownJunction LinkEnd { get; private set; } = null!;

    /// <summary>The motorway beside the town.</summary>
    public TownMotorway Motorway { get; }

    /// <summary>The box of the town, its main road out of it, the motorway and the rail lines.</summary>
    public RectangleF Extent => railLines.Aggregate(RectangleF.Union(new RectangleF(-margin, -margin, Size + 2f * margin, Size + 2f * margin), Motorway.Bounds),
        (box, line) => RectangleF.Union(box, RectangleF.FromLTRB(MathF.Min(line.From.X, line.To.X) - 10f, MathF.Min(line.From.Y, line.To.Y) - 10f,
            MathF.Max(line.From.X, line.To.X) + 10f, MathF.Max(line.From.Y, line.To.Y) + 10f)));

    /// <summary>The box of the town itself.</summary>
    public RectangleF Bounds => new(-margin, -margin, Size + 2f * margin, Size + 2f * margin);

    public IReadOnlyList<TownStreet> Streets => streets;

    public IReadOnlyList<TownLot> Lots => lots;

    public TownJunction? Lit => junctions.FirstOrDefault(j => j.Lights);

    public TownJunction? JunctionAt(int column, int row) => byPlace.TryGetValue((column, row), out var junction) ? junction : null;

    /// <summary>The heading of a car that arrives at a crossroads of the grid by the arm (0 south, 1 east, 2 north, 3 west).</summary>
    public static Vector2 GridInbound(int arm) => arm switch
    {
        0 => new Vector2(0f, -1f),
        1 => new Vector2(-1f, 0f),
        2 => new Vector2(0f, 1f),
        _ => new Vector2(1f, 0f)
    };

    /// <summary>The right hand side of a heading.</summary>
    public static Vector2 RightOf(Vector2 heading) => new(-heading.Y, heading.X);

    /// <summary>The neighbour of a crossroads along an arm, or null.</summary>
    public static TownJunction? Next(TownJunction junction, int arm)
    {
        ArgumentNullException.ThrowIfNull(junction);
        return junction.StreetOf(arm)?.Other(junction);
    }

    /// <summary>The crossroads one street away (not along a street that may not be driven that way when <paramref name="lawful"/>).</summary>
    public static IEnumerable<TownJunction> Around(TownJunction junction, bool lawful = false)
    {
        ArgumentNullException.ThrowIfNull(junction);
        foreach (var arm in junction.Arms)
        {
            if (junction.StreetOf(arm) is { } street && (!lawful || street.AllowedFrom(junction)))
            {
                yield return street.Other(junction);
            }
        }
    }

    /// <summary>The crossroads nearest a point.</summary>
    public TownJunction NearestJunction(Vector2 point) => junctions.MinBy(j => Vector2.DistanceSquared(j.Position, point))!;

    /// <summary>
    /// The light of an arm of a lit crossroads at the time: green for one axis (every other arm round it)
    /// <see cref="LightPhase"/> seconds (its last <see cref="Amber"/> seconds amber: no one starts across then), then
    /// for the other.
    /// </summary>
    public static TownLight LightOf(TownJunction junction, int arm, float time)
    {
        ArgumentNullException.ThrowIfNull(junction);
        if (!junction.Lights)
        {
            return TownLight.None;
        }

        if (((int)MathF.Floor(time / LightPhase) + junction.Phase) % 2 != arm % 2)
        {
            return TownLight.Red;
        }

        return time % LightPhase > LightPhase - Amber ? TownLight.Amber : TownLight.Green;
    }

    /// <summary>
    /// A lane: from crossroads <paramref name="from"/> (leaving by <paramref name="arm"/>) to its neighbour, right of the
    /// street's middle line (along its bends), from the stop line of the first crossroads' arm to the stop line of the
    /// second one. The points are the street's own: they must not be changed.
    /// </summary>
    public static Vector2[] LaneOf(TownJunction from, TownJunction to, int arm)
    {
        ArgumentNullException.ThrowIfNull(from);
        ArgumentNullException.ThrowIfNull(to);
        var street = from.StreetOf(arm) ?? throw new ArgumentException("The crossroads has no street by that arm.", nameof(arm));
        return street.LaneFrom(from);
    }

    /// <summary>
    /// The place on a lane nearest a point, heading along the lane: of the places every four metres along the lanes
    /// that may be driven (not at their ends) and that the test lets through; null when there is none.
    /// </summary>
    public TownPose? NearestLane(Vector2 point, Func<TownPose, bool>? free = null)
    {
        TownPose? best = null;
        var bestDistance = float.MaxValue;
        foreach (var junction in junctions)
        {
            foreach (var arm in junction.Arms)
            {
                if (junction.StreetOf(arm) is not { } street || !street.AllowedFrom(junction))
                {
                    continue;
                }

                var lane = street.LaneFrom(junction);
                var length = TownPath.Length(lane);
                for (var d = 4f; d < length - 4f; d += 4f)
                {
                    var pose = TownPath.Along(lane, d);
                    var distance = Vector2.Distance(pose.Position, point);
                    if (distance < bestDistance && (free is null || free(pose)))
                    {
                        best = pose;
                        bestDistance = distance;
                    }
                }
            }
        }

        return best;
    }

    /// <summary>The way through a crossroads of a car that arrives by the arm and turns so.</summary>
    public static Vector2[] CrossingOf(TownJunction junction, int from, TownTurn turn)
    {
        ArgumentNullException.ThrowIfNull(junction);
        var exit = junction.ExitOf(from, turn);
        return junction.PathOf(from, exit < 0 ? from : exit);
    }

    /// <summary>
    /// Where a car is on the streets: the crossroads it drives toward and the arm it arrives by, the distance to that
    /// arm's stop line along the street (negative: past it, in the crossroads) and its distance from the street's
    /// middle line (its own lane is at -<see cref="Lane"/>, the far one at +<see cref="Lane"/>). Null off the streets.
    /// </summary>
    public TownPlace? PlaceOf(Vector2 position, Vector2 heading)
    {
        if (Vector2.Distance(position, Ring.Position) < Entry)
        {
            var angle = TownJunction.AngleOf(position - Ring.Position);
            var nearest = Ring.Arms.MinBy(arm => MathF.Abs(TownPath.Wrap(Ring.ArmOf(arm).Angle - angle)));
            return new TownPlace(Ring, nearest, -1f, 0f);
        }

        TownPlace? best = null;
        var bestAlignment = float.MinValue;
        foreach (var junction in junctions)
        {
            if (MathF.Abs(position.X - junction.X) > 160f || MathF.Abs(position.Y - junction.Z) > 160f)
            {
                continue;
            }

            foreach (var arm in junction.Arms)
            {
                if (junction.StreetOf(arm) is not { } street)
                {
                    continue;
                }

                var (along, side, back) = street.Locate(position, junction);
                var alignment = -Vector2.Dot(heading, back);
                var stop = junction.StopOf(arm);
                if (along < -stop || along > street.Length || MathF.Abs(side) > 6f || alignment < 0.3f)
                {
                    continue;
                }

                var distance = along - stop;
                if (best is null || alignment > bestAlignment || (alignment == bestAlignment && distance < best.Distance))
                {
                    best = new TownPlace(junction, arm, distance, side) { Way = -back };
                    bestAlignment = alignment;
                }
            }
        }

        return best;
    }

    /// <summary>The metres from the middle of a street to the middle of its bus bay.</summary>
    public const float BayOffset = 5.55f;

    /// <summary>The half length of a bus bay along its street.</summary>
    public const float BayHalf = 16f;

    /// <summary>The middle of the bus bay of a street with a stop, and the heading of the buses there.</summary>
    public static TownPose BayOf(TownStreet street)
    {
        ArgumentNullException.ThrowIfNull(street);
        var middle = street.PoseAt(street.Length / 2f);
        var heading = street.Stop >= 0 ? middle.Heading : -middle.Heading;
        return new TownPose(middle.Position + RightOf(heading) * BayOffset, heading);
    }

    /// <summary>The paved bus bays beside the streets with a stop.</summary>
    public bool IsOnBusBay(Vector2 point)
    {
        foreach (var street in streets)
        {
            if (street.Stop == 0)
            {
                continue;
            }

            var bay = BayOf(street);
            var relative = point - bay.Position;
            if (MathF.Abs(Vector2.Dot(relative, bay.Heading)) < BayHalf && MathF.Abs(relative.X * bay.Heading.Y - relative.Y * bay.Heading.X) < 1.75f)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// The asphalt: the streets, the crossroads, the roundabout, the turning circles, the bus bays, the market's car park
    /// and the motorway.
    /// </summary>
    public bool IsOnRoad(Vector2 point)
    {
        if (CarPark.Contains(point.X, point.Y) || Vector2.Distance(point, Ring.Position) < Entry || IsOnBusBay(point))
        {
            return true;
        }

        if (NearStreet(point, Road / 2f, highways: true) || junctions.Any(junction => junction.DeadEnd && Vector2.Distance(point, junction.Position) < TurnRadius))
        {
            return true;
        }

        return point.X > Size && Motorway.IsOnRoad(point);
    }

    /// <summary>The pavement beside the town's roads.</summary>
    public bool IsOnPavement(Vector2 point) => !IsOnRoad(point) &&
        (NearStreet(point, Road / 2f + Pavement, highways: false) ||
        junctions.Any(junction => junction.DeadEnd && Vector2.Distance(point, junction.Position) < TurnRadius + Pavement));

    // Within a distance of the middle line of a street (of the town only, or the roads out of it too).
    private bool NearStreet(Vector2 point, float distance, bool highways)
    {
        foreach (var street in streets)
        {
            if (street.Highway && !highways)
            {
                continue;
            }

            var box = street.Bounds;
            if (point.X < box.Left - distance || point.X > box.Right + distance || point.Y < box.Top - distance || point.Y > box.Bottom + distance)
            {
                continue;
            }

            if (street.DistanceTo(point) <= distance)
            {
                return true;
            }
        }

        return false;
    }

    // The browser version's grid town, with its random draws in their order.
    private void BuildGrid(TownRandom random)
    {
        for (var i = 0; i < Grid; i++)
        {
            for (var j = 0; j < Grid; j++)
            {
                var junction = new TownJunction(i, j, i * Block, j * Block);
                for (var arm = 0; arm < 4; arm++)
                {
                    var (di, dj) = ArmSteps[arm];
                    if (i + di is >= 0 and < Grid && j + dj is >= 0 and < Grid)
                    {
                        junction.AddArm(arm);
                    }
                }

                junctions.Add(junction);
                byPlace[(i, j)] = junction;
            }
        }

        // Each street once: to the south and to the east.
        foreach (var from in junctions)
        {
            for (var arm = 0; arm < 2; arm++)
            {
                var (di, dj) = ArmSteps[arm];
                if (JunctionAt(from.Column + di, from.Row + dj) is { } to)
                {
                    var street = new TownStreet(from, to);
                    streets.Add(street);
                    from.Connect(arm, street);
                    to.Connect(arm + 2, street);
                }
            }
        }

        // The main road: a row or a column, not at the edge.
        MainAlongX = random.Next() < 0.5;
        MainLine = 1 + (int)Math.Floor(random.Next() * (Grid - 2));
        foreach (var junction in junctions)
        {
            var onMain = MainAlongX ? junction.Row == MainLine : junction.Column == MainLine;
            foreach (var arm in junction.Arms)
            {
                junction.SetControl(arm, !onMain ? TownControl.None
                    : arm % 2 == (MainAlongX ? 1 : 0) ? TownControl.Main
                    : random.Next() < 0.45 ? TownControl.Stop : TownControl.Yield);
            }
        }

        foreach (var street in streets)
        {
            street.Main = MainAlongX ? street.Arm == 1 && street.From.Row == MainLine : street.Arm == 0 && street.From.Column == MainLine;
        }

        var others = junctions.Where(j => j.ArmCount == 4 && j.Arms.All(a => j.ControlOf(a) == TownControl.None)).ToList();
        if (others.Count > 0)
        {
            var lit = others[random.Below(others.Count)];
            lit.Lights = true;
            lit.Phase = random.Next() < 0.5 ? 0 : 1;
        }

        var rings = others.Where(j => !j.Lights).ToList();
        Ring = rings[random.Below(rings.Count)];
        Ring.Round = true;
        foreach (var arm in Ring.Arms)
        {
            Ring.SetControl(arm, TownControl.Yield);
        }

        foreach (var street in streets)
        {
            street.Perimeter = street.Arm == 1 ? street.From.Z == 0 || street.From.Z == Size : street.From.X == 0 || street.From.X == Size;

            // The buses circle the edge anticlockwise: westward on the north edge, eastward on the south one; their bays
            // are outside the town.
            if (street.Perimeter && street.Arm == 1)
            {
                street.Stop = street.From.Z == 0 ? -1 : 1;
            }
        }

        var inner = streets.Where(s => !s.Perimeter && !s.From.Round && !s.To.Round).ToList();
        School = inner[random.Below(inner.Count)];
        School.Limit = 30f;
        School.School = true;
        var quiet = inner.Where(s => s != School && !s.From.Lights && !s.To.Lights && s.From.ArmCount > 2 && s.To.ArmCount > 2 && !s.Main).ToList();
        if (quiet.Count > 0)
        {
            // (the index is drawn before the direction, as in the browser version)
            var oneWay = quiet[random.Below(quiet.Count)];
            oneWay.OneWay = random.Next() < 0.5 ? 1 : -1;
            OneWayStreet = oneWay;
        }

        var open = inner.Where(s => !s.School && s.OneWay == 0).ToList();
        open[random.Below(open.Count)].NoOvertaking = true;
        var fours = junctions.Where(j => j.ArmCount == 4 && !j.Lights && !j.Round).ToList();
        if (fours.Count > 0)
        {
            var junction = fours[random.Below(fours.Count)];
            var arms = junction.Arms.ToList();
            junction.ForbidLeft(arms[(int)Math.Floor(random.Next() * 4)]);
            NoLeftJunction = junction;
        }
    }

    // The varied town: a lattice of VariedSpan x VariedSpan crossroads with columns and rows of many widths, the inner
    // crossroads moved a little and the inner lines of the lattice swung in long waves (the edge straight); every line
    // runs through its crossroads as one smooth curve, so the streets between them bend. An avenue across four blocks
    // (crossroads of five and six arms at its ends and along it), some inner streets left out (T crossroads, bends),
    // dead ends with turning circles inside and out of the edge.
    private void BuildVaried(TownRandom random)
    {
        var last = Span - 1;

        // The waves have their own draws: the towns of the seeds keep their streets.
        var swing = new TownRandom((uint)(Seed + 77));
        (float Reach, float Length, float Phase) Wave() => (11f + 5f * swing.NextSingle(), 290f + 140f * swing.NextSingle(), MathF.Tau * swing.NextSingle());
        var waveX = Wave();
        var waveZ = Wave();
        static float Swing((float Reach, float Length, float Phase) wave, float at, int line) =>
            (line is 2 or VariedSpan - 2 ? 0.5f : 1f) * wave.Reach * MathF.Sin(MathF.Tau * at / wave.Length + wave.Phase);
        float[] Lines()
        {
            var gaps = new float[last];
            for (var k = 0; k < last; k++)
            {
                gaps[k] = k == 0 ? 100f : 62f + 56f * random.NextSingle();
            }

            var scale = (Size - gaps[0]) / gaps.Skip(1).Sum();
            var lines = new float[Span];
            for (var k = 1; k < Span; k++)
            {
                lines[k] = lines[k - 1] + (k == 1 ? gaps[0] : gaps[k - 1] * scale);
            }

            lines[last] = Size;
            return lines;
        }

        var xs = Lines();
        var zs = Lines();
        for (var i = 0; i < Span; i++)
        {
            for (var j = 0; j < Span; j++)
            {
                var x = xs[i] + (i is > 1 and < VariedSpan - 1 ? (random.NextSingle() - 0.5f) * 16f + Swing(waveX, zs[j], i) : 0f);
                var z = zs[j] + (j is > 1 and < VariedSpan - 1 ? (random.NextSingle() - 0.5f) * 16f + Swing(waveZ, xs[i], j) : 0f);
                var junction = new TownJunction(i, j, x, z);
                junctions.Add(junction);
                byPlace[(i, j)] = junction;
            }
        }

        // The way of a line of the lattice (a row: 1, 0; a column: 0, 1) through one of its crossroads: toward the next
        // one from the one before, so the line bends smoothly through it.
        Vector2 Through(TownJunction junction, int di, int dj) => Vector2.Normalize(
            (JunctionAt(junction.Column + di, junction.Row + dj) ?? junction).Position - (JunctionAt(junction.Column - di, junction.Row - dj) ?? junction).Position);

        // The avenue runs through its crossroads half-way between the row and the column: the six arms spread evenly.
        Vector2 Across(TownJunction junction) => Vector2.Normalize(Through(junction, 1, 0) + Through(junction, 0, 1));

        // The lattice's streets, to the south and to the east.
        var edges = new List<(TownJunction A, TownJunction B)>();
        foreach (var junction in junctions.ToList())
        {
            foreach (var (di, dj) in (ReadOnlySpan<(int, int)>)[(0, 1), (1, 0)])
            {
                if (JunctionAt(junction.Column + di, junction.Row + dj) is { } next)
                {
                    edges.Add((junction, next));
                }
            }
        }

        bool OnEdge(TownJunction junction) => junction.Column is 0 or VariedSpan - 1 || junction.Row is 0 or VariedSpan - 1;
        bool Perimeter((TownJunction A, TownJunction B) edge) =>
            (edge.A.Row == edge.B.Row && edge.A.Row is 0 or VariedSpan - 1) || (edge.A.Column == edge.B.Column && edge.A.Column is 0 or VariedSpan - 1);

        // The main road: an inner row or column; the avenue: four blocks along a diagonal of inner crossroads, its ends
        // off the main road.
        MainAlongX = random.Next() < 0.5;
        var a0 = 1 + random.Below(Span - 6);
        var b0 = 1 + random.Below(Span - 6);
        var avenue = Enumerable.Range(0, 5).Select(k => byPlace[(a0 + k, b0 + k)]).ToList();
        var ends = MainAlongX ? new[] { b0, b0 + 4 } : [a0, a0 + 4];
        var lines = Enumerable.Range(2, Span - 4).Where(line => !ends.Contains(line)).ToList();
        MainLine = lines[random.Below(lines.Count)];
        bool OnMain(TownJunction junction) => MainAlongX ? junction.Row == MainLine : junction.Column == MainLine;
        bool MainEdge((TownJunction A, TownJunction B) edge) => OnMain(edge.A) && OnMain(edge.B);
        var keep = new HashSet<TownJunction>(avenue) { byPlace[(0, 0)], byPlace[(1, 0)], byPlace[(0, 1)], byPlace[(1, 1)] };

        // Dead ends inside: a crossroads left with one of its streets. Then some inner streets cut. The town stays one.
        var cut = new HashSet<(TownJunction, TownJunction)>();
        bool Connected()
        {
            var seen = new HashSet<TownJunction> { junctions[0] };
            var queue = new Queue<TownJunction>(seen);
            while (queue.Count > 0)
            {
                var here = queue.Dequeue();
                foreach (var edge in edges)
                {
                    if (cut.Contains(edge))
                    {
                        continue;
                    }

                    var other = edge.A == here ? edge.B : edge.B == here ? edge.A : null;
                    if (other is not null && seen.Add(other))
                    {
                        queue.Enqueue(other);
                    }
                }
            }

            return seen.Count == junctions.Count;
        }

        int Degree(TownJunction junction) => edges.Count(edge => !cut.Contains(edge) && (edge.A == junction || edge.B == junction)) +
            (avenue.Contains(junction) ? (junction == avenue[0] || junction == avenue[^1] ? 1 : 2) : 0);

        var inside = junctions.Where(j => !OnEdge(j) && !OnMain(j) && !keep.Contains(j)).ToList();
        var deadEnds = 0;
        for (var tries = 0; tries < 40 && deadEnds < 3; tries++)
        {
            var junction = inside[random.Below(inside.Count)];
            var mine = edges.Where(edge => edge.A == junction || edge.B == junction).ToList();
            if (Degree(junction) != 4 || mine.Any(edge => Degree(edge.A == junction ? edge.B : edge.A) < 4))
            {
                continue;
            }

            var stays = mine[random.Below(mine.Count)];
            if (mine.Any(edge => edge != stays && (keep.Contains(edge.A) || keep.Contains(edge.B))))
            {
                continue;
            }

            foreach (var edge in mine.Where(edge => edge != stays))
            {
                cut.Add(edge);
            }

            if (!Connected() || mine.Where(edge => edge != stays).Any(edge => Degree(edge.A == junction ? edge.B : edge.A) < 3))
            {
                foreach (var edge in mine.Where(edge => edge != stays))
                {
                    cut.Remove(edge);
                }

                continue;
            }

            keep.Add(junction);
            deadEnds++;
        }

        var cuttable = edges.Where(edge => !Perimeter(edge) && !MainEdge(edge) && !keep.Contains(edge.A) && !keep.Contains(edge.B)).ToList();
        for (var k = 0; k < cuttable.Count / 7; k++)
        {
            var edge = cuttable[random.Below(cuttable.Count)];
            if (!cut.Add(edge))
            {
                continue;
            }

            if (!Connected() || Degree(edge.A) < 2 || Degree(edge.B) < 2)
            {
                cut.Remove(edge);
            }
        }

        var ways = edges.Where(edge => !cut.Contains(edge)).Select(edge =>
        {
            var (di, dj) = (edge.B.Column - edge.A.Column, edge.B.Row - edge.A.Row);
            return (edge, Leave: Through(edge.A, di, dj), Arrive: Through(edge.B, di, dj));
        }).ToList();
        var across = avenue.Select(Across).ToList();

        // Dead ends out of the edge: off the north and the west side, away from the corner of the car park, on along the
        // line that ends there.
        var spurs = new List<(TownJunction From, Vector2 Step)>();
        foreach (var (column, row) in (ReadOnlySpan<(int, int)>)[(3 + random.Below(Span - 5), 0), (0, 3 + random.Below(Span - 5))])
        {
            var from = byPlace[(column, row)];
            spurs.Add((from, -Through(from, row == 0 ? 0 : 1, row == 0 ? 1 : 0) * Spur));
        }

        foreach (var (edge, leave, arrive) in ways)
        {
            var street = Join(edge.A, edge.B, leave, arrive);
            street.Perimeter = Perimeter(edge);
            street.Main = MainEdge(edge);
        }

        for (var k = 0; k + 1 < avenue.Count; k++)
        {
            Join(avenue[k], avenue[k + 1], across[k], across[k + 1]);
        }

        foreach (var (from, step) in spurs)
        {
            if (from.Row == 0)
            {
                // Off the north edge the hill road: out, a hairpin back toward the town, a hairpin out again, each
                // toward the middle of the edge, and the viewpoint at its end.
                var turn = (from.Column < Span / 2 ? 1f : -1f) * MathF.PI;
                TownStretch[] course =
                    [new(HillStretches[0]), new(HairpinRadius, turn), new(HillStretches[1]), new(HairpinRadius, -turn), new(HillStretches[2])];
                var leave = Vector2.Normalize(step);
                var (points, headings) = TownStreet.Trace(from.Position + leave * Box, leave, course);
                var top = new TownJunction(from.Column, -1, points[^1].X + headings[^1].X * TurnStop, points[^1].Y + headings[^1].Y * TurnStop);
                junctions.Add(top);
                byPlace[(top.Column, top.Row)] = top;
                Hill = Join(from, top, leave, headings[^1]);
                Hill.Course = course;
                Hill.Limit = HillLimit;
                Hill.Highway = true;
                Hill.NoOvertaking = true;
                continue;
            }

            var end = new TownJunction(-1, from.Row, from.X + step.X, from.Z + step.Y);
            junctions.Add(end);
            byPlace[(end.Column, end.Row)] = end;
            Join(from, end);
        }

        // The main road and its side arms.
        foreach (var junction in junctions.Where(OnMain))
        {
            foreach (var arm in junction.Arms)
            {
                var street = junction.StreetOf(arm)!;
                junction.SetControl(arm, street.Main ? TownControl.Main : random.Next() < 0.45 ? TownControl.Stop : TownControl.Yield);
            }
        }

        // The roundabout at the avenue's end off the main road nearer the middle; a six-armed crossroads on the avenue
        // without signs.
        Ring = avenue[0];
        Ring.Round = true;
        foreach (var arm in Ring.Arms)
        {
            Ring.SetControl(arm, TownControl.Yield);
        }

        Star = avenue.Skip(1).Take(3).Where(j => !OnMain(j)).OrderBy(j => Vector2.Distance(j.Position, new Vector2(Size / 2f))).FirstOrDefault();

        // The lights at a crossroads of four arms off the main road and the avenue.
        bool Plain(TownJunction j) => !OnEdge(j) && !OnMain(j) && !avenue.Contains(j) && j.ArmCount == 4 && !Around(j).Any(o => o.Round);
        var plain = junctions.Where(Plain).ToList();
        if (plain.Count > 0)
        {
            var lit = plain[random.Below(plain.Count)];
            lit.Lights = true;
            lit.Phase = random.Next() < 0.5 ? 0 : 1;
        }

        foreach (var street in streets)
        {
            // The buses circle the edge anticlockwise; two bays on the north edge, two on the south.
            if (street.Perimeter && street.From.Row == street.To.Row && street.From.Column is 2 or 5)
            {
                street.Stop = street.From.Row == 0 ? (street.From.X < street.To.X ? -1 : 1) : (street.From.X < street.To.X ? 1 : -1);
            }
        }

        bool Ordinary(TownStreet s) => !s.Perimeter && !s.Main && !s.From.Round && !s.To.Round && !s.From.Lights && !s.To.Lights &&
            s.From.ArmCount is >= 3 and <= 4 && s.To.ArmCount is >= 3 and <= 4 && s.Length > 66f && s.From.Column >= 0 && s.To.Column >= 0 &&
            !(avenue.Contains(s.From) && avenue.Contains(s.To));
        var inner = streets.Where(Ordinary).ToList();
        School = inner[random.Below(inner.Count)];
        School.Limit = 30f;
        School.School = true;
        var quiet = inner.Where(s => s != School && !Bridge(s)).ToList();
        if (quiet.Count > 0)
        {
            var oneWay = quiet[random.Below(quiet.Count)];
            oneWay.OneWay = random.Next() < 0.5 ? 1 : -1;
            OneWayStreet = oneWay;
        }

        var open = streets.Where(s => !s.Perimeter && !s.School && s.OneWay == 0 && !s.Highway && s.Length > 66f && !s.From.Round && !s.To.Round &&
            !s.From.DeadEnd && !s.To.DeadEnd).ToList();
        open[random.Below(open.Count)].NoOvertaking = true;
        var fours = junctions.Where(j => Plain(j) && !j.Lights).ToList();
        if (fours.Count > 0)
        {
            var junction = fours[random.Below(fours.Count)];
            var arms = junction.Arms.ToList();
            junction.ForbidLeft(arms[random.Below(arms.Count)]);
            NoLeftJunction = junction;
        }
    }

    // Whether the town falls apart without the street.
    private static bool Bridge(TownStreet street)
    {
        var seen = new HashSet<TownJunction> { street.From };
        var queue = new Queue<TownJunction>(seen);
        while (queue.Count > 0)
        {
            var here = queue.Dequeue();
            foreach (var arm in here.Arms)
            {
                if (here.StreetOf(arm) is { } next && next != street && seen.Add(next.Other(here)))
                {
                    queue.Enqueue(next.Other(here));
                }
            }
        }

        return !seen.Contains(street.To);
    }

    // A street of the varied town: it leaves its first crossroads one way and arrives at the other heading another way
    // (both straight along it when not given), its arms along those.
    private TownStreet Join(TownJunction from, TownJunction to, Vector2? leave = null, Vector2? arrive = null)
    {
        var direction = to.Position - from.Position;
        var street = new TownStreet(from, to);
        var start = from.AddArm(leave ?? direction);
        var end = to.AddArm(-(arrive ?? direction));
        start.Street = street;
        end.Street = street;
        streets.Add(street);
        return street;
    }

    // The main road out of the town: from its east edge two rows run Out blocks into the country, joined at their far
    // end; a link road runs one block on from the far north corner to the motorway (the browser version's highway.js).
    private void AddHighway()
    {
        var first = MainAlongX ? MainLine : Span / 2 - 1;
        var second = first + 1 < Span - 1 ? first + 1 : first - 1;
        var last = Span - 1 + Out;
        foreach (var row in (ReadOnlySpan<int>)[first, second])
        {
            var edge = byPlace[(Span - 1, row)];
            for (var column = Span; column <= last; column++)
            {
                var junction = new TownJunction(column, row, Size + (column - Span + 1) * Block, edge.Z) { Highway = true };
                junctions.Add(junction);
                byPlace[(column, row)] = junction;
            }

            for (var column = Span - 1; column < last; column++)
            {
                OutRoad(byPlace[(column, row)], byPlace[(column + 1, row)], 1);
            }

            // The town's edge crossroads gets an arm to the east; on the main road it is the main road's. Another
            // road coming in from the country gives way to the town's streets there.
            var east = edge.Arms.First(arm => edge.StreetOf(arm)!.Highway);
            var west = edge.Arms.Where(arm => arm != east).MinBy(arm => Vector2.Dot(edge.Outbound(arm), Vector2.UnitX));
            var onMain = MainAlongX && row == MainLine;
            edge.SetControl(east, onMain ? TownControl.Main : edge.ControlOf(west) == TownControl.None ? TownControl.Yield : edge.ControlOf(west));
        }

        var (north, south) = first < second ? (first, second) : (second, first);
        HighwayRows = (north, south);
        OutRoad(byPlace[(last, north)], byPlace[(last, south)], 0);
        LinkEnd = new TownJunction(last + 1, north, byPlace[(last, north)].X + Block, byPlace[(last, north)].Z) { Highway = true };
        junctions.Add(LinkEnd);
        byPlace[(last + 1, north)] = LinkEnd;
        OutRoad(byPlace[(last, north)], LinkEnd, 1).Link = true;

        // The far corner of the loop, where the link road leaves: the way from the town's main road to the motorway
        // keeps the right of way (along the loop when the main road runs out on its south row), the other arm gives way.
        var corner = byPlace[(last, north)];
        var fromTown = MainAlongX && MainLine == south ? byPlace[(last, south)] : byPlace[(last - 1, north)];
        foreach (var arm in corner.Arms)
        {
            var other = corner.StreetOf(arm)!.Other(corner);
            corner.SetControl(arm, other == LinkEnd || other == fromTown ? TownControl.Main : TownControl.Yield);
        }
    }

    // A road out of the town, along a grid arm (0 south, 1 east).
    private TownStreet OutRoad(TownJunction from, TownJunction to, int arm)
    {
        TownStreet street;
        if (Layout == TownLayout.Grid)
        {
            street = new TownStreet(from, to);
            from.AddArm(arm).Street = street;
            to.AddArm(arm + 2).Street = street;
            streets.Add(street);
        }
        else
        {
            street = Join(from, to);
        }

        street.Limit = HighwayLimit;
        street.Highway = true;
        return street;
    }

    private void BuildLots(TownRandom random)
    {
        for (var i = 0; i < Grid - 1; i++)
        {
            for (var j = 0; j < Grid - 1; j++)
            {
                foreach (var v in LotOffsets)
                {
                    foreach (var u in LotOffsets)
                    {
                        // (the market)
                        if (i == 0 && j == 0 && u == 23 && v == 23)
                        {
                            continue;
                        }

                        var key = $"{i},{j},{u},{v}";
                        float x = i * Block + u, z = j * Block + v;
                        // (the lot opens onto the street west or east of its block)
                        var front = new Vector2(u < 40 ? i * Block : (i + 1) * Block, z);
                        var house = random.Next() > 0.1 ? House(key, x, z, random) with { Front = front } : null;
                        var treeHeight = random.Next();
                        _ = treeHeight;
                        lots.Add(new TownLot(key, i, j, x, z, house, new Vector2(x + (u < 40 ? -12f : 12f), z)) { Front = front });
                    }
                }
            }
        }
    }

    // The houses of the varied town along both sides of its streets, facing them, where they keep off every road, the
    // roundabout, the turning circles, the car park and each other; a tree in front of every lot.
    private void BuildFrontages(TownRandom random)
    {
        var placed = new List<TownBuilding>();
        var cell = Size / (Span - 1);
        var town = streets.Where(street => !street.Highway).ToList();
        var bays = streets.Where(street => street.Stop != 0).Select(BayOf).ToList();
        bool Clear(IEnumerable<Vector2> points, float room) => points.All(point =>
            !NearStreet(point, room, highways: true) &&
            bays.All(bay => MathF.Abs(Vector2.Dot(point - bay.Position, bay.Heading)) > BayHalf + 5f ||
                MathF.Abs(Vector2.Dot(point - bay.Position, RightOf(bay.Heading))) > 6f) &&
            Vector2.Distance(point, Ring.Position) > Entry + Pavement + 4f &&
            junctions.All(junction => !junction.DeadEnd || Vector2.Distance(point, junction.Position) > TurnRadius + Pavement + 2f) &&
            !RectangleF.Inflate(CarPark, 4f, 4f).Contains(point.X, point.Y) &&
            point.X > -margin + 6f && point.Y > -margin + 6f && point.X < Size + 30f && point.Y < Size + margin - 6f);
        foreach (var street in town)
        {
            foreach (var side in (ReadOnlySpan<float>)[1f, -1f])
            {
                var along = street.From.StopOf(street.Arm) + 6f;
                var end = street.Length - street.To.StopOf(street.ToArm) - 6f;
                while (along < end - 10f)
                {
                    var width = 12f + 8f * random.NextSingle();
                    var depth = 11f + 7f * random.NextSingle();
                    var floors = random.Pick(Floors);
                    var setback = Road / 2f + Pavement + 2.6f;

                    // (the house stands along the street's way in front of it: along a bend they fan out)
                    var front = street.PoseAt(along + width / 2f);
                    var direction = front.Heading;
                    var normal = RightOf(direction) * side;
                    var middle = front.Position + normal * (setback + depth / 2f);
                    var key = $"{street.From},{street.To},{side},{(int)along}";
                    var house = new TownBuilding(key, middle.X, middle.Y, width, depth, floors * Storey, random.Pick(Walls), random.Pick(Roofs))
                    {
                        Facing = direction,
                        Front = front.Position
                    };
                    var outline = house.Corners(1f);
                    var points = outline.Concat(outline.Select((corner, k) => (corner + outline[(k + 1) % 4]) / 2f)).Append(house.Middle);
                    if (along + width > end || !Clear(points, Road / 2f + Pavement + 1.2f) || placed.Any(other => house.Overlaps(other, 1.5f)))
                    {
                        along += 4f;
                        continue;
                    }

                    var built = random.Next() > 0.08;
                    if (built)
                    {
                        placed.Add(house);
                    }

                    // A tree in the front garden beside the house, else behind it, else where the house would be.
                    var beside = street.PoseAt(along + width + 1.5f);
                    var garden = beside.Position + RightOf(beside.Heading) * (side * (Road / 2f + Pavement + 1.3f));
                    var back = middle + normal * (depth / 2f + 3f);
                    var tree = new[] { garden, back }.FirstOrDefault(spot => Clear([spot], Road / 2f + Pavement + 0.6f) && placed.All(other => other.DistanceTo(spot) > 1.5f),
                        built ? back : middle);
                    var column = Math.Clamp((int)(middle.X / cell), 0, Span - 2);
                    var row = Math.Clamp((int)(middle.Y / cell), 0, Span - 2);
                    lots.Add(new TownLot(key, column, row, middle.X, middle.Y, built ? house : null, tree)
                    {
                        Front = front.Position,
                        Street = street,
                        Along = along + width / 2f
                    });
                    along += width + 3f + 5f * random.NextSingle();
                }
            }
        }
    }

    private static TownBuilding House(string key, float x, float z, TownRandom random)
    {
        var width = 17f + 6f * random.NextSingle();
        var depth = 16f + 6f * random.NextSingle();
        var floors = random.Pick(Floors);
        var wall = random.Pick(Walls);
        var roof = random.Pick(Roofs);

        // (the colours of its windows: drawn to keep the stream of the browser version)
        for (var k = 0; k < 4 * (5 * floors - 1); k++)
        {
            random.Below(GlassColours);
        }

        return new TownBuilding(key, x, z, width, depth, floors * Storey, wall, roof);
    }

    internal static Color Hex(int rgb) => Color.FromArgb((rgb >> 16) & 0xFF, (rgb >> 8) & 0xFF, rgb & 0xFF);
}

/// <summary>
/// The place of a car on the streets (<see cref="TownMap.PlaceOf"/>).
/// </summary>
public sealed record TownPlace(TownJunction Junction, int Arm, float Distance, float Side)
{
    /// <summary>The way of the street at the car, toward the crossroads; null on a straight line to it.</summary>
    public Vector2? Way { get; init; }

    /// <summary>The way a car drives along the street there (a unit vector).</summary>
    public Vector2 Heading => Way ?? Junction.Inbound(Arm);

    /// <summary>The street the car drives along toward the crossroads, or null in a crossroads.</summary>
    public TownStreet? Street => Distance >= 0f ? Junction.StreetOf(Arm) : null;
}

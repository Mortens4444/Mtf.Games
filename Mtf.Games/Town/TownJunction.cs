using System.Numerics;

namespace Mtf.Games.Town;

/// <summary>
/// What an arm of a crossroads tells the drivers who arrive on it.
/// </summary>
public enum TownControl
{
    /// <summary>No sign: the rule of the right hand.</summary>
    None,

    /// <summary>The main road: the side arms give way to it.</summary>
    Main,

    /// <summary>A give way sign.</summary>
    Yield,

    /// <summary>A STOP sign: stand still at the line, then give way.</summary>
    Stop
}

/// <summary>
/// Where a car goes at a crossroads, as its indicator tells it.
/// </summary>
public enum TownTurn
{
    Straight,
    Left,
    Right,
    UTurn
}

/// <summary>
/// The colour a traffic light shows an arm.
/// </summary>
public enum TownLight
{
    /// <summary>The crossroads has no lights.</summary>
    None,
    Green,
    Amber,
    Red
}

/// <summary>
/// An arm of a crossroads: the way its street leaves it, the sign the drivers arriving on it see, and its stop line.
/// </summary>
public sealed class TownArm
{
    internal TownArm(Vector2 direction)
    {
        Direction = Vector2.Normalize(direction);
        Angle = TownJunction.AngleOf(Direction);
    }

    /// <summary>The way the arm leaves the crossroads (a unit vector).</summary>
    public Vector2 Direction { get; }

    /// <summary>Its angle round the crossroads: 0 to the south, growing toward the east (as the browser version's arms).</summary>
    public float Angle { get; }

    public TownStreet? Street { get; internal set; }

    public TownControl Control { get; internal set; }

    /// <summary>A car that arrives by this arm may not turn left.</summary>
    public bool NoLeft { get; internal set; }

    /// <summary>The metres from the middle of the crossroads to the stop line of this arm.</summary>
    public float Stop { get; internal set; } = TownMap.Box;
}

/// <summary>
/// A crossroads of the town: a place where streets meet, at any angles. Its arms are numbered round it, the angle
/// growing from the south toward the east; a crossroads of the grid keeps the browser version's numbers with gaps for
/// the missing arms: 0 south, 1 east, 2 north, 3 west (x grows to the east, z to the south). A car that arrives "by arm
/// 0" of a grid crossroads comes from the south and drives north. One arm is a dead end with a turning circle, two a
/// bend of the road.
/// </summary>
public sealed class TownJunction
{
    private readonly List<TownArm?> arms = [];
    private readonly Dictionary<(int From, int Exit), Vector2[]> paths = [];

    internal TownJunction(int column, int row, float x, float z)
    {
        Column = column;
        Row = row;
        Position = new Vector2(x, z);
    }

    /// <summary>The column of the town's lattice (i), from the west.</summary>
    public int Column { get; }

    /// <summary>The row of the town's lattice (j), from the north.</summary>
    public int Row { get; }

    /// <summary>The middle of the crossroads in metres: X east, Y south.</summary>
    public Vector2 Position { get; }

    public float X => Position.X;

    public float Z => Position.Y;

    /// <summary>A crossroads with traffic lights.</summary>
    public bool Lights { get; internal set; }

    /// <summary>Which axis of a lit crossroads starts green.</summary>
    public int Phase { get; internal set; }

    /// <summary>The roundabout of the town.</summary>
    public bool Round { get; internal set; }

    /// <summary>A crossroads of the main road out of the town or of the link road, not of the town.</summary>
    public bool Highway { get; internal set; }

    /// <summary>The end of a dead end street, with a turning circle.</summary>
    public bool DeadEnd => ArmCount == 1 && !Highway;

    public int ArmCount => arms.Count(arm => arm is not null);

    /// <summary>The numbers of the arms (a grid crossroads may miss some).</summary>
    public IEnumerable<int> Arms => Enumerable.Range(0, arms.Count).Where(arm => arms[arm] is not null);

    /// <summary>The number of the places for arms: the highest arm number plus one.</summary>
    public int SlotCount => arms.Count;

    public bool HasArm(int arm) => arm >= 0 && arm < arms.Count && arms[arm] is not null;

    public TownArm ArmOf(int arm) => arms[arm] ?? throw new ArgumentOutOfRangeException(nameof(arm), "The crossroads has no such arm.");

    public TownControl ControlOf(int arm) => HasArm(arm) ? arms[arm]!.Control : TownControl.None;

    /// <summary>True when a car that arrives by the arm may not turn left.</summary>
    public bool NoLeftTurn(int arm) => HasArm(arm) && arms[arm]!.NoLeft;

    /// <summary>The street that leaves the crossroads by the arm, or null.</summary>
    public TownStreet? StreetOf(int arm) => HasArm(arm) ? arms[arm]!.Street : null;

    /// <summary>The arm a street leaves the crossroads by, or -1.</summary>
    public int ArmTo(TownStreet street) => Arms.Cast<int?>().FirstOrDefault(arm => arms[arm!.Value]!.Street == street) ?? -1;

    /// <summary>The way an arm leaves the crossroads.</summary>
    public Vector2 Outbound(int arm) => ArmOf(arm).Direction;

    /// <summary>The heading of a car that arrives by the arm.</summary>
    public Vector2 Inbound(int arm) => -ArmOf(arm).Direction;

    /// <summary>The metres from the middle to the stop line of an arm.</summary>
    public float StopOf(int arm) => ArmOf(arm).Stop;

    /// <summary>The farthest stop line from the middle.</summary>
    public float Reach => arms.Where(arm => arm is not null).Select(arm => arm!.Stop).DefaultIfEmpty(TownMap.Box).Max();

    /// <summary>The angle of a direction round a crossroads: 0 to the south, growing toward the east, from 0 to 2 pi.</summary>
    public static float AngleOf(Vector2 direction)
    {
        var angle = MathF.Atan2(direction.X, direction.Y);
        return angle < 0f ? angle + 2f * MathF.PI : angle;
    }

    /// <summary>
    /// The angle a car turns by from the arm it arrives by to the arm it leaves by: 0 straight on, positive to the
    /// right, negative to the left, pi back.
    /// </summary>
    public float TurnAngle(int from, int exit)
    {
        var heading = Inbound(from);
        var way = Outbound(exit);
        return MathF.Atan2(Vector2.Dot(way, TownMap.RightOf(heading)), Vector2.Dot(way, heading));
    }

    /// <summary>The turn from the arm a car arrives by to the arm it leaves by: within 30 degrees it goes straight on.</summary>
    public TownTurn TurnOf(int from, int exit)
    {
        if (from == exit)
        {
            return TownTurn.UTurn;
        }

        var angle = TurnAngle(from, exit);
        return MathF.Abs(angle) < MathF.PI / 6f ? TownTurn.Straight : angle > 0f ? TownTurn.Right : TownTurn.Left;
    }

    /// <summary>
    /// The arm a car leaves by after such a turn, or -1 when there is none: straight on the arm most ahead, to a side
    /// the arm nearest a right angle.
    /// </summary>
    public int ExitOf(int from, TownTurn turn)
    {
        if (turn == TownTurn.UTurn)
        {
            return from;
        }

        var best = -1;
        var bestScore = float.MaxValue;
        foreach (var exit in Arms)
        {
            if (exit == from || TurnOf(from, exit) != turn)
            {
                continue;
            }

            var angle = MathF.Abs(TurnAngle(from, exit));
            var score = turn == TownTurn.Straight ? angle : MathF.Abs(angle - MathF.PI / 2f);
            if (score < bestScore)
            {
                best = exit;
                bestScore = score;
            }
        }

        return best;
    }

    /// <summary>Whether the arm b lies on the right of a driver who arrives by the arm a (not straight ahead).</summary>
    public bool FromRight(int a, int b)
    {
        var turn = TurnAngle(a, b);
        return turn > MathF.PI / 6f && turn < MathF.PI * 5f / 6f;
    }

    /// <summary>Whether the arm b lies (about) straight ahead of a driver who arrives by the arm a.</summary>
    public bool Opposite(int a, int b) => a != b && MathF.Abs(TurnAngle(a, b)) <= MathF.PI / 6f;

    /// <summary>The way through the crossroads of a car that arrives by an arm and leaves by another (or the same).</summary>
    public Vector2[] PathOf(int from, int exit)
    {
        if (!paths.TryGetValue((from, exit), out var path))
        {
            path = Round ? TownRoundabout.Path(this, from, exit) : DeadEnd ? TownRoundabout.TurnAround(this) : Curve(from, exit);
            paths[(from, exit)] = path;
        }

        return path;
    }

    // From the stop line of the arm it arrives by to the start of the lane it leaves by: a curve along both.
    private Vector2[] Curve(int from, int exit)
    {
        var heading = Inbound(from);
        var way = Outbound(exit);
        var start = Position + Outbound(from) * StopOf(from) + TownMap.RightOf(heading) * TownMap.Lane;
        var end = Position + way * StopOf(exit) + TownMap.RightOf(way) * TownMap.Lane;
        var reach = from == exit ? StopOf(from) : Vector2.Distance(start, end) * 0.45f;
        var first = start + heading * reach;
        var second = end - way * reach;
        const int count = 12;
        var points = new Vector2[count + 1];
        for (var k = 0; k <= count; k++)
        {
            var t = k / (float)count;
            var u = 1f - t;
            points[k] = u * u * u * start + 3f * u * u * t * first + 3f * u * t * t * second + t * t * t * end;
        }

        return points;
    }

    // A grid crossroads: the arm in its compass place (0 south, 1 east, 2 north, 3 west).
    internal TownArm AddArm(int slot)
    {
        while (arms.Count <= slot)
        {
            arms.Add(null);
        }

        var direction = slot switch
        {
            0 => new Vector2(0f, 1f),
            1 => new Vector2(1f, 0f),
            2 => new Vector2(0f, -1f),
            _ => new Vector2(-1f, 0f)
        };
        return arms[slot] ??= new TownArm(direction);
    }

    // Any other crossroads: an arm along a direction, numbered by Seal.
    internal TownArm AddArm(Vector2 direction)
    {
        var arm = new TownArm(direction);
        arms.Add(arm);
        return arm;
    }

    // Numbers the arms round the crossroads by their angles, and puts the stop lines where the roads beside an arm
    // leave room for it.
    internal void Seal()
    {
        if (arms.All(arm => arm is not null))
        {
            var sorted = arms.OrderBy(arm => arm!.Angle).ToList();
            arms.Clear();
            arms.AddRange(sorted);
        }

        paths.Clear();
        var present = arms.Where(arm => arm is not null).Select(arm => arm!).ToList();
        foreach (var arm in present)
        {
            var narrowest = present.Where(other => other != arm)
                .Select(other => MathF.Acos(Math.Clamp(Vector2.Dot(arm.Direction, other.Direction), -1f, 1f)))
                .DefaultIfEmpty(MathF.PI).Min();
            arm.Stop = Round ? TownMap.Entry
                : DeadEnd ? TownMap.TurnStop
                : Math.Clamp(TownMap.Road / 2f / MathF.Tan(MathF.Max(0.2f, narrowest) / 2f) + 2.1f, TownMap.Box, 15f);
        }
    }

    internal void SetControl(int arm, TownControl value) => ArmOf(arm).Control = value;

    internal void ForbidLeft(int arm) => ArmOf(arm).NoLeft = true;

    internal void Connect(int arm, TownStreet street) => ArmOf(arm).Street = street;

    public override string ToString() => $"{Column},{Row}";
}

/// <summary>
/// A stretch of a street laid out by hand: straight for <paramref name="Length"/> metres when <paramref name="Turn"/>
/// is 0, else a bend of that radius turning by so many radians (to the right when positive).
/// </summary>
public readonly record struct TownStretch(float Length, float Turn = 0f);

/// <summary>
/// A street between two crossroads. It leaves each of them straight along its arm as far as the stop line; between the
/// stop lines it is straight when the arms face each other, else a smooth curve from one arm's way to the other's, or
/// the stretches laid out for it (<see cref="Course"/>: the hill road with its hairpin bends).
/// </summary>
public sealed class TownStreet
{
    private Vector2[] line;
    private Vector2[] ways;
    private float[] marks;
    private int first;
    private int last;
    private Vector2[]? forward;
    private Vector2[]? backward;
    private (float At, float Speed)[]? slowForward;
    private (float At, float Speed)[]? slowBackward;

    // The sideways pull a car of the traffic takes a bend with, in metres per second squared.
    private const float BendPull = 2.5f;

    // The angle of a piece of a bend laid out by hand.
    private const float Piece = 0.0873f;

    internal TownStreet(TownJunction from, TownJunction to)
    {
        From = from;
        To = to;
        line = [from.Position, to.Position];
        ways = [];
        marks = [];
        Measure();
    }

    public TownJunction From { get; }

    public TownJunction To { get; }

    /// <summary>The arm of <see cref="From"/> the street leaves by (on the grid 0: it runs south, 1: east).</summary>
    public int Arm => From.ArmTo(this);

    /// <summary>The arm of <see cref="To"/> the street arrives at.</summary>
    public int ToArm => To.ArmTo(this);

    /// <summary>The way straight from <see cref="From"/> to <see cref="To"/> (a unit vector): the street's own way when it is straight.</summary>
    public Vector2 Direction => Vector2.Normalize(To.Position - From.Position);

    /// <summary>The middle line of the street from the middle of <see cref="From"/> to the middle of <see cref="To"/>.</summary>
    public IReadOnlyList<Vector2> Points => line;

    /// <summary>The street bends between its crossroads.</summary>
    public bool Curved { get; private set; }

    /// <summary>
    /// The stretches of a street laid out by hand, from the stop line of <see cref="From"/> on (its first one starts
    /// <see cref="TownMap.Box"/> metres from the middle of that crossroads), or null.
    /// </summary>
    public IReadOnlyList<TownStretch>? Course { get; internal set; }

    /// <summary>The metres along the street from the middle of one crossroads to the middle of the other.</summary>
    public float Length { get; private set; }

    /// <summary>The box round the middle line.</summary>
    public System.Drawing.RectangleF Bounds { get; private set; }

    /// <summary>The speed limit in km/h.</summary>
    public float Limit { get; internal set; } = TownMap.TownLimit;

    /// <summary>0: two-way, 1: only from <see cref="From"/> to <see cref="To"/>, -1: only the other way.</summary>
    public int OneWay { get; internal set; }

    /// <summary>The street of the school, with its zebra crossing and a 30 limit.</summary>
    public bool School { get; internal set; }

    /// <summary>Overtaking is forbidden along it: a solid centre line.</summary>
    public bool NoOvertaking { get; internal set; }

    /// <summary>It runs along the edge of the town: the buses go round on these.</summary>
    public bool Perimeter { get; internal set; }

    /// <summary>A part of the main road through the town.</summary>
    public bool Main { get; internal set; }

    /// <summary>
    /// A road outside the built-up area, with no pavement and no houses: the main road out of the town (90 km/h,
    /// overtaking allowed), and the hill road.
    /// </summary>
    public bool Highway { get; internal set; }

    /// <summary>The link road to the motorway: the town's traffic keeps off it.</summary>
    public bool Link { get; internal set; }

    /// <summary>
    /// A bus stop in the middle of the street, at a bay on the right of the buses' lane: 1 for the buses driving from
    /// <see cref="From"/> to <see cref="To"/>, -1 for the other way, 0 no stop.
    /// </summary>
    public int Stop { get; internal set; }

    /// <summary>The middle of the street.</summary>
    public Vector2 Middle => PoseAt(Length / 2f).Position;

    /// <summary>True when the street may be driven from <paramref name="junction"/> to its other end.</summary>
    public bool AllowedFrom(TownJunction junction) => OneWay == 0 || (OneWay == 1) == (junction == From);

    /// <summary>True when a bus driving from <paramref name="junction"/> along the street stops at its bay.</summary>
    public bool StopsFrom(TownJunction junction) => Stop != 0 && (Stop == 1) == (junction == From);

    /// <summary>The other end of the street.</summary>
    public TownJunction Other(TownJunction junction) => junction == From ? To : From;

    /// <summary>The point of the middle line so many metres from the middle of <see cref="From"/>, and the street's way there.</summary>
    public TownPose PoseAt(float along)
    {
        var k = 1;
        while (k < line.Length - 1 && marks[k] < along)
        {
            k++;
        }

        var length = marks[k] - marks[k - 1];
        var t = length > 0f ? Math.Clamp((along - marks[k - 1]) / length, 0f, 1f) : 0f;
        var heading = Vector2.Lerp(ways[k - 1], ways[k], t);
        return new TownPose(Vector2.Lerp(line[k - 1], line[k], t), heading.LengthSquared() > 1e-6f ? Vector2.Normalize(heading) : ways[k]);
    }

    /// <summary>The point of the middle line so many metres from the middle of an end of the street, heading away from that end.</summary>
    public TownPose PoseFrom(TownJunction junction, float along)
    {
        if (junction == From)
        {
            return PoseAt(along);
        }

        var pose = PoseAt(Length - along);
        return pose with { Heading = -pose.Heading };
    }

    /// <summary>The distance from a point to the middle line.</summary>
    public float DistanceTo(Vector2 point)
    {
        var best = float.MaxValue;
        for (var k = 1; k < line.Length; k++)
        {
            best = MathF.Min(best, TownWorld.SegmentToPoint(line[k - 1], line[k], point));
        }

        return best;
    }

    /// <summary>
    /// Where a point is beside the street, seen from one of its ends: the metres along the middle line from the middle
    /// of that crossroads (negative behind it, on the line of its arm), the metres to the right of the line for
    /// someone who looks away from the crossroads, and the street's way there, away from the crossroads.
    /// </summary>
    public (float Along, float Side, Vector2 Away) Locate(Vector2 point, TownJunction origin)
    {
        var best = float.MaxValue;
        var along = 0f;
        var side = 0f;
        var away = ways[0];
        for (var k = 1; k < line.Length; k++)
        {
            var a = line[k - 1];
            var length = marks[k] - marks[k - 1];
            if (length <= 0f)
            {
                continue;
            }

            var way = (line[k] - a) / length;
            var relative = point - a;
            var t = Vector2.Dot(relative, way);

            // The ends run on straight beyond the crossroads.
            var onLine = MathF.Max(k == 1 ? float.MinValue : 0f, MathF.Min(k == line.Length - 1 ? float.MaxValue : length, t));
            var distance = Vector2.DistanceSquared(relative, way * onLine);
            if (distance < best)
            {
                best = distance;
                along = marks[k - 1] + onLine;
                side = Vector2.Dot(relative, TownMap.RightOf(way));
                away = way;
            }
        }

        return origin == From ? (along, side, away) : (Length - along, -side, -away);
    }

    /// <summary>
    /// The lane of the cars that drive from <paramref name="from"/> to the other end: right of the middle line, from
    /// the stop line of the one crossroads to the stop line of the other.
    /// </summary>
    public Vector2[] LaneFrom(TownJunction from)
    {
        if (forward is null)
        {
            var count = last - first + 1;
            forward = new Vector2[count];
            backward = new Vector2[count];
            for (var k = 0; k < count; k++)
            {
                var offset = TownMap.RightOf(ways[first + k]) * TownMap.Lane;
                forward[k] = line[first + k] + offset;
                backward[count - 1 - k] = line[first + k] - offset;
            }
        }

        return from == From ? forward : backward!;
    }

    /// <summary>
    /// Where the bends of the lane from <paramref name="from"/> ask the traffic to slow down: the metres along the lane
    /// and the speed there, for every corner of it tighter than the town's limit allows. None on most streets.
    /// </summary>
    public IReadOnlyList<(float At, float Speed)> SlowFrom(TownJunction from)
    {
        if (slowForward is null)
        {
            slowForward = Slow(LaneFrom(From));
            slowBackward = Slow(LaneFrom(To));
        }

        return from == From ? slowForward : slowBackward!;
    }

    private static (float At, float Speed)[] Slow(Vector2[] lane)
    {
        var slow = new List<(float, float)>();
        var walked = 0f;
        for (var k = 1; k < lane.Length - 1; k++)
        {
            var before = Vector2.Distance(lane[k - 1], lane[k]);
            var after = Vector2.Distance(lane[k], lane[k + 1]);
            walked += before;
            if (before <= 0f || after <= 0f)
            {
                continue;
            }

            var turn = MathF.Acos(Math.Clamp(Vector2.Dot((lane[k] - lane[k - 1]) / before, (lane[k + 1] - lane[k]) / after), -1f, 1f));
            var speed = turn > 1e-3f ? MathF.Sqrt(BendPull * MathF.Min(before, after) / turn) : float.MaxValue;
            if (speed < TownMap.TownLimit / 3.6f)
            {
                slow.Add((walked, speed));
            }
        }

        return [.. slow];
    }

    /// <summary>
    /// The points and the ways of stretches laid end to end from a place: a bend in pieces of five degrees.
    /// </summary>
    public static (List<Vector2> Points, List<Vector2> Ways) Trace(Vector2 start, Vector2 heading, IEnumerable<TownStretch> course)
    {
        ArgumentNullException.ThrowIfNull(course);
        var points = new List<Vector2> { start };
        var ways = new List<Vector2> { heading };
        var at = start;
        var angle = TownPath.AngleOf(heading);
        foreach (var stretch in course)
        {
            if (stretch.Turn == 0f)
            {
                if (stretch.Length > 0.01f)
                {
                    at += TownPath.HeadingOf(angle) * stretch.Length;
                    points.Add(at);
                    ways.Add(TownPath.HeadingOf(angle));
                }

                continue;
            }

            // The middle of the bend lies on the side it turns to.
            var side = MathF.Sign(stretch.Turn);
            var middle = at + TownMap.RightOf(TownPath.HeadingOf(angle)) * (side * stretch.Length);
            var pieces = Math.Max(1, (int)MathF.Ceiling(MathF.Abs(stretch.Turn) / Piece));
            for (var k = 1; k <= pieces; k++)
            {
                var way = TownPath.HeadingOf(angle + stretch.Turn * k / pieces);
                points.Add(middle - TownMap.RightOf(way) * (side * stretch.Length));
                ways.Add(way);
            }

            at = points[^1];
            angle += stretch.Turn;
        }

        return (points, ways);
    }

    // Lays the street between its crossroads once their arms and stop lines are known.
    internal void Shape()
    {
        var leave = From.Outbound(Arm);
        var arrive = To.Inbound(ToArm);
        if (Course is { Count: > 0 } course)
        {
            // Laid out by hand: its first stretch starts at the stop line, wherever that came to lie.
            var first = course[0] with { Length = MathF.Max(1f, course[0].Length + TownMap.Box - From.StopOf(Arm)) };
            var (traced, tracedWays) = Trace(From.Position + leave * From.StopOf(Arm), leave, course.Skip(1).Prepend(first));
            traced[^1] = To.Position - arrive * To.StopOf(ToArm);
            line = [From.Position, .. traced, To.Position];
            ways = [leave, .. tracedWays, arrive];
            this.first = 1;
            last = line.Length - 2;
            Curved = true;
            Measure();
            return;
        }

        var a = From.Position + leave * From.StopOf(Arm);
        var b = To.Position - arrive * To.StopOf(ToArm);
        var reach = Vector2.Distance(a, b);
        var chord = Direction;
        if ((Vector2.Dot(leave, chord) > 1f - 1e-6f && Vector2.Dot(arrive, chord) > 1f - 1e-6f) || Vector2.Dot(b - a, chord) < 4f)
        {
            // Straight (or too short to bend): the stop lines on the line between the crossroads.
            line = [From.Position, From.Position + chord * From.StopOf(Arm), To.Position - chord * To.StopOf(ToArm), To.Position];
            ways = [chord, chord, chord, chord];
            first = 1;
            last = 2;
            Curved = false;
            Measure();
            return;
        }

        var c = a + leave * (reach / 3f);
        var d = b - arrive * (reach / 3f);
        Vector2 Way(float t)
        {
            var u = 1f - t;
            return Vector2.Normalize(3f * u * u * (c - a) + 6f * u * t * (d - c) + 3f * t * t * (b - d));
        }

        // As many pieces as its bends ask for: one for every five degrees or so, none longer than 25 m.
        var turned = 0f;
        var before = leave;
        for (var k = 1; k <= 24; k++)
        {
            var way = Way(k / 24f);
            turned += MathF.Acos(Math.Clamp(Vector2.Dot(before, way), -1f, 1f));
            before = way;
        }

        var pieces = Math.Clamp(Math.Max((int)MathF.Ceiling(turned / 0.09f), (int)MathF.Ceiling(reach / 25f)), 1, 24);
        var points = new List<Vector2> { From.Position };
        var headings = new List<Vector2> { leave };
        for (var k = 0; k <= pieces; k++)
        {
            var t = k / (float)pieces;
            var u = 1f - t;
            points.Add(u * u * u * a + 3f * u * u * t * c + 3f * u * t * t * d + t * t * t * b);
            headings.Add(k == 0 ? leave : k == pieces ? arrive : Way(t));
        }

        points.Add(To.Position);
        headings.Add(arrive);
        line = [.. points];
        ways = [.. headings];
        first = 1;
        last = line.Length - 2;
        Curved = true;
        Measure();
    }

    private void Measure()
    {
        forward = null;
        backward = null;
        slowForward = null;
        slowBackward = null;
        if (ways.Length != line.Length)
        {
            ways = [.. Enumerable.Repeat(Direction, line.Length)];
            first = 0;
            last = line.Length - 1;
        }

        marks = new float[line.Length];
        float left = line[0].X, top = line[0].Y, right = left, bottom = top;
        for (var k = 1; k < line.Length; k++)
        {
            marks[k] = marks[k - 1] + Vector2.Distance(line[k - 1], line[k]);
            left = MathF.Min(left, line[k].X);
            top = MathF.Min(top, line[k].Y);
            right = MathF.Max(right, line[k].X);
            bottom = MathF.Max(bottom, line[k].Y);
        }

        Length = marks[^1];
        Bounds = System.Drawing.RectangleF.FromLTRB(left, top, right, bottom);
    }
}

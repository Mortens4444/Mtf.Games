using System.Drawing;
using System.Numerics;

namespace Mtf.Games.Town;

/// <summary>
/// A tram or a train: its line, the way it runs (1 along the line's <see cref="TownRailLine.Direction"/>, -1 back),
/// the place of its front along the line, its speed, its cars.
/// </summary>
public sealed class TownRailVehicle
{
    internal TownRailVehicle(int id, TownRailLine line, int way, float head, float speed, int cars, float carLength, float gap, Color paint)
    {
        Id = id;
        Line = line;
        Way = way;
        Head = head;
        Speed = speed;
        Cars = cars;
        CarLength = carLength;
        Gap = gap;
        Paint = paint;
    }

    public int Id { get; }

    public TownRailLine Line { get; }

    public TownRailKind Kind => Line.Kind;

    /// <summary>1 along the line's direction, -1 back.</summary>
    public int Way { get; internal set; }

    /// <summary>The place of its front along the line.</summary>
    public float Head { get; internal set; }

    /// <summary>Metres per second.</summary>
    public float Speed { get; internal set; }

    /// <summary>The number of its cars (a tram's sections, a train's locomotive and coaches).</summary>
    public int Cars { get; }

    /// <summary>The length of a car.</summary>
    public float CarLength { get; }

    /// <summary>The room between two cars.</summary>
    public float Gap { get; }

    public float Length => Cars * CarLength + (Cars - 1) * Gap;

    public float Width => Kind == TownRailKind.Tram ? 2.4f : 3f;

    /// <summary>The paint of a tram, of a train's coaches (its locomotive is red).</summary>
    public Color Paint { get; }

    /// <summary>A train out on the line; one waiting for its time is not there.</summary>
    public bool Active { get; internal set; } = true;

    /// <summary>The seconds it still stands at its terminus, or waits for its time (a train).</summary>
    public float Dwell { get; internal set; }

    public bool Braking { get; internal set; }

    /// <summary>A tram rings its bell at something on its track; a train sounds its horn before a crossing.</summary>
    public bool Warning { get; internal set; }

    /// <summary>The place of its rear along the line.</summary>
    public float Tail => Head - Way * Length;

    /// <summary>The places of its cars: their middles and the way they run.</summary>
    public IEnumerable<TownPose> CarPoses()
    {
        for (var k = 0; k < Cars; k++)
        {
            var front = Head - Way * k * (CarLength + Gap);
            var back = front - Way * CarLength;
            var a = PointAt(front);
            var b = PointAt(back);
            yield return new TownPose((a + b) / 2f, Vector2.Normalize(a - b));
        }
    }

    /// <summary>The cars as obstacles of the town.</summary>
    public IEnumerable<TownObstacle> Obstacles() => CarPoses().Select(pose => new TownObstacle(pose.Position, pose.Heading, CarLength, Width, true));

    /// <summary>The point of its track at a place along the line (a tram changing tracks near a terminus between them).</summary>
    public Vector2 PointAt(float along) => Line.PointAt(along, TrackAt(along));

    // The middle of the track it runs on at a place along the line. A tram keeps its right hand track; after it turned
    // at a terminus it crosses over from the other one, in an S, the first metres of its way back.
    internal float TrackAt(float along)
    {
        if (Kind == TownRailKind.Train)
        {
            return 0f;
        }

        var own = Way * TownRailLine.TrackSpread;
        var (start, end) = TownRailTraffic.Crossover(Line, Length, Way);
        var from = Way > 0 ? along - start : end - along;
        if (from <= 0f)
        {
            return -own;
        }

        if (from >= end - start)
        {
            return own;
        }

        var u = from / (end - start);
        u = u * u * (3f - 2f * u);
        return -own + 2f * own * u;
    }
}

/// <summary>The light of a level crossing: white blinking slowly while it is open, the two red lamps in turns while it is closed.</summary>
public enum TownCrossingLight
{
    Off,
    White,
    Red
}

/// <summary>
/// The trams and the trains, and the state of their crossings. Trams run on both tracks of the tram line, on the right
/// hand one, as fast as the town allows; they brake for anything on their track (ringing their bell) and turn back at
/// the termini after a stop. A train comes now and then from either end of the railway at its speed and stops for
/// nothing; before it a level crossing's red lamps blink and its half barriers come down, and they rise when it has
/// passed. The drivers give way to a tram at its crossings (it has the right of way) and stop at a closed level crossing.
/// </summary>
public sealed class TownRailTraffic
{
    /// <summary>The length of a tram of three sections.</summary>
    public const float TramLength = 3f * 10f + 2f * 0.6f;

    /// <summary>A tram's speed, metres per second (40 km/h).</summary>
    public const float TramSpeed = 11f;

    /// <summary>A train's speed (90 km/h).</summary>
    public const float TrainSpeed = 25f;

    /// <summary>How long a tram stands at a terminus.</summary>
    public const float TerminusDwell = 12f;

    /// <summary>The seconds of warning a level crossing gives before the train reaches it.</summary>
    public const float WarningSeconds = 22f;

    /// <summary>The seconds after the lamps started before the barriers start down, and the seconds they take.</summary>
    public const float BarrierDelay = 5f;

    public const float BarrierSeconds = 6f;

    // The length of the crossover a tram takes after it turned at a terminus.
    private const float CrossoverLength = 26f;
    private const float TramAcceleration = 1.1f;
    private const float TramBrake = 1.6f;
    private const float TramHardBrake = 3f;

    // A train appears and disappears this far from the crossings.
    private const float TrainReach = 650f;

    private readonly List<TownRailVehicle> vehicles = [];
    private readonly TownRandom random;
    private readonly float[] barriers;
    private readonly float[] redSince;
    private readonly float[] clearSince;
    private float time;

    public TownRailTraffic(TownMap town, TownRandom random)
    {
        ArgumentNullException.ThrowIfNull(town);
        this.random = random ?? throw new ArgumentNullException(nameof(random));
        Town = town;
        var count = town.RailCrossings.Count;
        barriers = new float[count];
        redSince = Enumerable.Repeat(float.NaN, count).ToArray();
        clearSince = Enumerable.Repeat(-100f, count).ToArray();
        foreach (var line in town.RailLines)
        {
            if (line.Kind == TownRailKind.Tram)
            {
                // Four trams, a quarter of a round trip apart: two each way.
                const int trams = 4;
                for (var k = 0; k < trams; k++)
                {
                    var way = k % 2 == 0 ? 1 : -1;
                    var tram = new TownRailVehicle(vehicles.Count, line, way, 0f, TramSpeed, 3, 10f, 0.6f, TownMap.Hex(0xf2c12e));
                    var share = (k / 2 + 0.25f + 0.2f * random.NextSingle()) / (trams / 2f);
                    var along = tram.Length + 30f + share * (line.Length - 2f * tram.Length - 60f);
                    tram.Head = way > 0 ? along : line.Length - along;
                    vehicles.Add(tram);
                }
            }
            else
            {
                var train = new TownRailVehicle(vehicles.Count, line, 1, 0f, TrainSpeed, 5, 20f, 1f, TownMap.Hex(0x2e6b4a)) { Active = false, Dwell = 8f + random.NextSingle() * 10f };
                vehicles.Add(train);
            }
        }
    }

    public TownMap Town { get; }

    public IReadOnlyList<TownRailVehicle> Vehicles => vehicles;

    /// <summary>The trams and the trains out on their lines.</summary>
    public IEnumerable<TownRailVehicle> Active => vehicles.Where(vehicle => vehicle.Active);

    /// <summary>The cars of the trams and the trains as obstacles of the town.</summary>
    public IEnumerable<TownObstacle> Obstacles() => Active.SelectMany(vehicle => vehicle.Obstacles());

    /// <summary>Where along a tram line a tram running so crosses over after it turned: from, to (along the line).</summary>
    public static (float From, float To) Crossover(TownRailLine line, float tramLength, int way)
    {
        ArgumentNullException.ThrowIfNull(line);
        return way > 0 ? (tramLength + 2f, tramLength + 2f + CrossoverLength) : (line.Length - tramLength - 2f - CrossoverLength, line.Length - tramLength - 2f);
    }

    /// <summary>The light of a crossing now: a level crossing's lamps (a tram's crossing has none).</summary>
    public TownCrossingLight LightOf(TownRailCrossing crossing)
    {
        ArgumentNullException.ThrowIfNull(crossing);
        return crossing.Line.Kind == TownRailKind.Tram ? TownCrossingLight.Off
            : !float.IsNaN(redSince[crossing.Number]) || barriers[crossing.Number] > 0f ? TownCrossingLight.Red : TownCrossingLight.White;
    }

    /// <summary>Whether the lamp of a level crossing is lit now: the red ones in turns (0 left, 1 right), the white one slowly.</summary>
    public bool Lit(TownRailCrossing crossing, int lamp)
    {
        ArgumentNullException.ThrowIfNull(crossing);
        return LightOf(crossing) switch
        {
            TownCrossingLight.Red => (time * 1.2f % 1f < 0.5f) == (lamp == 0),
            TownCrossingLight.White => time * 0.6f % 1f < 0.5f,
            _ => false
        };
    }

    /// <summary>How far a level crossing's barriers are down: 0 up, 1 down.</summary>
    public float BarrierOf(TownRailCrossing crossing)
    {
        ArgumentNullException.ThrowIfNull(crossing);
        return barriers[crossing.Number];
    }

    /// <summary>The tram nearest to reaching a crossing (or on it), and the seconds until its front is there (0 on it); null when none comes soon.</summary>
    public (TownRailVehicle Tram, float Seconds)? TramComing(TownRailCrossing crossing, float within = 12f)
    {
        ArgumentNullException.ThrowIfNull(crossing);
        (TownRailVehicle, float)? best = null;
        foreach (var tram in vehicles.Where(vehicle => vehicle.Line == crossing.Line && vehicle.Active))
        {
            var toFront = (crossing.Along - tram.Head) * tram.Way;
            var toTail = (crossing.Along - tram.Tail) * tram.Way;
            var half = crossing.Line.HalfWidth + 2f;
            float seconds;
            if (toFront < half && toTail > -half)
            {
                seconds = 0f;
            }
            else if (toFront >= half && tram.Dwell <= 0f)
            {
                seconds = (toFront - half) / MathF.Max(2f, tram.Speed);
            }
            else
            {
                continue;
            }

            if (seconds <= within && (best is null || seconds < best.Value.Item2))
            {
                best = (tram, seconds);
            }
        }

        return best;
    }

    /// <summary>
    /// Whether the drivers must keep off a crossing now: a level crossing whose lamps are red, a tram's crossing with a
    /// tram on it or coming within a few seconds.
    /// </summary>
    public bool Closed(TownRailCrossing crossing)
    {
        ArgumentNullException.ThrowIfNull(crossing);
        return crossing.Line.Kind == TownRailKind.Train ? LightOf(crossing) == TownCrossingLight.Red : TramComing(crossing, 7f) is not null;
    }

    /// <summary>
    /// The metres from a driver (a place and a heading on the road) to the stop line of the nearest closed crossing
    /// ahead, within a reach; null when none is closed there.
    /// </summary>
    public float? StopAhead(Vector2 position, Vector2 heading, float reach = 45f)
    {
        float? best = null;
        foreach (var line in Town.RailLines)
        {
            foreach (var crossing in line.Crossings)
            {
                if (Vector2.DistanceSquared(crossing.Point, position) > (reach + 20f) * (reach + 20f) || crossing.ToStopLine(position, heading) is not { } ahead)
                {
                    continue;
                }

                // Past the stop line it clears the crossing rather than stop on it.
                if (ahead >= -0.5f && ahead < reach && Closed(crossing) && (best is null || ahead < best))
                {
                    best = MathF.Max(0f, ahead);
                }
            }
        }

        return best;
    }

    /// <summary>One step: the vehicles of the town that a tram must not run into (the cars, the player's).</summary>
    public void Step(float seconds, IReadOnlyList<TownObstacle> obstacles)
    {
        ArgumentNullException.ThrowIfNull(obstacles);
        time += seconds;
        foreach (var vehicle in vehicles)
        {
            if (vehicle.Kind == TownRailKind.Tram)
            {
                StepTram(vehicle, seconds, obstacles);
            }
            else
            {
                StepTrain(vehicle, seconds);
            }
        }

        StepCrossings(seconds);
    }

    private void StepTram(TownRailVehicle tram, float seconds, IReadOnlyList<TownObstacle> obstacles)
    {
        var line = tram.Line;
        var before = tram.Speed;
        if (tram.Dwell > 0f)
        {
            tram.Dwell -= seconds;
            tram.Speed = 0f;
            tram.Warning = false;
            tram.Braking = true;
            if (tram.Dwell <= 0f)
            {
                // It turns back: its rear is its front now.
                tram.Head = tram.Tail;
                tram.Way = -tram.Way;
            }

            return;
        }

        // Its terminus ahead, and anything on its track.
        var end = tram.Way > 0 ? line.Length - 1f : 1f;
        var room = (end - tram.Head) * tram.Way;
        var allow = MathF.Min(TramSpeed, MathF.Sqrt(2f * TramBrake * MathF.Max(0f, room)));
        var blocked = Blocked(tram, obstacles);
        tram.Warning = blocked is < 40f;
        if (blocked is { } gap)
        {
            allow = MathF.Min(allow, MathF.Sqrt(2f * TramHardBrake * MathF.Max(0f, gap - 2.5f)));
        }

        tram.Speed = MathF.Max(0f, MathF.Min(allow, tram.Speed + TramAcceleration * seconds));
        tram.Braking = tram.Speed < before - 0.01f || tram.Speed < 0.1f;
        tram.Head += tram.Way * tram.Speed * seconds;
        if (room < 0.3f && tram.Speed < 0.2f)
        {
            tram.Dwell = TerminusDwell;
        }
    }

    // The metres from a tram's front to the nearest thing on its track ahead, within its sight; null when it is clear.
    private float? Blocked(TownRailVehicle tram, IReadOnlyList<TownObstacle> obstacles)
    {
        const float sight = 45f;
        var line = tram.Line;
        float? best = null;
        void Check(Vector2 point)
        {
            var (along, across) = line.FrameOf(point);
            var ahead = (along - tram.Head) * tram.Way;
            if (ahead > 0f && ahead < sight && MathF.Abs(across - tram.TrackAt(along)) < tram.Width / 2f + 0.4f && (best is null || ahead < best))
            {
                best = ahead;
            }
        }

        foreach (var obstacle in obstacles.Concat(vehicles.Where(other => other != tram && other.Line == line && other.Active).SelectMany(other => other.Obstacles())))
        {
            if (Vector2.DistanceSquared(obstacle.Position, line.PointAt(tram.Head, 0f)) > (sight + 20f) * (sight + 20f))
            {
                continue;
            }

            var along = obstacle.Heading * (obstacle.Length / 2f);
            var side = TownMap.RightOf(obstacle.Heading) * (obstacle.Width / 2f);
            Check(obstacle.Position);
            Check(obstacle.Position + along + side);
            Check(obstacle.Position + along - side);
            Check(obstacle.Position - along + side);
            Check(obstacle.Position - along - side);
        }

        return best;
    }

    private void StepTrain(TownRailVehicle train, float seconds)
    {
        var line = train.Line;
        if (line.Crossings.Count == 0)
        {
            train.Active = false;
            return;
        }

        var first = line.Crossings.Min(crossing => crossing.Along);
        var last = line.Crossings.Max(crossing => crossing.Along);
        if (!train.Active)
        {
            train.Dwell -= seconds;
            if (train.Dwell <= 0f)
            {
                // From either end, at its speed, far out of sight.
                train.Way = random.Next() < 0.5 ? 1 : -1;
                train.Head = train.Way > 0 ? MathF.Max(0f, first - TrainReach) : MathF.Min(line.Length, last + TrainReach);
                train.Speed = TrainSpeed;
                train.Active = true;
            }

            return;
        }

        train.Head += train.Way * train.Speed * seconds;
        train.Braking = false;

        // Its horn a little before each crossing.
        train.Warning = line.Crossings.Any(crossing => (crossing.Along - train.Head) * train.Way is > 120f and < 220f);
        var beyond = train.Way > 0 ? train.Tail > MathF.Min(line.Length, last + TrainReach) : train.Tail < MathF.Max(0f, first - TrainReach);
        if (beyond)
        {
            train.Active = false;
            train.Warning = false;
            train.Dwell = 15f + random.NextSingle() * 25f;
        }
    }

    // The level crossings: red from the warning time before the train until its tail has passed; the barriers come
    // down a little after the lamps start, and go up when the train has passed (the lamps blink until they are up).
    private void StepCrossings(float seconds)
    {
        foreach (var line in Town.RailLines.Where(line => line.Kind == TownRailKind.Train))
        {
            foreach (var crossing in line.Crossings)
            {
                var n = crossing.Number;
                var train = vehicles.FirstOrDefault(vehicle => vehicle.Line == line && vehicle.Active);
                var coming = train is not null &&
                    (crossing.Along - train.Head) * train.Way < WarningSeconds * train.Speed &&
                    (crossing.Along - train.Tail) * train.Way > -(crossing.Line.HalfWidth + 3f);
                if (coming && float.IsNaN(redSince[n]))
                {
                    redSince[n] = time;
                }
                else if (!coming && !float.IsNaN(redSince[n]))
                {
                    redSince[n] = float.NaN;
                    clearSince[n] = time;
                }

                var down = !float.IsNaN(redSince[n]) && time - redSince[n] > BarrierDelay;
                barriers[n] = Math.Clamp(barriers[n] + (down ? 1f : -1f) * seconds / BarrierSeconds, 0f, 1f);
            }
        }
    }
}

using System.Drawing;
using System.Numerics;

namespace Mtf.Games.Town;

/// <summary>
/// A car at a crossroads as the others see it: the arm it arrives by, the arm it leaves by, whether it is already in
/// the crossroads, and its distance to the stop line.
/// </summary>
public sealed class TownContender(TownJunction junction, int arm, int exit, bool inside, float distance)
{
    public TownJunction Junction { get; } = junction;

    public int Arm { get; } = arm;

    public int Exit { get; } = exit;

    public TownTurn Turn => Junction.TurnOf(Arm, Exit);

    public bool Inside { get; set; } = inside;

    public float Distance { get; set; } = distance;

    /// <summary>The player's (or a played unit's) car.</summary>
    public bool Player { get; init; }

    public float Speed { get; init; }

    /// <summary>Its place, given in the roundabout only.</summary>
    public TownPose? Pose { get; init; }

    public TownTrafficCar? Car { get; init; }

    public TownMove Move => new(Arm, Exit);
}

/// <summary>
/// Something a traffic car must not drive into: another car, the player's car, a rescue unit. A vehicle not of the
/// traffic that has stood still for <paramref name="Standing"/> seconds may be gone round, sooner with its hazard lights on.
/// </summary>
public readonly record struct TownObstacle(Vector2 Position, Vector2 Heading, float Length, float Width, bool Traffic, float Standing = 0f, bool Hazard = false);

/// <summary>
/// A car of the town's traffic: it follows the lane of its street to the next crossroads, waits there for its turn
/// and goes on along its way through the crossroads to the next street.
/// </summary>
public sealed class TownTrafficCar
{
    internal TownTrafficCar(int id, Color paint, bool bus = false, TownVehicleKind kind = TownVehicleKind.Car)
    {
        Id = id;
        Bus = bus;
        Kind = bus ? TownVehicleKind.Bus : kind;
        if (bus)
        {
            Paint = TownMap.Hex(0x1e5aa8);
            (Length, Width) = (10f, 2.5f);
            return;
        }

        if (kind is TownVehicleKind.PoliceCar or TownVehicleKind.Ambulance)
        {
            // A police car or an ambulance of the town: white, the size of the rescue game's.
            var spec = kind == TownVehicleKind.PoliceCar ? TownVehicleSpec.PoliceCar : TownVehicleSpec.Ambulance;
            Model = kind == TownVehicleKind.PoliceCar ? TownCarModel.Sedan : TownCarModel.Van;
            Paint = Color.White;
            (Length, Width) = (spec.Length, spec.Width);
            return;
        }

        // Mostly saloons and hatchbacks, some estates and vans, now and then a taxi.
        Model = id % 11 == 5 ? TownCarModel.Taxi : Models[id % Models.Length];
        Paint = Model == TownCarModel.Taxi ? TownMap.Hex(0xf2c230) : paint;
        (Length, Width) = SizeOf(Model);
    }

    private static readonly TownCarModel[] Models =
        [TownCarModel.Sedan, TownCarModel.Hatchback, TownCarModel.Estate, TownCarModel.Sedan, TownCarModel.Suv, TownCarModel.Hatchback,
            TownCarModel.Van, TownCarModel.Sedan, TownCarModel.Pickup, TownCarModel.Hatchback, TownCarModel.Coupe];

    /// <summary>The length and the width of a body.</summary>
    public static (float Length, float Width) SizeOf(TownCarModel model) => model switch
    {
        TownCarModel.Hatchback => (3.9f, 1.74f),
        TownCarModel.Estate => (4.7f, 1.82f),
        TownCarModel.Van => (5f, 1.95f),
        TownCarModel.Suv => (4.6f, 1.9f),
        TownCarModel.Pickup => (5.2f, 1.9f),
        TownCarModel.Coupe => (4.3f, 1.85f),
        _ => (4.5f, 1.8f)
    };

    public TownCarModel Model { get; }

    /// <summary>A car, a bus, a police car or an ambulance.</summary>
    public TownVehicleKind Kind { get; }

    /// <summary>A police car or an ambulance.</summary>
    public bool Service => Kind is TownVehicleKind.PoliceCar or TownVehicleKind.Ambulance;

    /// <summary>
    /// A police car or an ambulance on a call: its blue lights and siren are on (KRESZ 50. §). It may break the rules
    /// (faster, through a red light, a police car into a one-way street the wrong way), and everyone gives way to it:
    /// the cars pull over to their right and stop until it has passed. Without them it is a car like any other.
    /// </summary>
    public bool Siren { get; internal set; }

    /// <summary>
    /// A driver who does not keep every rule: faster than the limit, through a STOP sign without stopping, on amber,
    /// and at some crossroads without giving way. The player must look out for it.
    /// </summary>
    public bool Reckless { get; internal set; }

    // The seconds until a service car's call starts or ends.
    internal float Call { get; set; }

    /// <summary>A city bus: it circles the edge of the town and stops at the bays.</summary>
    public bool Bus { get; }

    /// <summary>Where along its lane a bus stops at the bay of its street, or null.</summary>
    public float? Bay { get; internal set; }

    /// <summary>The seconds a bus has stood at its bay.</summary>
    public float Dwell { get; internal set; }

    /// <summary>A bus pulls out of its bay.</summary>
    public bool Depart { get; internal set; }

    /// <summary>A bus has stood at its bay and pulls out (or signals that it will).</summary>
    public bool Leaving => Bay is { } bay && Path is null && Dwell >= TownTraffic.BusDwell && Distance < bay + TownTraffic.BayRamp;

    /// <summary>
    /// The indicator, -1 left, 1 right, 0 off: a bus pulling out of its bay left, one pulling in right; a car about to
    /// turn shows its turn, in the roundabout the right one before it leaves.
    /// </summary>
    public int Indicator
    {
        get
        {
            if (Leaving)
            {
                return -1;
            }

            if (Bay is { } bay && Path is null && Distance < bay && bay - Distance < 24f && Dwell == 0f)
            {
                return 1;
            }

            // Going round a standing vehicle: left to pull out, right to get back.
            if (Path is null && Passing is { } pass)
            {
                return Distance < pass.From + TownTraffic.PassRamp * 0.6f ? -1 : Distance > pass.To - 4f ? 1 : 0;
            }

            if (Junction.Round)
            {
                return Path is not null && TownPath.Length(Path) - PathDistance < 14f ? 1 : 0;
            }

            if (Path is not null || TownPath.Length(Lane) - Distance < 30f)
            {
                return Turn switch { TownTurn.Left => -1, TownTurn.Right => 1, _ => 0 };
            }

            return 0;
        }
    }

    public int Id { get; }

    public Color Paint { get; }

    public float Length { get; }

    public float Width { get; }

    public TownStreet Street { get; internal set; } = null!;

    public IReadOnlyList<Vector2> Lane { get; internal set; } = [];

    /// <summary>The tight bends of the lane: the metres along it and the speed each may be taken with.</summary>
    internal IReadOnlyList<(float At, float Speed)> Slow { get; set; } = [];

    /// <summary>The metres driven along the lane.</summary>
    public float Distance { get; internal set; }

    /// <summary>The crossroads it drives toward.</summary>
    public TownJunction Junction { get; internal set; } = null!;

    /// <summary>The arm of <see cref="Junction"/> it arrives by.</summary>
    public int Arm { get; internal set; }

    /// <summary>The arm of <see cref="Junction"/> it leaves by.</summary>
    public int Exit { get; internal set; }

    /// <summary>Its turn there, as its indicator tells it.</summary>
    public TownTurn Turn => Junction.TurnOf(Arm, Exit);

    /// <summary>Its way through the crossroads while it is in one, or null.</summary>
    public IReadOnlyList<Vector2>? Path { get; internal set; }

    public float PathDistance { get; internal set; }

    /// <summary>Metres per second.</summary>
    public float Speed { get; internal set; }

    public bool Braking { get; internal set; }

    /// <summary>It may enter the crossroads ahead.</summary>
    public bool Cleared { get; internal set; }

    /// <summary>The seconds it has stood at the stop line.</summary>
    public float Waited { get; internal set; }

    /// <summary>It stops for a unit with a siren.</summary>
    public bool Hold { get; set; }

    /// <summary>The metres it has pulled over to the right.</summary>
    public float Aside { get; set; }

    /// <summary>The seconds it stands after it was hit.</summary>
    public float Stunned { get; set; }

    /// <summary>
    /// Where along its lane it goes round a vehicle standing in it (KRESZ: kikerülés): out to the other half from
    /// <c>From</c>, back from <c>To</c>; null while it keeps its lane.
    /// </summary>
    public (float From, float To)? Passing { get; internal set; }

    /// <summary>How far to the left of its lane it drives now, going round a standing vehicle.</summary>
    public float Swerve => Path is null && Passing is { } pass ? TownTraffic.SwerveAt(pass, Distance) : 0f;

    /// <summary>It flashes its headlamps at a vehicle standing in its way.</summary>
    public bool Flash { get; internal set; }

    /// <summary>The seconds its horn still sounds.</summary>
    public float Horn { get; internal set; }

    /// <summary>True in the step its horn starts to sound.</summary>
    public bool Honks { get; internal set; }

    /// <summary>The seconds it has waited behind a vehicle standing in its lane.</summary>
    public float Held { get; internal set; }

    internal float HonkedAt { get; set; }

    internal float Blocked { get; set; }

    internal float Ghost { get; set; }

    /// <summary>Where the car is, with its heading.</summary>
    public TownPose Pose
    {
        get
        {
            var pose = Path is not null ? TownPath.Along(Path, PathDistance) : Round(InBay(TownPath.Along(Lane, Distance)));
            return Aside == 0f ? pose : pose with { Position = pose.Position + TownMap.RightOf(pose.Heading) * Aside };
        }
    }

    // A bus near its bay moves over to it along a smooth step, turned along the step's slope.
    private TownPose InBay(TownPose pose)
    {
        if (Bay is not { } bay)
        {
            return pose;
        }

        var u = MathF.Max(0f, 1f - MathF.Abs(Distance - bay) / TownTraffic.BayRamp);
        var side = TownTraffic.BayShift * u * u * (3f - 2f * u);
        var slope = 6f * TownTraffic.BayShift * u * (1f - u) * MathF.Sign(bay - Distance) / TownTraffic.BayRamp;
        var right = TownMap.RightOf(pose.Heading);
        return new TownPose(pose.Position + right * side, Vector2.Normalize(pose.Heading + right * slope));
    }

    // Going round a standing vehicle it moves to the left along a smooth step, turned along the step's slope.
    private TownPose Round(TownPose pose)
    {
        if (Passing is not { } pass)
        {
            return pose;
        }

        var swerve = TownTraffic.SwerveAt(pass, Distance);
        var slope = (TownTraffic.SwerveAt(pass, Distance + 0.25f) - TownTraffic.SwerveAt(pass, Distance - 0.25f)) / 0.5f;
        var right = TownMap.RightOf(pose.Heading);
        return new TownPose(pose.Position - right * swerve, Vector2.Normalize(pose.Heading - right * slope));
    }

    /// <summary>The place the lane puts it, without pulling over.</summary>
    public TownPose LanePose => Path is not null ? TownPath.Along(Path, PathDistance) : TownPath.Along(Lane, Distance);

    public TownObstacle Obstacle
    {
        get
        {
            var pose = Pose;
            return new TownObstacle(pose.Position, pose.Heading, Length, Width, true);
        }
    }

    public TownContender Contender() => new(Junction, Arm, Exit, Path is not null || Cleared,
        Path is not null ? 0f : TownPath.Length(Lane) - Distance)
    {
        Speed = Speed,
        Pose = Path is not null && Junction.Round ? Pose : null,
        Car = this
    };
}

/// <summary>
/// The traffic of the town (ported from the browser version): lane following, the speed limits, a gap to the car
/// ahead, the stop lines, the zebra, and a lawful turn at every crossroads given by the right of way
/// (<see cref="TownPriority"/>), the lights and the roundabout.
/// </summary>
public sealed class TownTraffic
{
    private const float Gap = 9f;
    private const float BrakeRate = 4f;
    private const float Acceleration = 2f;
    private const float TurnSpeed = 7f;
    private const float RingSpeed = 5.5f;
    private const float Near = 22f;
    private const float StopWait = 1f;
    private const float Deadlock = 3f;

    /// <summary>The seconds a bus stands at its bay with its doors open, before it signals.</summary>
    public const float BusDwell = 5f;

    /// <summary>The seconds it signals before it pulls out.</summary>
    public const float BusBlink = 3f;

    /// <summary>The metres over which a bus moves into its bay and out of it.</summary>
    public const float BayRamp = 15f;

    /// <summary>How far to the right of its lane a bus stands in its bay.</summary>
    public const float BayShift = 3.2f;

    /// <summary>The metres over which a car going round a standing vehicle moves out to the other half, and back.</summary>
    public const float PassRamp = 7f;

    // How far to the left a car going round moves: to the middle of the other half.
    private const float PassWidth = 2f * TownMap.Lane;

    // How far ahead the other half must be free of oncoming vehicles, beyond the way round.
    private const float Oncoming = 80f;

    // The seconds a vehicle must have stood before the traffic goes round it: a while (it may wait for something), soon
    // with its hazard lights on.
    private const float Patience = 4f;
    private const float HazardPatience = 1f;

    // Waiting behind it: the headlamps flashed now and then, and, at one standing in the lane, the horn.
    private const float FlashAfter = 3f;
    private const float FlashEvery = 3f;
    private const float HonkAfter = 6f;
    private const float HonkEvery = 5f;
    private const float HonkSeconds = 0.5f;

    // Giving way to a car on a call: the reach of its siren, the room in front of it it needs, how far the others
    // pull over; how far it drives toward the middle line itself, and how much faster than the limit it goes.
    private const float SirenReach = 45f;
    private const float InWay = 14f;
    private const float PullOver = 1.6f;
    private const float SirenAside = -1.5f;
    private const float SirenOver = 20f;
    private const float RecklessOver = 15f;

    private static readonly Color[] Paints =
    [
        TownMap.Hex(0x2f6fb5), TownMap.Hex(0xd9d9d9), TownMap.Hex(0x3b3b3b), TownMap.Hex(0x9c2a2a), TownMap.Hex(0x2e7d4f),
        TownMap.Hex(0xe0b33a), TownMap.Hex(0x6d4c9e), TownMap.Hex(0x8a8f96), TownMap.Hex(0xf2f2f2), TownMap.Hex(0x1f3550)
    ];

    private readonly List<TownTrafficCar> cars = [];
    private readonly TownRandom random;

    /// <summary>
    /// The traffic of <paramref name="count"/> cars on random lanes, none within <paramref name="keepAway"/> metres of
    /// <paramref name="away"/> (the player's start), none on another.
    /// </summary>
    public TownTraffic(TownMap town, int count, TownRandom random, Vector2? away = null, float keepAway = 14f, Func<TownTrafficCar, bool>? accept = null, bool buses = true)
    {
        ArgumentNullException.ThrowIfNull(town);
        ArgumentNullException.ThrowIfNull(random);
        Town = town;
        this.random = random;

        // Two buses first, one at a stop of each edge (the north one at its bay), going round.
        foreach (var way in buses ? (ReadOnlySpan<int>)[-1, 1] : [])
        {
            if (cars.Count >= count || town.Streets.FirstOrDefault(street => street.Stop == way) is not { } stop)
            {
                break;
            }

            var bus = new TownTrafficCar(cars.Count, Color.Empty, true);
            var from = way == 1 ? stop.From : stop.To;
            EnterLane(bus, from, from.ArmTo(stop));
            bus.Distance = way == -1 ? bus.Bay ?? 5f : 5f;
            cars.Add(bus);
        }

        for (var tries = 0; cars.Count < count && tries < count * 20; tries++)
        {
            var car = new TownTrafficCar(cars.Count, Paints[cars.Count % Paints.Length]);
            if (Seat(car, away, keepAway) && (accept is null || accept(car)))
            {
                cars.Add(car);
            }
        }
    }

    public TownMap Town { get; }

    public IReadOnlyList<TownTrafficCar> Cars => cars;

    /// <summary>The trams and the trains: the cars stop before a closed crossing of theirs (none when null).</summary>
    public TownRailTraffic? Rails { get; set; }

    /// <summary>The seconds of the traffic: the lights go by it.</summary>
    public float Time { get; private set; }

    /// <summary>
    /// One step. The contenders are the cars of the players at the crossroads, the obstacles every car the traffic
    /// must not drive into (the traffic's own ones are added here).
    /// </summary>
    public void Step(float seconds, IReadOnlyList<TownContender> players, IReadOnlyList<TownObstacle> obstacles, TownCrossing? zebra = null)
    {
        ArgumentNullException.ThrowIfNull(players);
        ArgumentNullException.ThrowIfNull(obstacles);
        Time += seconds;
        // (only a traffic with its own police car and ambulance: the rescue game moves the cars aside for its units itself)
        Calls(seconds);
        if (services && (cars.Any(car => car.Siren) || sirensBefore))
        {
            GiveWayToSirens(seconds);
        }

        var others = cars.Select(car => car.Contender()).ToList();
        others.AddRange(players);
        var all = cars.Select(car => car.Obstacle).ToList();
        all.AddRange(obstacles);
        foreach (var car in cars)
        {
            var before = car.Speed;
            if (car.Stunned > 0f)
            {
                car.Stunned -= seconds;
                car.Speed = 0f;
                continue;
            }

            var limit = (car.Street.Limit + (car.Siren ? SirenOver : car.Reckless ? RecklessOver : 0f)) / 3.6f;
            var allow = car.Path is not null ? MathF.Min(limit, car.Junction.Round || car.Bus ? RingSpeed : TurnSpeed) : MathF.Min(limit, BusLimit(car, seconds, obstacles));
            if (car.Hold)
            {
                allow = MathF.Max(0f, car.Speed - 2f * BrakeRate * seconds);
            }

            if (car.Path is null)
            {
                Consider(car, all, others, zebra, seconds);
                allow = MathF.Min(MathF.Min(allow, BendLimit(car)), AllowOnLane(car, others, zebra, seconds));
            }

            allow = MathF.Min(allow, AllowAhead(car, all, seconds));
            car.Speed = MathF.Max(0f, MathF.Min(allow, car.Speed + Acceleration * seconds));
            car.Braking = car.Speed < before - 0.01f || (car.Speed < 0.1f && allow < 0.1f);
            Move(car, seconds);
        }
    }

    /// <summary>
    /// How far ahead of a driver (a place and a heading) a bus pulling out of its bay is, along its lane; null when it
    /// does not pull out, or the driver is not behind it on its road (or alongside it).
    /// </summary>
    public static float? BehindBus(TownTrafficCar bus, Vector2 position, Vector2 heading)
    {
        ArgumentNullException.ThrowIfNull(bus);
        if (!bus.Leaving)
        {
            return null;
        }

        var lane = TownPath.Along(bus.Lane, bus.Distance);
        var offset = lane.Position - position;
        if (Vector2.Dot(heading, lane.Heading) < 0.65f || MathF.Abs(offset.X * lane.Heading.Y - offset.Y * lane.Heading.X) > 5.2f)
        {
            return null;
        }

        return Vector2.Dot(offset, lane.Heading);
    }

    // A bus slows to its bay, stands there with its doors open, signals, and pulls out when nobody is beside it.
    private static float BusLimit(TownTrafficCar car, float seconds, IReadOnlyList<TownObstacle> drivers)
    {
        if (car.Bay is not { } bay || car.Depart)
        {
            return float.MaxValue;
        }

        var ahead = bay - car.Distance;
        if (ahead > 0.04f)
        {
            return MathF.Sqrt(5f * ahead);
        }

        car.Dwell += seconds;
        var close = drivers.Any(driver => !driver.Traffic && BehindBus(car, driver.Position, driver.Heading) is { } gap && gap is >= -7f and <= 7f);
        if (car.Dwell >= BusDwell + BusBlink && !close)
        {
            car.Depart = true;
        }

        return 0f;
    }

    // The tight bends of the lane ahead (a hairpin): each no faster than it can be taken, slowing down for it in time.
    private static float BendLimit(TownTrafficCar car)
    {
        var allow = float.MaxValue;
        foreach (var (at, speed) in car.Slow)
        {
            var ahead = at - car.Distance;
            if (ahead is > -3f and < 60f)
            {
                allow = MathF.Min(allow, MathF.Sqrt(speed * speed + BrakeRate * MathF.Max(0f, ahead)));
            }
        }

        return allow;
    }

    /// <summary>The car near a point within a distance, or null.</summary>
    public TownTrafficCar? CarNear(Vector2 point, float distance) =>
        cars.Where(car => Vector2.Distance(car.Pose.Position, point) < distance).MinBy(car => Vector2.Distance(car.Pose.Position, point));

    private float AllowOnLane(TownTrafficCar car, List<TownContender> others, TownCrossing? zebra, float seconds)
    {
        var allow = float.MaxValue;
        var length = TownPath.Length(car.Lane);
        var lead = float.MaxValue;
        foreach (var other in others)
        {
            if (other.Player && car.Passing is { } pass && length - other.Distance > pass.From - 1f && length - other.Distance < pass.To + 1f)
            {
                // The vehicle it goes round.
                continue;
            }

            // (a car on a call goes past the cars that pulled over for it)
            if (other.Junction == car.Junction && other.Arm == car.Arm && !other.Inside && other.Car != car && other.Distance < length - car.Distance &&
                !(car.Siren && other.Car?.Hold == true))
            {
                lead = MathF.Min(lead, length - car.Distance - other.Distance);
            }
        }

        if (lead < float.MaxValue)
        {
            allow = MathF.Min(allow, MathF.Sqrt(2f * BrakeRate * MathF.Max(0f, lead - Gap - (car.Bus ? 3f : 0f))));
        }

        if (zebra is not null && car.Street == zebra.Street)
        {
            var pose = car.LanePose;
            if (zebra.ToCrossing(pose.Position, pose.Heading) is { } ahead && ahead > 1f && ahead < 20f && zebra.BlockedFor(pose.Position, car.Width))
            {
                allow = MathF.Min(allow, MathF.Sqrt(2f * BrakeRate * MathF.Max(0f, ahead - 3.5f)));
            }
        }

        // A level crossing with its lamps red, a tram coming to its crossing: stop at the line before it.
        if (Rails?.StopAhead(car.LanePose.Position, car.LanePose.Heading) is { } toCrossing)
        {
            allow = MathF.Min(allow, MathF.Sqrt(2f * BrakeRate * MathF.Max(0f, toCrossing - 0.5f)));
        }

        var toLine = length - car.Distance;
        if (toLine < 1f && car.Speed < 0.3f)
        {
            car.Waited += seconds;
        }

        if (!car.Cleared)
        {
            var mine = others.First(other => other.Car == car);
            if (toLine < 1.5f && MayGo(car, others.Where(other => other.Car != car), Time))
            {
                // The others of this step see it going: two may not start together.
                car.Cleared = true;
                mine.Inside = true;
                mine.Distance = 0f;
            }
            else
            {
                allow = MathF.Min(allow, MathF.Sqrt(2f * BrakeRate * MathF.Max(0f, toLine - 0.5f)));
            }
        }

        return allow;
    }

    // Nothing in the way just ahead: a car standing in the crossroads, the player's car anywhere.
    private static float AllowAhead(TownTrafficCar car, List<TownObstacle> obstacles, float seconds)
    {
        var pose = car.Pose;
        var allow = float.MaxValue;
        var byTraffic = false;
        foreach (var other in obstacles)
        {
            if ((other.Traffic && car.Ghost > 0f) || (!other.Traffic && GoesRound(car, other.Position)))
            {
                continue;
            }

            var relative = other.Position - pose.Position;
            var ahead = Vector2.Dot(relative, pose.Heading);
            if (ahead <= 0.1f || ahead > 18f)
            {
                continue;
            }

            var across = MathF.Abs(relative.X * pose.Heading.Y - relative.Y * pose.Heading.X);
            if (across > (other.Width + car.Width) / 2f + 0.5f)
            {
                continue;
            }

            var room = ahead - (other.Length + car.Length) / 2f - 1.5f;
            var speed = MathF.Sqrt(2f * BrakeRate * MathF.Max(0f, room));
            if (speed < allow)
            {
                allow = speed;
                byTraffic = other.Traffic;
            }
        }

        // Two cars of the traffic waiting for each other for ever: the one that waited long enough slips by.
        car.Ghost = MathF.Max(0f, car.Ghost - seconds);
        car.Blocked = allow < 0.2f && byTraffic && (car.Path is not null || car.Passing is not null) ? car.Blocked + seconds : 0f;
        if (car.Blocked > 5f)
        {
            car.Ghost = 1.5f;
            car.Blocked = 0f;
        }

        return allow;
    }

    private void Move(TownTrafficCar car, float seconds)
    {
        if (car.Path is not null)
        {
            car.PathDistance += car.Speed * seconds;
            if (car.PathDistance >= TownPath.Length(car.Path))
            {
                EnterLane(car, car.Junction, car.Exit);
                car.Cleared = false;
            }
        }
        else
        {
            car.Distance += car.Speed * seconds;
            if (car.Cleared && car.Distance >= TownPath.Length(car.Lane) - 0.2f)
            {
                car.Path = car.Junction.PathOf(car.Arm, car.Exit);
                car.PathDistance = 0f;
            }
        }
    }

    /// <summary>How far to the left of its lane a car going round a standing vehicle is at a place along the lane.</summary>
    public static float SwerveAt((float From, float To) pass, float distance)
    {
        static float Smooth(float u)
        {
            u = Math.Clamp(u, 0f, 1f);
            return u * u * (3f - 2f * u);
        }

        return PassWidth * MathF.Min(Smooth((distance - pass.From) / PassRamp), Smooth((pass.To + PassRamp - distance) / PassRamp));
    }

    // Where a point is for a car on its lane: the metres ahead of it along the lane (round its bends) and the metres to
    // the right of the lane.
    private static (float Ahead, float Right) Offset(TownTrafficCar car, TownPose lane, Vector2 point)
    {
        if (car.Lane.Count <= 2)
        {
            var relative = point - lane.Position;
            return (Vector2.Dot(relative, lane.Heading), Vector2.Dot(relative, TownMap.RightOf(lane.Heading)));
        }

        if (Vector2.DistanceSquared(point, lane.Position) > 200f * 200f)
        {
            return (float.MaxValue, float.MaxValue);
        }

        var (along, side) = TownPath.Locate(car.Lane, point);
        return (along - car.Distance, side);
    }

    // Whether a car going round a vehicle has that point (the vehicle) beside its way round.
    private static bool GoesRound(TownTrafficCar car, Vector2 point)
    {
        if (car.Path is not null || car.Passing is not { } pass)
        {
            return false;
        }

        var (ahead, right) = Offset(car, car.LanePose, point);
        var along = car.Distance + ahead;
        return MathF.Abs(right) < 2.6f && along > pass.From - 1f && along < pass.To + 1f;
    }

    // A vehicle (not of the traffic) standing in the lane ahead: the car waits, flashes its headlamps now and then and,
    // at one standing in the lane without hazard lights, sounds its horn; and goes round it when it may.
    private static void Consider(TownTrafficCar car, List<TownObstacle> all, List<TownContender> others, TownCrossing? zebra, float seconds)
    {
        car.Flash = false;
        car.Honks = false;
        car.Horn = MathF.Max(0f, car.Horn - seconds);
        var length = TownPath.Length(car.Lane);
        var lane = car.LanePose;
        if (car.Passing is { } pass)
        {
            if (car.Distance > pass.To + PassRamp)
            {
                car.Passing = null;
            }
            else if (car.Distance > pass.To - 1f && car.Distance + 1f + PassRamp < length - 4f && all.Any(other => !other.Traffic && Beside(other)))
            {
                // The vehicle it went round has moved up beside it: it stays out until it is past.
                car.Passing = pass with { To = car.Distance + 1f };
            }

            return;
        }

        bool Beside(TownObstacle other)
        {
            var (along, aside) = Offset(car, lane, other.Position);
            return MathF.Abs(aside) < 2.6f && along > -(other.Length + car.Length) / 2f - 3f && along < (other.Length + car.Length) / 2f + 2f;
        }

        TownObstacle? first = null;
        var nearest = 30f;
        foreach (var other in all)
        {
            var (ahead, aside) = Offset(car, lane, other.Position);
            if (ahead > 0.1f && ahead < nearest && MathF.Abs(aside) < (other.Width + car.Width) / 2f + 0.5f)
            {
                first = other;
                nearest = ahead;
            }
        }

        if (car.Hold || first is not { Traffic: false, Standing: > 0.5f } standing)
        {
            car.Held = 0f;
            car.HonkedAt = 0f;
            return;
        }

        car.Held += car.Speed < 0.5f ? seconds : 0f;
        car.Flash = car.Held > FlashAfter && (car.Held - FlashAfter) % FlashEvery < 0.35f;
        var inLane = Offset(car, lane, standing.Position).Right < 0.7f;
        if (inLane && !standing.Hazard && car.Held > HonkAfter && car.Held - car.HonkedAt > HonkEvery)
        {
            car.HonkedAt = car.Held;
            car.Horn = HonkSeconds;
            car.Honks = true;
        }

        if (standing.Standing >= (standing.Hazard || car.Siren ? HazardPatience : Patience) && WayRound(car, standing, nearest, length, all, others, zebra) is { } way)
        {
            car.Passing = way;
            car.Held = 0f;
            car.HonkedAt = 0f;
            car.Flash = false;
        }
    }

    // The way round a standing vehicle ahead, or null when the car may not go round it now: a solid line (only a
    // vehicle with its hazard lights on, broken down, is gone round over it), too close behind it, not back in its lane well before the crossroads, its bus stop or the zebra
    // on the way, a queue in front of the vehicle (no room to get back), the other half not free far enough ahead, or a
    // car turning into this street from the crossroads ahead.
    private static (float From, float To)? WayRound(TownTrafficCar car, TownObstacle standing, float ahead, float length,
        List<TownObstacle> all, List<TownContender> others, TownCrossing? zebra)
    {
        var gap = ahead - (standing.Length + car.Length) / 2f;
        if ((car.Street.NoOvertaking && !standing.Hazard && !car.Siren) || gap < PassRamp * 0.55f)
        {
            return null;
        }

        var from = car.Distance + MathF.Max(0f, gap - PassRamp * 0.6f);
        var to = car.Distance + ahead + (standing.Length + car.Length) / 2f + 3f;
        var span = to + PassRamp - car.Distance;
        if (to + PassRamp > length - 6f || (car.Bay is { } bay && bay > car.Distance - BayRamp && bay < to + PassRamp + BayRamp))
        {
            return null;
        }

        var lane = car.LanePose;
        if (zebra is not null && car.Street == zebra.Street && zebra.ToCrossing(lane.Position, lane.Heading) is { } toZebra && toZebra > -3f && toZebra < span + 5f)
        {
            return null;
        }

        foreach (var other in all)
        {
            if (other.Equals(standing))
            {
                continue;
            }

            var (along, right) = Offset(car, lane, other.Position);
            if (along < -2f || along == float.MaxValue)
            {
                continue;
            }

            // (round a bend the other half runs along the lane: the way of the lane where the other vehicle is)
            var aside = -right;
            var facing = Vector2.Dot(other.Heading, car.Lane.Count <= 2 ? lane.Heading : TownPath.Along(car.Lane, car.Distance + along).Heading);

            if (facing > 0.3f && aside < 1.6f && aside > -4f && along > ahead && along < span + 10f)
            {
                return null;
            }

            if (aside >= 1.6f && aside < 8f && along < (facing < -0.3f ? span + Oncoming : span + 5f))
            {
                return null;
            }
        }

        foreach (var other in others)
        {
            if (other.Car != car && other.Junction == car.Junction && other.Arm != car.Arm && other.Exit == car.Arm &&
                (other.Inside || other.Distance < 45f))
            {
                return null;
            }
        }

        return (from, to);
    }

    /// <summary>
    /// Whether a car at its stop line may enter the crossroads: the cars inside must not be on a way that crosses its
    /// own; a red light waits; at a STOP sign it must first have stood still; then the first car of every other arm and
    /// it are put to the right of way, and it goes when it is in the first group. A deadlock is broken arm by arm.
    /// </summary>
    public static bool MayGo(TownTrafficCar car, IEnumerable<TownContender> others, float time)
    {
        ArgumentNullException.ThrowIfNull(car);
        ArgumentNullException.ThrowIfNull(others);
        var junction = car.Junction;
        var me = new TownMove(car.Arm, car.Exit);
        var here = others.Where(other => other.Junction == junction).ToList();

        // A car on a call goes first: the others wait for it (it waits for the ones already in its way).
        if (!car.Siren && here.Any(other => other.Car is { Siren: true } && other.Car != car && (other.Inside || other.Distance < 40f)))
        {
            return false;
        }

        if (junction.Round)
        {
            return TownRoundabout.EntryFree(junction, car.Arm, others);
        }

        if (car.Siren)
        {
            return !here.Any(other => other.Inside && other.Car != car && (TownPriority.Clash(junction, me, other.Move) || TownPriority.TooClose(junction, me, other.Move)));
        }

        // A reckless driver goes on amber too, and at a STOP sign does not stand still.
        if (junction.Lights && TownMap.LightOf(junction, car.Arm, time) is var light && light != TownLight.Green && !(car.Reckless && light == TownLight.Amber))
        {
            return false;
        }

        if (junction.ControlOf(car.Arm) == TownControl.Stop && car.Waited < StopWait && !car.Reckless)
        {
            return false;
        }

        // A bus takes the whole crossroads.
        if (here.Any(other => other.Inside && (car.Bus || other.Car?.Bus == true)))
        {
            return false;
        }
        if (here.Any(other => other.Inside && (TownPriority.Clash(junction, me, other.Move) || TownPriority.TooClose(junction, me, other.Move))))
        {
            return false;
        }

        var first = new Dictionary<int, TownContender>();
        foreach (var other in here)
        {
            if (!other.Inside && other.Distance < Near && other.Arm != car.Arm && (!first.TryGetValue(other.Arm, out var known) || other.Distance < known.Distance))
            {
                first[other.Arm] = other;
            }
        }

        if (first.Count == 0)
        {
            return true;
        }

        var moves = new List<TownMove> { me };
        moves.AddRange(first.Values.Select(other => other.Move));
        var steps = TownPriority.Order(junction, moves, TownPriority.ControlsOf(junction), TownPriority.GreenOf(junction, time));
        if (steps is null)
        {
            var rank = moves.Select(move => move.From).Order().ToList().IndexOf(car.Arm);
            return car.Waited > Deadlock * (1 + rank);
        }

        // At some crossroads a reckless driver does not give way: it goes when the others are not right at the line.
        if (car.Reckless && Pushes(car, junction) && !junction.Lights && first.Values.All(other => other.Distance > 6f))
        {
            return true;
        }

        return steps[0].Contains(0);
    }

    // The crossroads where a reckless driver forces its way: a third of them, the same ones for the same car.
    private static bool Pushes(TownTrafficCar car, TownJunction junction) => (car.Id * 31 + junction.Column * 7 + junction.Row * 13) % 3 == 0;

    /// <summary>
    /// A police car and an ambulance join the traffic: now and then they are called out, and drive with their blue
    /// lights and siren on for a while. Their first calls come after <paramref name="first"/> seconds and later.
    /// </summary>
    public TownTrafficCar AddService(TownVehicleKind kind, float first, Vector2? away = null, float keepAway = 14f)
    {
        if (kind is not (TownVehicleKind.PoliceCar or TownVehicleKind.Ambulance))
        {
            throw new ArgumentException("A police car or an ambulance.", nameof(kind));
        }

        var car = new TownTrafficCar(cars.Count, Color.White, false, kind) { Call = first };
        services = true;
        for (var tries = 0; tries < 200 && !Seat(car, away, keepAway); tries++)
        {
        }

        cars.Add(car);
        return car;
    }

    /// <summary>Every so many cars of the traffic (not a bus, not a police car or an ambulance) is driven by a reckless driver.</summary>
    public void MakeReckless(int every)
    {
        foreach (var car in cars.Where(car => !car.Bus && !car.Service && car.Id % every == every / 2))
        {
            car.Reckless = true;
        }
    }

    private bool sirensBefore;
    private bool services;

    // The calls of the police car and the ambulance: on for a while, then off for longer. A police car that went into a
    // one-way street the wrong way keeps its lights on until it is out of it.
    private void Calls(float seconds)
    {
        foreach (var car in cars.Where(car => car.Service))
        {
            car.Call -= seconds;
            if (car.Call > 0f || (car.Siren && (car.Path is not null || !car.Street.AllowedFrom(car.Street.Other(car.Junction)))))
            {
                continue;
            }

            car.Siren = !car.Siren;
            car.Call = car.Siren ? 35f + random.NextSingle() * 20f : 45f + random.NextSingle() * 40f;
        }
    }

    // The traffic gives way to a car on a call, as to a unit of the rescue game: a car with it coming up behind or
    // toward it pulls over to its right and stops; one in a crossroads drives on and clears it first; one still right in
    // front of it keeps moving while it pulls over. The car on a call drives close to the middle line.
    private void GiveWayToSirens(float seconds)
    {
        var sirens = cars.Where(car => car.Siren).ToList();
        sirensBefore = sirens.Count > 0 || cars.Any(car => car.Aside != 0f);
        foreach (var car in cars)
        {
            if (MathF.Abs(car.Aside) < 0.02f && !car.Siren)
            {
                car.Aside = 0f;
            }

            if (car.Siren || car.Service)
            {
                var aim = car.Siren && car.Path is null ? SirenAside : 0f;
                car.Aside += (aim - car.Aside) * MathF.Min(1f, seconds * 1.5f);
                continue;
            }

            var place = car.LanePose.Position;
            var near = car.Path is null && sirens.Any(unit =>
            {
                var offset = place - unit.Pose.Position;
                var distance = offset.Length();
                return distance is <= SirenReach and >= 0.1f && Vector2.Dot(offset, unit.Pose.Heading) / distance > 0.5f;
            });
            var inWay = near && sirens.Any(unit =>
            {
                var offset = car.Pose.Position - unit.Pose.Position;
                var ahead = Vector2.Dot(offset, unit.Pose.Heading);
                return ahead > 0f && ahead < InWay + unit.Length / 2f && MathF.Abs(Vector2.Dot(offset, TownMap.RightOf(unit.Pose.Heading))) < (unit.Width + car.Width) / 2f + 0.6f;
            });
            car.Hold = near && !inWay;
            var want = near ? PullOver : 0f;
            car.Aside += (want - car.Aside) * MathF.Min(1f, seconds * 1.5f);
        }
    }

    // A lawful way on at the crossroads: not back (but at the end of a dead end), not the wrong way into a one-way
    // street, not onto the link road, not left where it is forbidden.
    private int ChooseExit(TownJunction junction, int arm, TownTrafficCar? car = null)
    {
        // A police car on a call may take a one-way street the wrong way (KRESZ 50. §), and does so when it can.
        if (car is { Siren: true, Kind: TownVehicleKind.PoliceCar } &&
            junction.Arms.Where(exit => exit != arm && junction.StreetOf(exit) is { OneWay: not 0, Link: false } street && !street.AllowedFrom(junction)).ToList() is [var against, ..] &&
            random.Next() < 0.6)
        {
            return against;
        }

        var lawful = new List<int>();
        foreach (var exit in junction.Arms)
        {
            if (exit != arm && junction.StreetOf(exit) is { } street && street.AllowedFrom(junction) && !street.Link &&
                !(junction.TurnOf(arm, exit) == TownTurn.Left && junction.NoLeftTurn(arm)))
            {
                lawful.Add(exit);
            }
        }

        if (lawful.Count > 0)
        {
            return random.Pick(lawful);
        }

        return junction.Arms.Where(exit => exit != arm).DefaultIfEmpty(arm).First();
    }

    // The bus goes on round the edge of the town: along the next street of the edge.
    private static int BusExit(TownJunction junction, int arm) =>
        junction.Arms.Where(exit => exit != arm && junction.StreetOf(exit)?.Perimeter == true).DefaultIfEmpty(junction.ExitOf(arm, TownTurn.Straight)).First();

    private void EnterLane(TownTrafficCar car, TownJunction from, int exit)
    {
        var street = from.StreetOf(exit) ?? throw new InvalidOperationException("A car left a crossroads where it has no street.");
        var next = street.Other(from);
        car.Street = street;
        car.Lane = TownMap.LaneOf(from, next, exit);
        car.Slow = street.SlowFrom(from);
        car.Distance = 0f;
        car.Junction = next;
        car.Arm = next.ArmTo(street);
        car.Exit = car.Bus ? BusExit(next, car.Arm) : ChooseExit(next, car.Arm, car);

        // A bus on a street with its stop stops at the bay in the middle.
        car.Bay = car.Bus && street.StopsFrom(from) ? TownPath.Length(car.Lane) / 2f : null;
        car.Dwell = 0f;
        car.Depart = false;
        car.Path = null;
        car.Waited = 0f;
        car.Passing = null;
        car.Held = 0f;
        car.Flash = false;
    }

    // One try to put the car on a random lane: not near the point to keep away from, not on another car.
    private bool Seat(TownTrafficCar car, Vector2? away, float keepAway)
    {
        var junction = Town.Junctions[random.Below(Town.Junctions.Count)];
        var arms = junction.Arms.ToList();
        var exit = arms[random.Below(arms.Count)];
        if (junction.StreetOf(exit) is not { } street || !street.AllowedFrom(junction) || street.Link || junction == Town.LinkEnd)
        {
            return false;
        }

        EnterLane(car, junction, exit);
        car.Distance = 8f + random.NextSingle() * (TownPath.Length(car.Lane) - 16f);
        car.Cleared = false;
        car.Speed = 0f;
        var position = car.Pose.Position;
        var far = away is not { } point || Vector2.Distance(point, position) >= keepAway;
        return far && !cars.Any(other => other.Junction == car.Junction && other.Arm == car.Arm && MathF.Abs(other.Distance - car.Distance) < Gap * 1.5f);
    }
}

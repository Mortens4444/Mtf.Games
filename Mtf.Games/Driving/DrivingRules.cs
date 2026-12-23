using Mtf.Games.Town;
using System.Numerics;

namespace Mtf.Games.Driving;

/// <summary>The faults the driving game tells the player off for.</summary>
public enum DrivingFault
{
    Speed,
    Stop,
    Red,
    GiveWay,
    NoLeft,
    WrongWay,
    Crash,
    Pedestrian,
    Overtake,
    Signal,
    RoundWay,
    Kerb,
    WrongSide,
    Bus,
    Ghost,
    Reverse,
    Shoulder,
    MotorwayStop,
    KeepRight,
    RightPass,
    Merge,
    Obstruct,
    NoStopping,
    PullOut,
    Hit,

    /// <summary>Onto a tram's crossing with the tram on it or coming.</summary>
    Tram,

    /// <summary>Onto a level crossing while its red lamps blink.</summary>
    Railway,

    /// <summary>Hit by a train.</summary>
    Train,

    /// <summary>Not giving way to a vehicle with its blue lights and siren on: holding it up, or crossing its way.</summary>
    Siren
}

/// <summary>A fault of the player: what, when, and its words.</summary>
public sealed record DrivingFaultRecord(DrivingFault Kind, float Time, string Text, int Points);

/// <summary>The player's car in a moment: its place, heading, speed (m/s, negative backwards) and indicator (-1, 0, 1).</summary>
public readonly record struct DrivingState(Vector2 Position, Vector2 Heading, float Speed, int Signal, float Length, float Width);

/// <summary>
/// The rules the player keeps while driving the town, ported from the browser version's KRESZ page and watched every
/// step: too fast for the street (5 km/h over the limit for a second); over a STOP line without having stood still;
/// over the line on red; and when the car leaves a crossroads and its turn is known: a left turn where it is forbidden,
/// into a one-way street the wrong way, a turn without the indicator, or across a car it had to give way to (the cars at
/// the crossroads when it entered); over the zebra while someone is on it; past a car where overtaking is forbidden;
/// round the roundabout the wrong way; on the pavement, or long on the wrong side of a two-way street; past a bus that
/// signals to pull out of its bay when the car could still have stopped (a bus leaving its stop goes first). The zebra
/// follows KRESZ 43. §: the car gives way to everyone crossing or about to step on who has not yet got past its lane.
/// Stopping (KRESZ 40. §) is done at the right edge of the road, parallel with it: standing in the lane without a reason
/// of the traffic (a crossroads ahead, the zebra, a queue, a bus pulling out) holds the traffic up, hazard lights or
/// not; at the edge it is forbidden within 5 m of a crossroads, on the zebra and 5 m before it, at a bus stop and beside
/// a solid centre line; pulling out from the edge is signalled left. A turn at a
/// corner of two arms is a bend of the road, no indicator is owed there. Training points, not a legal tariff:
/// <see cref="MaxPoints"/> of them revoke the licence, a pedestrian hit at once.
/// </summary>
public sealed class DrivingRules(TownMap town, bool signalsWatched)
{
    public const int MaxPoints = 18;
    private const float Slack = 5f;
    private const float KerbSide = TownMap.Road / 2f + 0.4f;
    private const float KerbSeconds = 0.5f;
    private const float Opposite = 0.6f;
    private const float OppositeSeconds = 4f;
    private const float StillSpeed = 0.3f;
    private const float ObstructSeconds = 5f;
    private const float NoStoppingSeconds = 3f;
    private const float Approach = 25f;
    private const float ZebraHalf = 1.5f;

    // A car stopped at the edge has its right side within this far of the kerb.
    private const float Edge = TownMap.Road / 2f - 0.7f;

    private readonly List<DrivingFaultRecord> faults = [];
    private readonly Dictionary<TownTrafficCar, bool> ahead = [];
    private readonly Dictionary<TownTrafficCar, bool> buses = [];
    private readonly HashSet<TownTrafficCar> letOut = [];
    private TownPlace? place;
    private float fast;
    private float slowest = float.MaxValue;
    private Entered? entered;
    private TownStreet? warnedStreet;
    private TownStreet? wrongStreet;
    private TownStreet? kerbStreet;
    private TownStreet? oppositeStreet;
    private float kerb;
    private float opposite;
    private float? zebraWas;
    private float lastCrash = float.MinValue;
    private float? ringAngle;
    private float ringBack;
    private bool ringSaid;
    private float still;
    private bool stopSaid;
    private bool moved;
    private float? kerbStop;
    private bool pullingOut;

    private sealed record Entered(TownJunction Junction, int Arm, int Signal, bool[]? Green, List<TownMove> Cars);

    public TownMap Town { get; } = town ?? throw new ArgumentNullException(nameof(town));

    /// <summary>Whether the indicators are watched (a host without letter keys cannot give them).</summary>
    public bool SignalsWatched { get; } = signalsWatched;

    public int Points { get; private set; }

    /// <summary>The licence is revoked: by the points, or by a pedestrian hit.</summary>
    public bool Failed { get; private set; }

    public bool PedestrianHit { get; private set; }

    public IReadOnlyList<DrivingFaultRecord> Faults => faults;

    /// <summary>Where the car was in the last step.</summary>
    public TownPlace? Place => place;

    /// <summary>A bus ahead signals to pull out of its bay, and the car can still let it go.</summary>
    public bool BusAhead { get; private set; }

    /// <summary>The buses the car has let pull out of their bays.</summary>
    public int BusesLetOut { get; private set; }

    /// <summary>True in a step the car left a crossroads: its indicator goes off.</summary>
    public bool CancelSignal { get; private set; }

    /// <summary>The game time the car crossed the zebra the last time.</summary>
    public float? Crossed { get; private set; }

    /// <summary>What the car standing still should know: in the lane, at the edge, where stopping is forbidden; or null.</summary>
    public string? StopHint { get; private set; }

    /// <summary>The car was put somewhere standing (a new start): it is not told off for standing before it moves.</summary>
    public void Placed()
    {
        moved = false;
        still = 0f;
        kerbStop = null;
        pullingOut = false;
    }

    public static string Describe(DrivingFault kind, int limit = 0, int speed = 0) => kind switch
    {
        DrivingFault.Signal => "You did not signal the turn correctly.",
        DrivingFault.Hit => "You hit a pedestrian.",
        DrivingFault.Speed => $"Too fast: {speed} km/h where {limit} is allowed.",
        DrivingFault.Stop => "You did not stop at the STOP sign.",
        DrivingFault.Red => "You drove through a red light.",
        DrivingFault.GiveWay => "You did not give way.",
        DrivingFault.NoLeft => "You turned left where it is forbidden.",
        DrivingFault.WrongWay => "You drove into a one-way street the wrong way.",
        DrivingFault.RoundWay => "You drove round the roundabout the wrong way.",
        DrivingFault.Crash => "You hit something.",
        DrivingFault.Pedestrian => "You drove over the zebra while someone was crossing.",
        DrivingFault.Overtake => "You overtook where it is forbidden.",
        DrivingFault.Kerb => "You drove onto the pavement.",
        DrivingFault.Bus => "You did not let the signalling bus pull out.",
        DrivingFault.Ghost => "You drove against the traffic on the motorway.",
        DrivingFault.Reverse => "You reversed on the motorway.",
        DrivingFault.Shoulder => "You drove on the hard shoulder.",
        DrivingFault.MotorwayStop => "You stopped in a lane of the motorway.",
        DrivingFault.KeepRight => "Keep right: the left lane is for overtaking.",
        DrivingFault.RightPass => "You overtook on the right.",
        DrivingFault.Merge => "You merged in front of a car that had to brake.",
        DrivingFault.Obstruct => "You held up the traffic: you stood in the lane for no reason. Stop at the right edge.",
        DrivingFault.NoStopping => "You stopped where stopping is forbidden.",
        DrivingFault.PullOut => "You pulled out from the edge without signalling left.",
        DrivingFault.Tram => "You did not give way to the tram.",
        DrivingFault.Railway => "You drove onto the level crossing while the red lights were flashing.",
        DrivingFault.Train => "You were hit by a train.",
        DrivingFault.Siren => "You did not give way to a vehicle using its blue lights and siren.",
        _ => "You drove on the wrong side of the road for too long."
    };

    public static int PenaltyOf(DrivingFault kind) => kind switch
    {
        DrivingFault.Speed or DrivingFault.NoLeft or DrivingFault.Kerb => 4,
        DrivingFault.Red or DrivingFault.Pedestrian => 8,
        DrivingFault.Crash or DrivingFault.Bus => 5,
        DrivingFault.Ghost => 10,
        DrivingFault.Shoulder => 4,
        DrivingFault.KeepRight => 3,
        DrivingFault.Signal or DrivingFault.Obstruct or DrivingFault.NoStopping or DrivingFault.PullOut => 3,
        DrivingFault.Hit or DrivingFault.Train => MaxPoints,
        DrivingFault.Tram or DrivingFault.Siren => 8,
        DrivingFault.Railway => 10,
        _ => 6
    };

    /// <summary>A crash: at most one fault in two seconds.</summary>
    public void Crashed(float time)
    {
        if (time - lastCrash > 2f)
        {
            Fault(DrivingFault.Crash, time);
            lastCrash = time;
        }
    }

    /// <summary>Hit by a train: the licence is revoked at once.</summary>
    public void HitByTrain(float time) => Fault(DrivingFault.Train, time);

    /// <summary>
    /// One step: the car, the traffic at the crossroads, the game time, the step's seconds and the zebra; the trams and
    /// the trains when the town has them.
    /// </summary>
    public void Watch(DrivingState me, IReadOnlyList<TownContender> others, float time, float seconds, TownCrossing? zebra,
        IReadOnlyList<TownTrafficCar>? buses = null, TownMotorwayTraffic? motorway = null, TownRailTraffic? rails = null)
    {
        ArgumentNullException.ThrowIfNull(others);
        if (Failed)
        {
            return;
        }

        this.rails = rails;
        RailHint = null;
        if (rails is not null)
        {
            WatchRails(me, rails, time);
        }

        WatchSirens(me, others, time, seconds);

        CancelSignal = false;
        StopHint = null;
        moved |= MathF.Abs(me.Speed) > 1f;
        if (zebra is not null && zebra.Hits(me.Position, me.Heading, me.Length, me.Width, me.Speed))
        {
            PedestrianHit = true;
            Fault(DrivingFault.Hit, time);
            return;
        }

        if (buses is not null && WatchBuses(me, buses))
        {
            Fault(DrivingFault.Bus, time);
        }

        // On the motorway its own rules; the crossroads it was driving into is forgotten.
        var onMotorway = me.Position.X > Town.Size ? Town.Motorway.PlaceOf(me.Position, me.Heading) : null;
        MotorwayPlace = onMotorway;
        if (onMotorway is not null)
        {
            entered = null;
            place = null;
            WatchMotorway(me, onMotorway, motorway?.Cars ?? [], time, seconds);
            return;
        }

        motorwayWatch = null;

        var at = Town.PlaceOf(me.Position, me.Heading);
        var was = place;
        WatchRing(at, me, time);
        if (zebra is not null)
        {
            var distance = zebra.ToCrossing(me.Position, me.Heading);
            if (distance is { } now && zebraWas is > 0f && now <= 0f)
            {
                Crossed = time;
                if (zebra.BlockedFor(me.Position, me.Width))
                {
                    Fault(DrivingFault.Pedestrian, time);
                }
            }

            zebraWas = distance;
        }

        WatchSides(me, at, others, time, seconds);
        WatchStopping(me, at, others, zebra, time, seconds);
        WatchOvertaking(at, others, time);
        if (at is { Distance: >= 0f } && at.Junction.StreetOf(at.Arm) is { } street)
        {
            var wrong = street.OneWay != 0 && street.AllowedFrom(at.Junction) && me.Speed > 0.5f;
            if (wrong && wrongStreet != street)
            {
                Fault(DrivingFault.WrongWay, time);
                wrongStreet = street;
            }

            if (street.OneWay == 0 || !street.AllowedFrom(at.Junction))
            {
                wrongStreet = null;
            }

            if (street != warnedStreet)
            {
                warnedStreet = null;
            }

            var kmh = MathF.Abs(me.Speed) * 3.6f;
            fast = kmh > street.Limit + Slack ? fast + seconds : 0f;
            if (fast > 1f && warnedStreet != street)
            {
                warnedStreet = street;
                Fault(DrivingFault.Speed, time, (int)street.Limit, (int)MathF.Round(kmh));
            }

            slowest = at.Distance < 15f ? MathF.Min(slowest, MathF.Abs(me.Speed)) : float.MaxValue;
        }

        if (was is { Distance: >= 0f } && at is not null && at.Junction == was.Junction && at.Distance < 0f)
        {
            Enter(at, me, others, time);
        }

        if (entered is not null && at is not null && at.Junction != entered.Junction && at.Distance > 0f)
        {
            Leave(at, me, time);
        }

        place = at ?? was;
    }

    /// <summary>Where the car is on the motorway in the last step, or null.</summary>
    public TownMotorwayPlace? MotorwayPlace { get; private set; }

    private sealed class MotorwayWatch(TownMotorwayLane lane)
    {
        public float Fast { get; set; }

        public float Shoulder { get; set; }

        public float Left { get; set; }

        public float Still { get; set; }

        public TownMotorwayLane Lane { get; set; } = lane;

        public Dictionary<DrivingFault, string> Said { get; } = [];

        public Dictionary<TownMotorwayCar, bool> Ahead { get; } = [];
    }

    private MotorwayWatch? motorwayWatch;

    // The rules of the motorway (KRESZ 26. § and 37. §): the limit (130, the ramps 70), driving against the
    // carriageway's way, reversing, the hard shoulder, stopping in a lane, keeping right (the left lane only to overtake:
    // twelve seconds in it with nobody to pass in the right lane), overtaking on the right, and merging from the
    // acceleration lane in front of a car that has to brake for it. Each fault once a kilometre.
    private void WatchMotorway(DrivingState me, TownMotorwayPlace at, IReadOnlyList<TownMotorwayCar> cars, float time, float seconds)
    {
        const float keep = 12f;
        const float cut = 1.2f;
        var watch = motorwayWatch ??= new MotorwayWatch(at.Lane);
        var motorway = Town.Motorway;
        var kmh = MathF.Abs(me.Speed) * 3.6f;
        var key = $"{at.Part}{(int)(at.S / 1000f)}";
        void Once(DrivingFault kind, int limit = 0, int speed = 0)
        {
            if (!watch.Said.TryGetValue(kind, out var said) || said != key)
            {
                watch.Said[kind] = key;
                Fault(kind, time, limit, speed);
            }
        }

        watch.Fast = kmh > at.Limit + Slack ? watch.Fast + seconds : 0f;
        if (watch.Fast > 1f)
        {
            Once(DrivingFault.Speed, (int)at.Limit, (int)MathF.Round(kmh));
        }

        if (me.Speed < -1f)
        {
            Once(DrivingFault.Reverse);
        }
        else if (at.Along < -0.3f && me.Speed > 2f && at.Lane != TownMotorwayLane.Median)
        {
            Once(DrivingFault.Ghost);
        }

        watch.Shoulder = at.Lane == TownMotorwayLane.Shoulder && me.Speed > 2f ? watch.Shoulder + seconds : 0f;
        if (watch.Shoulder > 1f)
        {
            Once(DrivingFault.Shoulder);
        }

        watch.Still = at.Part == TownMotorwayPart.Ring && at.Lane is TownMotorwayLane.Left or TownMotorwayLane.Right && MathF.Abs(me.Speed) < 1f
            ? watch.Still + seconds : 0f;
        if (watch.Still > 3f)
        {
            Once(DrivingFault.MotorwayStop);
        }

        if (at.Part != TownMotorwayPart.Ring || at.D < 0f)
        {
            watch.Lane = at.Lane;
            return;
        }

        float Ahead(TownMotorwayCar car) => motorway.Ahead(at.S, car.S);
        static TownMotorwayLane LaneOf(TownMotorwayCar car) => car.D < TownMotorway.Median + TownMotorway.LaneWidth ? TownMotorwayLane.Left
            : car.D < TownMotorway.Edge ? TownMotorwayLane.Right : TownMotorwayLane.Extra;
        var mine = cars.Where(car => car.Way == 1).ToList();
        var toPass = mine.Any(car => LaneOf(car) == TownMotorwayLane.Right && Ahead(car) < 150f && car.Speed < me.Speed + 2f);
        watch.Left = at.Lane == TownMotorwayLane.Left && !toPass ? watch.Left + seconds : 0f;
        if (watch.Left > keep)
        {
            Once(DrivingFault.KeepRight);
        }

        foreach (var car in mine.Where(car => LaneOf(car) == TownMotorwayLane.Left))
        {
            var distance = Ahead(car);
            var front = distance < motorway.Total / 2f;
            var close = MathF.Min(distance, motorway.Total - distance) < 30f;
            if (close && watch.Ahead.TryGetValue(car, out var was) && was && !front && at.Lane != TownMotorwayLane.Left && kmh > 60f)
            {
                Once(DrivingFault.RightPass);
            }

            if (close)
            {
                watch.Ahead[car] = front;
            }
            else
            {
                watch.Ahead.Remove(car);
            }
        }

        // Merged from the acceleration lane: the car just behind in the right lane must not have to brake hard.
        if (watch.Lane == TownMotorwayLane.Extra && at.Lane == TownMotorwayLane.Right &&
            mine.Any(car => LaneOf(car) == TownMotorwayLane.Right && motorway.Total - Ahead(car) < 60f && car.Speed > me.Speed &&
                motorway.Total - Ahead(car) - 4.5f < car.Speed * cut))
        {
            Once(DrivingFault.Merge);
        }

        watch.Lane = at.Lane;
    }

    // A bus signalling to pull out of its bay goes first: a driver behind it who could still stop when its indicator
    // came on must not pass it. Judged once a bus: whether the car could stop then, and whether it came alongside.
    private bool WatchBuses(DrivingState me, IReadOnlyList<TownTrafficCar> all)
    {
        BusAhead = false;
        var fault = false;
        foreach (var bus in all)
        {
            var distance = TownTraffic.BehindBus(bus, me.Position, me.Heading);
            if (distance is not { } d || d > 65f)
            {
                buses.Remove(bus);
                letOut.Remove(bus);
                continue;
            }

            if (!buses.TryGetValue(bus, out var couldStop))
            {
                couldStop = d > 7f + MathF.Pow(MathF.Max(0f, me.Speed), 2f) / 10f;
                buses[bus] = couldStop;
            }

            if (couldStop && d < 6f && me.Speed > 0.5f)
            {
                buses[bus] = false;
                fault = true;
                continue;
            }

            if (couldStop && d < 45f && !bus.Depart)
            {
                BusAhead = true;
            }

            if (couldStop && bus.Depart && letOut.Add(bus))
            {
                BusesLetOut++;
            }
        }

        return fault;
    }

    // Over the stop line into the crossroads.
    private void Enter(TownPlace at, DrivingState me, IReadOnlyList<TownContender> others, float time)
    {
        if (!at.Junction.Round && SirenAt(at.Junction, at.Arm, others))
        {
            Fault(DrivingFault.Siren, time);
        }

        var junction = at.Junction;
        if (junction.Round && !TownRoundabout.EntryFree(junction, at.Arm, others))
        {
            Fault(DrivingFault.GiveWay, time);
        }

        if (junction.ControlOf(at.Arm) == TownControl.Stop && !junction.Round && slowest > 0.5f)
        {
            Fault(DrivingFault.Stop, time);
        }

        if (junction.Lights && TownMap.LightOf(junction, at.Arm, time) == TownLight.Red)
        {
            Fault(DrivingFault.Red, time);
        }

        var green = TownPriority.GreenOf(junction, time);
        var cars = others.Where(o => !o.Player && o.Junction == junction && (o.Inside || o.Distance < 12f) && o.Arm != at.Arm).Select(o => o.Move).ToList();
        entered = new Entered(junction, at.Arm, me.Signal, green, cars);
    }

    // Out of the crossroads, onto the street toward the next one: the turn is known now.
    private void Leave(TownPlace at, DrivingState me, float time)
    {
        var from = entered!;
        entered = null;
        var exit = from.Junction.Arms.Cast<int?>().FirstOrDefault(arm => from.Junction.StreetOf(arm!.Value)?.Other(from.Junction) == at.Junction);
        if (exit is not { } leaving)
        {
            return;
        }

        var turn = from.Junction.TurnOf(from.Arm, leaving);
        if (turn == TownTurn.Left && from.Junction.NoLeftTurn(from.Arm))
        {
            Fault(DrivingFault.NoLeft, time);
        }

        var expected = from.Junction.Round ? TownTurn.Right : turn == TownTurn.UTurn ? TownTurn.Left : turn;
        var bend = from.Junction.ArmCount <= 2;
        var given = (from.Junction.Round ? me.Signal : from.Signal) switch
        {
            < 0 => TownTurn.Left,
            > 0 => TownTurn.Right,
            _ => TownTurn.Straight
        };
        if (SignalsWatched && expected != TownTurn.Straight && !bend && given != expected)
        {
            Fault(DrivingFault.Signal, time);
        }

        CancelSignal = true;
        var mine = new TownMove(from.Arm, leaving);
        var controls = TownPriority.ControlsOf(from.Junction);
        if (!from.Junction.Round && turn != TownTurn.UTurn &&
            from.Cars.Any(car => TownPriority.Clash(from.Junction, mine, car) && TownPriority.GivesWay(from.Junction, mine, car, controls, from.Green)))
        {
            Fault(DrivingFault.GiveWay, time);
        }
    }

    // The roundabout is driven one way: an arc of half a radian against it is a fault, once a visit.
    private void WatchRing(TownPlace? at, DrivingState me, float time)
    {
        if (at is null || !at.Junction.Round || at.Distance >= 0f)
        {
            ringAngle = null;
            ringBack = 0f;
            ringSaid = false;
            return;
        }

        var angle = TownRoundabout.AngleOf(at.Junction, me.Position);
        var turned = ringAngle is { } before ? TownPath.Wrap(angle - before) : 0f;
        ringAngle = angle;
        ringBack = MathF.Max(0f, ringBack - turned);
        if (!ringSaid && ringBack >= TownRoundabout.Back)
        {
            ringSaid = true;
            Fault(DrivingFault.RoundWay, time);
        }
    }

    // The pavement, and the wrong side of a two-way street (not while overtaking).
    private void WatchSides(DrivingState me, TownPlace? at, IReadOnlyList<TownContender> others, float time, float seconds)
    {
        var street = at?.Street;
        if (at is null || street is null)
        {
            kerb = 0f;
            opposite = 0f;
            return;
        }

        var pavement = MathF.Abs(at.Side) >= KerbSide && !TownMap.CarPark.Contains(me.Position.X, me.Position.Y) && !Town.IsOnBusBay(me.Position);
        kerb = pavement ? kerb + seconds : 0f;
        if (kerb > KerbSeconds && kerbStreet != street)
        {
            kerbStreet = street;
            Fault(DrivingFault.Kerb, time);
        }

        var passing = others.Any(o => !o.Player && o.Junction == at.Junction && o.Arm == at.Arm && !o.Inside &&
            o.Distance > at.Distance - 25f && o.Distance < at.Distance + 10f);
        var against = street.OneWay == 0 && at.Side > Opposite && MathF.Abs(me.Speed) > 2f && !passing;
        opposite = against ? opposite + seconds : 0f;
        if (opposite > OppositeSeconds && oppositeStreet != street)
        {
            oppositeStreet = street;
            Fault(DrivingFault.WrongSide, time);
        }
    }

    // Stopping: at the right edge where it is allowed; in the lane only for the traffic. Pulling out is signalled left.
    private void WatchStopping(DrivingState me, TownPlace? at, IReadOnlyList<TownContender> others, TownCrossing? zebra, float time, float seconds)
    {
        if (MathF.Abs(me.Speed) >= StillSpeed)
        {
            still = 0f;
            stopSaid = false;
            WatchPullOut(me, at, time);
            return;
        }

        still += seconds;
        if (!moved || at?.Street is not { } street || TownMap.CarPark.Contains(me.Position.X, me.Position.Y))
        {
            return;
        }

        // Stopped to give way to a vehicle on a call: lawful anywhere.
        if (SirenHint is not null)
        {
            still = 0f;
            return;
        }

        var parallel = MathF.Abs(Vector2.Dot(me.Heading, at.Heading)) > 0.97f;
        if (at.Side - me.Width / 2f <= -Edge && parallel)
        {
            var forbidden = NoStoppingHere(me, at, street, zebra);
            if (still > 1f)
            {
                kerbStop = at.Side;
                StopHint = forbidden is null ? "Stopped at the right edge. Signal left before you pull out." : $"No stopping here: {forbidden}.";
            }

            if (forbidden is not null && still > NoStoppingSeconds && !stopSaid)
            {
                stopSaid = true;
                Fault(DrivingFault.NoStopping, time, text: $"You stopped {forbidden}: stopping is forbidden there.");
            }

            return;
        }

        if (Waits(me, at, others, zebra, time))
        {
            return;
        }

        if (still > 1.5f)
        {
            StopHint = "Standing in the lane holds up the traffic: stop at the right edge (hazard lights do not make it lawful).";
        }

        if (still > ObstructSeconds && !stopSaid)
        {
            stopSaid = true;
            Fault(DrivingFault.Obstruct, time);
        }
    }

    // Where stopping at the edge is forbidden (KRESZ 40. §): beside a solid centre line (less than 3 m would be left),
    // within 5 m of a crossroads, on the zebra or 5 m before it, at a bus stop. Null where it is allowed.
    private string? NoStoppingHere(DrivingState me, TownPlace at, TownStreet street, TownCrossing? zebra)
    {
        var half = me.Length / 2f;
        if (street.NoOvertaking)
        {
            return "beside a solid centre line";
        }

        if (NearRails(me) is { } rail)
        {
            return rail;
        }

        if (at.Distance < 5f + half || (Town.PlaceOf(me.Position, -me.Heading) is { } behind && behind.Street == street && behind.Distance < 5f + half))
        {
            return "within 5 m of a crossroads";
        }

        if (zebra is not null && zebra.ToCrossing(me.Position, me.Heading) is { } toZebra && toZebra - half < 5f + ZebraHalf && toZebra + half > -ZebraHalf)
        {
            return "on the zebra or within 5 m before it";
        }

        if (Town.IsOnBusBay(me.Position) || (street.Stop != 0 && Vector2.Dot(me.Heading, TownMap.BayOf(street).Heading) > 0.5f &&
            MathF.Abs(Vector2.Dot(me.Position - TownMap.BayOf(street).Position, me.Heading)) < TownMap.BayHalf + 15f))
        {
            return "at a bus stop";
        }

        return null;
    }

    // A reason of the traffic to stand in the lane: the crossroads ahead (or in it), the zebra with someone near, a
    // vehicle just ahead in the lane, a bus at its stop ahead or pulling out, a crash a moment ago.
    private bool Waits(DrivingState me, TownPlace at, IReadOnlyList<TownContender> others, TownCrossing? zebra, float time)
    {
        if (at.Distance < Approach || BusAhead || time - lastCrash < 6f)
        {
            return true;
        }

        // Before a closed rail crossing, or on it waiting for the way beyond to clear.
        if (rails is not null && (rails.StopAhead(me.Position, me.Heading, 30f) is not null || NearRails(me) is not null))
        {
            return true;
        }

        if (zebra is not null && zebra.Walkers.Count > 0 && zebra.ToCrossing(me.Position, me.Heading) is { } toZebra && toZebra > 0f && toZebra < 18f)
        {
            return true;
        }

        var right = TownMap.RightOf(me.Heading);
        foreach (var other in others)
        {
            if (other.Car is not { } car)
            {
                continue;
            }

            var relative = car.Pose.Position - me.Position;
            var ahead = Vector2.Dot(relative, me.Heading);
            var aside = MathF.Abs(Vector2.Dot(relative, right));
            if (ahead > 0f && ahead < (car.Length + me.Length) / 2f + 12f && aside < (car.Width + me.Width) / 2f + 0.5f)
            {
                return true;
            }

            // A bus at its stop just ahead: the car may wait to let it pull out.
            if (car.Bay is not null && car.Path is null && ahead > 0f && ahead < 35f && aside < 5f)
            {
                return true;
            }
        }

        return false;
    }

    // Pulling out from the edge where it stood: signalled left when it moves out; the indicator goes off once it is
    // back in its lane.
    private void WatchPullOut(DrivingState me, TownPlace? at, float time)
    {
        if (at?.Street is null || me.Speed < 0f || me.Speed > 8f)
        {
            kerbStop = null;
            pullingOut = false;
            return;
        }

        if (kerbStop is { } side && at.Side > side + 0.6f)
        {
            kerbStop = null;
            if (SignalsWatched && me.Signal >= 0)
            {
                Fault(DrivingFault.PullOut, time);
            }

            pullingOut = me.Signal < 0;
        }

        if (pullingOut && at.Side > -TownMap.Lane - 0.3f)
        {
            pullingOut = false;
            CancelSignal = true;
        }
    }

    private void WatchOvertaking(TownPlace? at, IReadOnlyList<TownContender> others, float time)
    {
        if (at?.Street is not { NoOvertaking: true })
        {
            ahead.Clear();
            return;
        }

        foreach (var other in others)
        {
            if (other.Car is null || other.Junction != at.Junction || other.Arm != at.Arm || other.Inside)
            {
                continue;
            }

            var isAhead = other.Distance < at.Distance;
            if (ahead.TryGetValue(other.Car, out var was) && was && !isAhead && MathF.Abs(other.Distance - at.Distance) < 12f)
            {
                Fault(DrivingFault.Overtake, time);
            }

            ahead[other.Car] = isAhead;
        }
    }

    private const float SirenSeconds = 4f;
    private float sirenHeld;
    private bool sirenSaid;

    /// <summary>A vehicle with its blue lights and siren on is near: what the driver should do, or null.</summary>
    public string? SirenHint { get; private set; }

    // A vehicle on a call (KRESZ 50. §): the driver gives it way, pulls over to the right and stops when needed. Coming
    // up behind the car in its lane, or toward it in its lane, it must not be held up more than a few seconds: the car
    // pulls over to the right edge or stops. Entering a crossroads it is coming to is not giving way.
    private void WatchSirens(DrivingState me, IReadOnlyList<TownContender> others, float time, float seconds)
    {
        SirenHint = null;
        var right = TownMap.RightOf(me.Heading);
        var inWay = false;
        foreach (var other in others)
        {
            if (other.Car is not { Siren: true } unit)
            {
                continue;
            }

            var pose = unit.Pose;
            var relative = pose.Position - me.Position;
            var ahead = Vector2.Dot(relative, me.Heading);
            var aside = Vector2.Dot(relative, right);
            var facing = Vector2.Dot(pose.Heading, me.Heading);
            if (relative.Length() < 60f)
            {
                SirenHint = "Blue lights and siren: give way, pull over to the right and stop if needed.";
            }

            // Behind the car in its lane coming the same way, or ahead in its lane coming toward it.
            inWay |= (facing > 0.6f && ahead is < -2f and > -30f && MathF.Abs(aside) < 2.6f) ||
                (facing < -0.6f && ahead is > 3f and < 35f && MathF.Abs(aside) < 2.4f);
        }

        var pulledOver = place is { } at && at.Distance >= 0f && at.Side - me.Width / 2f <= -Edge;
        sirenHeld = inWay && !pulledOver && MathF.Abs(me.Speed) > 0.5f ? sirenHeld + seconds : inWay ? sirenHeld : 0f;
        if (!inWay)
        {
            sirenSaid = false;
        }

        if (sirenHeld > SirenSeconds && !sirenSaid)
        {
            sirenSaid = true;
            Fault(DrivingFault.Siren, time);
        }
    }

    // Whether a vehicle on a call is in a crossroads or coming to it by another arm.
    private static bool SirenAt(TownJunction junction, int arm, IReadOnlyList<TownContender> others) =>
        others.Any(other => other.Car is { Siren: true } && other.Junction == junction && (other.Inside || (other.Distance < 35f && other.Arm != arm)));

    private TownRailTraffic? rails;
    private readonly HashSet<int> onCrossings = [];

    /// <summary>What the rail crossing ahead asks of the driver now, or null when none is near.</summary>
    public string? RailHint { get; private set; }

    // The rail crossings (KRESZ 26. § and 39. §): onto a tram's crossing only when no tram is on it or coming (it has
    // the right of way); onto a level crossing not while its red lamps blink or its barriers move.
    private void WatchRails(DrivingState me, TownRailTraffic rails, float time)
    {
        foreach (var crossing in rails.Town.RailCrossings)
        {
            var inside = crossing.Holds(me.Position, me.Length / 2f);
            if (!inside)
            {
                onCrossings.Remove(crossing.Number);
                if (RailHint is null && crossing.ToStopLine(me.Position, me.Heading) is > -2f and < 60f)
                {
                    RailHint = crossing.Line.Kind == TownRailKind.Train
                        ? rails.LightOf(crossing) == TownCrossingLight.Red
                            ? "Level crossing closed: stop at the line, wait for the barriers to rise."
                            : "Level crossing: the white light blinks, the way is clear."
                        : rails.TramComing(crossing, 8f) is not null
                            ? "A tram is coming: give way to it at the crossing."
                            : "Tram crossing: give way to trams from both sides. A / D: look aside.";
                }

                continue;
            }

            if (!onCrossings.Add(crossing.Number) || MathF.Abs(me.Speed) < 0.2f)
            {
                continue;
            }

            if (crossing.Line.Kind == TownRailKind.Train && rails.LightOf(crossing) == TownCrossingLight.Red)
            {
                Fault(DrivingFault.Railway, time);
            }
            else if (crossing.Line.Kind == TownRailKind.Tram && rails.TramComing(crossing, 5f) is not null)
            {
                Fault(DrivingFault.Tram, time);
            }
        }
    }

    // Where the car stands on or near a rail crossing: null when it does not.
    private string? NearRails(DrivingState me)
    {
        foreach (var crossing in rails?.Town.RailCrossings ?? [])
        {
            if (crossing.Holds(me.Position, me.Length / 2f))
            {
                return crossing.Line.Kind == TownRailKind.Train ? "on the level crossing" : "on the tram tracks";
            }

            if (crossing.Line.Kind == TownRailKind.Train && Vector2.Distance(crossing.Point, me.Position) < 30f + crossing.Half)
            {
                return "within 30 m of a level crossing";
            }
        }

        return null;
    }

    private void Fault(DrivingFault kind, float time, int limit = 0, int speed = 0, string? text = null)
    {
        if (Failed)
        {
            return;
        }

        var points = PenaltyOf(kind);
        Points += points;
        if (Points >= MaxPoints)
        {
            Failed = true;
        }

        faults.Add(new DrivingFaultRecord(kind, time, text ?? Describe(kind, limit, speed), points));
    }
}

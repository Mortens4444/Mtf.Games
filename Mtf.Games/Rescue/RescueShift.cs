using Mtf.Games.Town;
using System.Numerics;

namespace Mtf.Games.Rescue;

/// <summary>
/// The rules of the rescue game, a step at a time, free of drawing: the three units wait at their stations among the
/// traffic, which pulls over for a unit on a call; the player drives one of them to the alarms and does what each asks,
/// the machine drives the others when <see cref="Auto"/> is on. The shift lasts <see cref="ShiftSeconds"/>; the score is
/// what was done in time, less what was missed. A burning house may have people at its windows on the street side: the fire engine brings
/// them down with its ladder (its other tool beside the water cannon), and the fire is done when it is out and no one
/// waits any more.
/// </summary>
public sealed class RescueShift
{
    public const float ShiftSeconds = 300f;
    public const int MostCalls = 3;
    public const float Hose = 16f;
    public const float LoadSeconds = 2f;
    public const float ThiefSpeed = 9f;
    public const int MissedPoints = 100;

    /// <summary>How far from the ladder's turntable a window may be, measured on the ground.</summary>
    public const float LadderReach = 17f;

    /// <summary>The longest the ladder gets.</summary>
    public const float LadderLength = 32f;

    /// <summary>The seconds a person takes to climb down the ladder.</summary>
    public const float ClimbSeconds = 3f;

    /// <summary>The points of a person brought down from a window.</summary>
    public const int PersonPoints = 150;

    private const float Storey = 3.2f;
    private const int TrafficCars = 14;
    private const float SirenReach = 45f;
    private const float PullOver = 1.6f;

    // A car this far ahead of a unit, in its way, drives on while it pulls over.
    private const float InWay = 14f;

    // How long the machine's unit pushes against cars, on and off, before it slips by the one in its way.
    private const float JamSeconds = 3f;

    // How long the machine's unit stands off the road before it is put back onto a lane.
    private const float LostSeconds = 6f;

    private readonly List<RescueCall> calls = [];
    private readonly List<string> events = [];
    private readonly Dictionary<TownTrafficCar, float> letThrough = [];
    private readonly TownRandom random;
    private float next = 4f;
    private int ids = 1;

    /// <summary>
    /// A shift in the town of the seed, laid out so, with this many cars of the traffic for a town of the grid's size
    /// (a bigger town gets more, and its alarms more time).
    /// </summary>
    public RescueShift(int seed, int trafficCars = TrafficCars, TownLayout layout = TownLayout.Grid)
    {
        Seed = seed;
        City = new RescueCity(seed, layout);
        random = new TownRandom((uint)(seed * 5 + 1));
        Units = [.. Enum.GetValues<RescueKind>().Select(kind => new RescueUnit(kind, new TownVehicle(RescueUnit.SpecOf(kind), City.Stations[kind].Bay)))];
        var bigger = City.Town.Size / ((TownMap.Grid - 1) * TownMap.Block);
        Patience = 1f + (bigger - 1f) * 0.75f;
        Traffic = new TownTraffic(City.Town, (int)MathF.Round(Math.Max(0, trafficCars) * bigger), new TownRandom((uint)(seed * 31 + 7)), null, 14f,
            car => City.Stations.Values.All(station => Vector2.Distance(car.Pose.Position, station.Bay.Position) > 30f), buses: false);
        World = new TownWorld(City.Town, City.Buildings, City.Trees);
    }

    public int Seed { get; }

    /// <summary>How many times the grid town's seconds an alarm gets here: the ways are longer in a bigger town.</summary>
    public float Patience { get; }

    public RescueCity City { get; }

    public IReadOnlyList<RescueUnit> Units { get; }

    public TownTraffic Traffic { get; }

    public TownWorld World { get; }

    public IReadOnlyList<RescueCall> Calls => calls;

    /// <summary>What happened in the last step: an alarm's kind, "done", "missed", "load", "bump", "swap", "end".</summary>
    public IReadOnlyList<string> Events => events;

    /// <summary>The unit the player drives.</summary>
    public int Active { get; private set; }

    /// <summary>The machine drives the units the player does not.</summary>
    public bool Auto { get; set; } = true;

    public float Time { get; private set; }

    public int Score { get; private set; }

    public int Saved { get; private set; }

    public int Missed { get; private set; }

    /// <summary>The people brought down from the windows.</summary>
    public int Rescued { get; private set; }

    public bool Over { get; private set; }

    public RescueUnit Player => Units[Active];

    /// <summary>
    /// One step. <paramref name="pick"/>: 1 to 3 takes that unit, 0 keeps it; <paramref name="swap"/> takes the next one;
    /// <paramref name="switchTool"/> changes the fire engine's tool when the player drives it (with the ladder lowered).
    /// </summary>
    public void Step(float seconds, RescueHands hands, int pick = 0, bool swap = false, bool switchTool = false)
    {
        events.Clear();
        if (Over)
        {
            return;
        }

        Time += seconds;
        var chosen = pick is >= 1 and <= 3 ? pick - 1 : swap ? (Active + 1) % Units.Count : Active;
        if (chosen != Active)
        {
            Active = chosen;
            events.Add("swap");
        }

        if (switchTool && Player.Kind == RescueKind.Fire && Player.Ladder <= 0f)
        {
            Player.Tool = Player.Tool == RescueTool.Water ? RescueTool.Ladder : RescueTool.Water;
            events.Add("tool");
        }

        GiveWay(seconds);
        var obstacles = Units.Select(unit => unit.Vehicle.Obstacle).ToList();
        Traffic.Step(seconds, [], obstacles);
        foreach (var car in letThrough.Keys.ToList())
        {
            letThrough[car] -= seconds;
            if (letThrough[car] <= 0f)
            {
                letThrough.Remove(car);
            }
        }

        World.SetMovers([.. Traffic.Cars.Where(car => !letThrough.ContainsKey(car)).Select(car => (car.Obstacle, (object)car)),
            .. Units.Select(unit => (unit.Vehicle.Obstacle, (object)unit.Vehicle))]);
        for (var i = 0; i < Units.Count; i++)
        {
            var unit = Units[i];
            var mine = i == Active ? hands : Auto ? RescuePilot.Drive(City, calls, unit, seconds, Units) : new RescueHands(0f, 0f, 1f, false);

            // A raised ladder holds the engine where it stands.
            if (unit.Ladder > 0f)
            {
                mine = new RescueHands(0f, 0f, 1f, mine.Act);
            }

            var fresh = mine.Reverse || (i == Active && hands.Reverse);
            unit.Vehicle.Drive(seconds, mine.Throttle, mine.Brake, mine.Steer, fresh, World);
            unit.Bumped = unit.Vehicle.Bump != TownBump.None && unit.Vehicle.Impact > 1.5f;
            unit.Met = World.LastHit is TownVehicle;

            // A car that was hit hard stands a while; one only touched drives on.
            if (World.LastHit is TownTrafficCar hit && unit.Bumped)
            {
                hit.Stunned = 3f;
            }

            // The machine's unit and a car in each other's way for good (neither can back out): the unit slips by.
            unit.Jam = i == Active ? 0f : World.LastHit is TownTrafficCar ? unit.Jam + seconds : MathF.Max(0f, unit.Jam - seconds * 0.25f);
            if (unit.Jam > JamSeconds && World.LastHit is TownTrafficCar blocking)
            {
                letThrough[blocking] = 4f;
                unit.Jam = 0f;
            }

            // The machine's unit wedged among the houses, off the road, for good: back onto the nearest free lane.
            unit.Lost = i != Active && Auto && MathF.Abs(unit.Vehicle.Speed) < 1.5f && unit.Ladder <= 0f && !City.Town.IsOnRoad(unit.Vehicle.Position)
                ? unit.Lost + seconds
                : 0f;
            if (unit.Lost > LostSeconds && City.Town.NearestLane(unit.Vehicle.Position, pose => Traffic.CarNear(pose.Position, 8f) is null &&
                Units.All(other => other == unit || Vector2.Distance(other.Vehicle.Position, pose.Position) > 10f)) is { } lane)
            {
                unit.Vehicle.Place(lane);
                unit.Way = [];
                unit.Lost = 0f;
            }

            if (unit.Bumped && i == Active)
            {
                events.Add("bump");
            }

            Work(unit, mine, seconds);
        }

        Spawn(seconds);
        foreach (var call in calls.Where(c => c.Open))
        {
            if (call.Kind == RescueCallKind.Thief)
            {
                StepThief(call, seconds);
            }

            // On the way to the hospital the clock runs slower.
            call.Left -= call.Kind == RescueCallKind.Accident && call.Stage == RescueStage.Aboard ? seconds * 0.25f : seconds;
            if (call.Left <= 0f)
            {
                call.End = RescueEnd.Missed;
                Missed++;
                Score -= MissedPoints;
                events.Add("missed");
                foreach (var unit in Units.Where(unit => unit.Carrying == call.Id))
                {
                    unit.Carrying = null;
                }
            }
        }

        // A finished alarm stays three seconds to show its end.
        foreach (var call in calls.Where(c => !c.Open))
        {
            call.Shown -= seconds;
        }

        calls.RemoveAll(call => !call.Open && call.Shown <= 0f);
        if (Time >= ShiftSeconds)
        {
            Over = true;
            events.Add("end");
        }
    }

    /// <summary>Whether a unit has an open alarm: it drives with its siren on.</summary>
    public bool Busy(RescueUnit unit) => calls.Any(call => call.Open && call.Unit == unit.Kind);

    private void Done(RescueCall call)
    {
        call.End = RescueEnd.Done;
        Saved++;
        Score += (int)MathF.Round(RescueCall.PointsOf(call.Kind) * (0.5f + 0.5f * call.Left / call.Total));
        events.Add("done");
    }

    // The traffic gives way to a unit on a call: a car with such a unit coming up behind it or toward it pulls over to
    // its right and stops; in a crossroads it drives on and clears it first. A car still right in front of the unit
    // keeps moving while it pulls over, so it does not stop in the unit's way.
    private void GiveWay(float seconds)
    {
        var sirens = Units.Where(Busy).Select(unit => unit.Vehicle).ToList();
        foreach (var car in Traffic.Cars)
        {
            var place = car.LanePose.Position;
            var near = car.Path is null && sirens.Any(unit =>
            {
                var offset = place - unit.Position;
                var distance = offset.Length();
                return distance is <= SirenReach and >= 0.1f && Vector2.Dot(offset, unit.Heading) / distance > 0.5f;
            });
            var inWay = near && sirens.Any(unit =>
            {
                var offset = car.Pose.Position - unit.Position;
                var ahead = Vector2.Dot(offset, unit.Heading);
                return ahead > 0f && ahead < InWay + unit.Spec.Length / 2f &&
                    MathF.Abs(Vector2.Dot(offset, TownMap.RightOf(unit.Heading))) < (unit.Spec.Width + car.Width) / 2f + 0.6f;
            });
            car.Hold = near && !inWay;
            var want = near ? PullOver : 0f;
            car.Aside += (want - car.Aside) * MathF.Min(1f, seconds * 1.5f);
        }
    }

    private void Spawn(float seconds)
    {
        next -= seconds;
        if (next > 0f || calls.Count(call => call.Open) >= MostCalls)
        {
            return;
        }

        next = 22f + random.NextSingle() * 16f;
        var kinds = Enum.GetValues<RescueCallKind>().Where(kind => !calls.Any(call => call.Open && call.Kind == kind)).ToList();
        var kind = kinds[random.Below(kinds.Count)];
        RescueCall call;
        if (kind == RescueCallKind.Fire)
        {
            var house = City.Reachable[random.Below(City.Reachable.Count)];
            call = new RescueCall(ids, kind, new Vector2(house.X, house.Z), Patience) { Building = house, Trapped = TrappedIn(house, ids) };
            ids++;
        }
        else
        {
            call = new RescueCall(ids++, kind, City.StreetPoint(random), Patience);
        }

        calls.Add(call);
        events.Add(kind.ToString().ToUpperInvariant());
    }

    private void Work(RescueUnit unit, RescueHands hands, float seconds)
    {
        var still = MathF.Abs(unit.Vehicle.Speed) < 1.5f;
        var position = unit.Vehicle.Position;
        unit.Spraying = false;
        foreach (var call in calls.Where(c => c.Open && c.Unit == unit.Kind).ToList())
        {
            switch (call.Kind)
            {
                case RescueCallKind.Fire:
                    if (unit.Tool == RescueTool.Water)
                    {
                        if (hands.Act && still && call.Building!.DistanceTo(position) < Hose && call.Flame > 0f)
                        {
                            unit.Spraying = true;
                            call.Flame = MathF.Max(0f, call.Flame - 14f * seconds);
                        }
                    }
                    else
                    {
                        Raise(unit, call, hands.Act && still, seconds);
                    }

                    if (call.Flame <= 0f && !call.Waiting.Any())
                    {
                        Done(call);
                    }

                    break;
                case RescueCallKind.Accident:
                    if (call.Stage == RescueStage.Waiting && still && hands.Act && Vector2.Distance(call.Position, position) < 7f)
                    {
                        call.Stage = RescueStage.Loading;
                        call.Load = LoadSeconds;
                        events.Add("load");
                    }

                    if (call.Stage == RescueStage.Loading)
                    {
                        call.Load -= seconds;
                        if (call.Load <= 0f)
                        {
                            call.Stage = RescueStage.Aboard;
                            unit.Carrying = call.Id;
                        }
                    }

                    if (call.Stage == RescueStage.Aboard)
                    {
                        call.Position = position;
                        if (still && Vector2.Distance(City.Stations[RescueKind.Ambulance].Bay.Position, position) < 12f)
                        {
                            unit.Carrying = null;
                            Done(call);
                        }
                    }

                    break;
                case RescueCallKind.Thief when Vector2.Distance(call.Position, position) < 4.5f:
                    Done(call);
                    break;
            }
        }
    }

    /// <summary>Whether the ladder of the unit reaches a window from where the engine stands.</summary>
    public static bool Reaches(RescueUnit unit, RescueTrapped person)
    {
        ArgumentNullException.ThrowIfNull(unit);
        ArgumentNullException.ThrowIfNull(person);
        var ground = Vector2.Distance(unit.LadderBase, person.Window);
        return ground <= LadderReach && MathF.Sqrt(ground * ground + person.Height * person.Height) <= LadderLength;
    }

    // The ladder: raised toward the nearest window it reaches while the action is held (the longer, the slower), the
    // person climbs down it, then it comes down for the next one. Let go, it comes down.
    private void Raise(RescueUnit unit, RescueCall call, bool raising, float seconds)
    {
        var target = unit.LadderTarget;
        if (target is null || target.Rescued || !call.Trapped.Contains(target))
        {
            if (unit.Ladder > 0f)
            {
                Lower(unit, seconds);
                return;
            }

            target = raising ? call.Waiting.Where(person => Reaches(unit, person))
                .MinBy(person => Vector2.Distance(unit.LadderBase, person.Window)) : null;
            unit.LadderTarget = target;
            unit.Climb = 0f;
        }

        if (!raising || target is null || !Reaches(unit, target))
        {
            Lower(unit, seconds);
            return;
        }

        var length = MathF.Sqrt(Vector2.DistanceSquared(unit.LadderBase, target.Window) + target.Height * target.Height);
        if (unit.Ladder < 1f)
        {
            unit.Ladder = MathF.Min(1f, unit.Ladder + seconds / (1f + length / 8f));
            if (unit.Ladder >= 1f)
            {
                events.Add("ladder");
            }

            return;
        }

        unit.Climb += seconds;
        if (unit.Climb >= ClimbSeconds)
        {
            target.Rescued = true;
            unit.Climb = 0f;
            Rescued++;
            Score += PersonPoints;
            events.Add("rescued");
        }
    }

    private static void Lower(RescueUnit unit, float seconds)
    {
        unit.Climb = 0f;
        unit.Ladder = MathF.Max(0f, unit.Ladder - seconds / 1.5f);
        if (unit.Ladder <= 0f)
        {
            unit.LadderTarget = null;
        }
    }

    // Nobody, one or two people at the windows of the street side wall of a burning house, each at a window of its
    // own column, above the ground floor when the house has more than one.
    private List<RescueTrapped> TrappedIn(TownBuilding house, int id)
    {
        var draw = new TownRandom((uint)(Seed * 17 + id * 7919));
        var count = draw.Below(3);
        var floors = Math.Max(1, (int)MathF.Round(house.Height / Storey));
        var wall = RescueCity.StreetWall(house, 0.4f);
        var along = RescueCity.WallOf(house);
        var length = MathF.Abs(Vector2.Dot(along, house.Facing)) > 0.5f ? house.Width : house.Depth;
        var people = new List<RescueTrapped>();
        var columns = new List<int> { -2, -1, 0, 1, 2 };
        for (var k = 0; k < count; k++)
        {
            var column = columns[draw.Below(columns.Count)];
            columns.Remove(column);
            var floor = floors == 1 ? 0 : 1 + draw.Below(floors - 1);
            people.Add(new RescueTrapped(wall + along * (column * length / 5f), 1.9f + floor * Storey + 0.75f, floor, along));
        }

        return people;
    }

    // The thief: to a neighbouring crossroads, the one farthest from the police car (now and then another), along the
    // street to it round its bends, on and on.
    private void StepThief(RescueCall call, float seconds)
    {
        var police = Units.First(unit => unit.Kind == RescueKind.Police).Vehicle.Position;
        if (call.To is not { } to || Vector2.Distance(to, call.Position) < 1f)
        {
            if (call.Trail.Count > 0)
            {
                call.To = call.Trail[0];
                call.Trail.RemoveAt(0);
            }
            else
            {
                var town = City.Town;
                // (never through the roundabout: nobody runs over its island; and not into a dead end)
                var here = town.Junctions.Where(j => !j.Round).MinBy(j => Vector2.DistanceSquared(j.Position, call.Position))!;
                var near = TownMap.Around(here).Where(j => !j.Highway && !j.Round && !j.DeadEnd).DefaultIfEmpty(here).OrderByDescending(j => Vector2.Distance(j.Position, police)).ToList();
                var onNode = Vector2.Distance(call.Position, here.Position) < 1f;
                var next = onNode ? near[random.Next() < 0.75 ? 0 : random.Below(near.Count)] : here;
                call.To = next.Position;
                if (onNode && here.Arms.Select(here.StreetOf).FirstOrDefault(street => street!.Other(here) == next) is { Curved: true } street)
                {
                    // Round the bends of the street: its points from here on.
                    var points = street.From == here ? street.Points.Skip(1).ToList() : [.. street.Points.Reverse().Skip(1)];
                    call.To = points[0];
                    call.Trail.AddRange(points.Skip(1));
                }
            }

            to = call.To.Value;
        }

        var way = to - call.Position;
        var distance = way.Length();
        if (distance > 0f)
        {
            call.Heading = way / distance;
            call.Position += call.Heading * MathF.Min(distance, ThiefSpeed * seconds);
        }
    }
}

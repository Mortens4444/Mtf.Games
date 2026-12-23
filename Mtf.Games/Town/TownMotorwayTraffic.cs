using System.Drawing;
using System.Numerics;

namespace Mtf.Games.Town;

/// <summary>A vehicle of the motorway: its carriageway (1 the outer, -1 the inner), its lane and its place.</summary>
public sealed class TownMotorwayCar
{
    internal TownMotorwayCar(int id, int way, int lane, float s, float wish, bool lorry, Color paint, TownCarModel model, float think)
    {
        Id = id;
        Way = way;
        Lane = lane;
        S = s;
        Speed = wish;
        Wish = wish;
        Lorry = lorry;
        Paint = paint;
        Model = model;
        Think = think;
        D = TownMotorwayTraffic.Across(way, lane);
        (Length, Width) = lorry ? (16.5f, 2.55f) : TownTrafficCar.SizeOf(model);
    }

    public int Id { get; }

    /// <summary>1 on the outer carriageway (along the ring), -1 on the inner one.</summary>
    public int Way { get; }

    /// <summary>1 the left lane, 0 the right one.</summary>
    public int Lane { get; internal set; }

    /// <summary>The lane it leaves while it changes lanes, or null.</summary>
    public int? From { get; internal set; }

    /// <summary>How far its lane change is, from 0 to 1.</summary>
    public float Change { get; internal set; }

    /// <summary>Its place along the ring.</summary>
    public float S { get; internal set; }

    /// <summary>Its place across the ring.</summary>
    public float D { get; internal set; }

    /// <summary>Metres per second.</summary>
    public float Speed { get; internal set; }

    /// <summary>The speed it would like to drive.</summary>
    public float Wish { get; }

    public bool Lorry { get; }

    public Color Paint { get; }

    public TownCarModel Model { get; }

    public float Length { get; }

    public float Width { get; }

    /// <summary>The seconds it stands after it was hit.</summary>
    public float Stunned { get; set; }

    public bool Braking { get; internal set; }

    internal float Think { get; set; }
}

/// <summary>
/// The traffic of the motorway (the browser version's motorway_traffic.js): <see cref="Count"/> vehicles on each
/// carriageway, a third of them lorries (80 to 86 km/h), the cars 108 to 138 km/h, never leaving the ring. Each follows
/// the one ahead in its lane by the intelligent driver model (its wished speed, a time gap, a jam distance, a
/// comfortable braking) and changes lanes by MOBIL: when the other lane lets it go faster (it overtakes on the left),
/// or, keeping right, when the right lane is as good, and only when the one behind in that lane need not brake hard.
/// The player's car is in the lanes too: it is followed and passed.
/// </summary>
public sealed class TownMotorwayTraffic
{
    public const int Count = 34;
    private const float CarAcceleration = 1.6f;
    private const float LorryAcceleration = 0.7f;
    private const float Brake = 2.5f;
    private const float TimeGap = 1.4f;
    private const float Jam = 4f;
    private const float ChangeSeconds = 3f;
    private const float Safe = -3f;
    private const float Bias = 0.35f;
    private const float ThinkSeconds = 1f;

    private static readonly Color[] Paints =
    [
        TownMap.Hex(0x2f6fb5), TownMap.Hex(0xd9d9d9), TownMap.Hex(0x3b3b3b), TownMap.Hex(0x9c2a2a), TownMap.Hex(0x2e7d4f),
        TownMap.Hex(0xa8adb3), TownMap.Hex(0x6d4c9e), TownMap.Hex(0xf2f2f2), TownMap.Hex(0x1f3550), TownMap.Hex(0xe8742a)
    ];

    private static readonly TownCarModel[] Models =
        [TownCarModel.Sedan, TownCarModel.Estate, TownCarModel.Suv, TownCarModel.Hatchback, TownCarModel.Sedan, TownCarModel.Coupe, TownCarModel.Van];

    private readonly List<TownMotorwayCar> cars = [];

    public TownMotorwayTraffic(TownMotorway motorway, TownRandom random, int count = Count)
    {
        ArgumentNullException.ThrowIfNull(random);
        Motorway = motorway ?? throw new ArgumentNullException(nameof(motorway));
        foreach (var way in (ReadOnlySpan<int>)[1, -1])
        {
            for (var k = 0; k < count; k++)
            {
                var lorry = random.Next() < 0.3;
                var wish = (lorry ? 80f + random.NextSingle() * 6f : 108f + random.NextSingle() * 30f) / 3.6f;
                var lane = lorry || random.Next() < 0.7 ? 0 : 1;
                var s = (k + random.NextSingle() * 0.4f) * motorway.Total / count;
                var id = cars.Count;
                cars.Add(new TownMotorwayCar(1000 + id, way, lane, s, wish, lorry, lorry ? TownMap.Hex(0xe6e6e6) : Paints[id % Paints.Length],
                    Models[id % Models.Length], random.NextSingle()));
            }
        }
    }

    public TownMotorway Motorway { get; }

    public IReadOnlyList<TownMotorwayCar> Cars => cars;

    /// <summary>The place across the ring of a lane: 1 the left, 0 the right, on a carriageway.</summary>
    public static float Across(int way, int lane) => way * (lane == 1 ? TownMotorway.LeftLane : TownMotorway.RightLane);

    /// <summary>Where a vehicle is, with its heading (a little askew while it changes lanes).</summary>
    public TownPose PoseOf(TownMotorwayCar car)
    {
        ArgumentNullException.ThrowIfNull(car);
        var point = Motorway.PointAt(car.S, car.D);
        var forward = point.Heading * car.Way;
        if (car.From is not { } from || car.Speed < 0.5f)
        {
            return new TownPose(point.Position, forward);
        }

        var side = (Across(car.Way, car.Lane) - Across(car.Way, from)) / ChangeSeconds;
        var right = TownMap.RightOf(point.Heading);
        return new TownPose(point.Position, Vector2.Normalize(forward * car.Speed + right * side));
    }

    public TownObstacle ObstacleOf(TownMotorwayCar car)
    {
        var pose = PoseOf(car);
        return new TownObstacle(pose.Position, pose.Heading, car.Length, car.Width, true);
    }

    /// <summary>
    /// One step. The player is in the lanes when on the ring: its place across, its speed along its carriageway.
    /// </summary>
    public void Step(float seconds, TownMotorwayPlace? player = null, float playerSpeed = 0f)
    {
        var others = new List<Mover>(cars.Count + 1);
        others.AddRange(cars.Select(car => new Mover(car.Way, car.S, car.D, car.Speed, car.Length, car)));
        if (player is { Part: TownMotorwayPart.Ring } at && MathF.Abs(at.D) > 2.5f)
        {
            others.Add(new Mover(MathF.Sign(at.D) >= 0 ? 1 : -1, at.S, at.D, MathF.Max(0f, playerSpeed * at.Along), 4.5f, null));
        }

        foreach (var car in cars)
        {
            var before = car.Speed;
            if (car.Stunned > 0f)
            {
                car.Stunned -= seconds;
                car.Speed = 0f;
                continue;
            }

            car.Think += seconds;
            if (car.Think > ThinkSeconds && car.From is null)
            {
                car.Think = 0f;
                Consider(car, others);
            }

            var acceleration = Idm(car, car.Speed, car.Wish, Near(car, others, car.Lane));
            if (car.From is { } from)
            {
                acceleration = MathF.Min(acceleration, Idm(car, car.Speed, car.Wish, Near(car, others, from)));
            }

            car.Speed = MathF.Max(0f, car.Speed + MathF.Max(-9f, acceleration) * seconds);
            car.Braking = car.Speed < before - 0.02f;
            car.S = Motorway.Wrap(car.S + car.Way * car.Speed * seconds / Motorway.Stretch(car.S, car.D));
            if (car.From is { } leaving)
            {
                car.Change = MathF.Min(1f, car.Change + seconds / ChangeSeconds);
                var u = car.Change * car.Change * (3f - 2f * car.Change);
                car.D = Across(car.Way, leaving) + (Across(car.Way, car.Lane) - Across(car.Way, leaving)) * u;
                if (car.Change >= 1f)
                {
                    car.From = null;
                }
            }
        }
    }

    private readonly record struct Mover(int Way, float S, float D, float Speed, float Length, TownMotorwayCar? Car);

    // The lanes a vehicle at d takes: 1 the left, 0 the right (both while it crosses the line).
    private static bool InLane(Mover mover, int lane)
    {
        var d = mover.D * mover.Way;
        return lane == 1 ? d > 0f && d < TownMotorway.LeftLane + TownMotorway.LaneWidth / 2f + 0.9f
            : d > TownMotorway.RightLane - TownMotorway.LaneWidth / 2f - 0.9f && d < TownMotorway.Edge + 0.9f;
    }

    // The nearest mover ahead (or behind) in a lane, and the gap to it.
    private (Mover Other, float Gap)? Near(TownMotorwayCar car, List<Mover> all, int lane, bool behind = false)
    {
        (Mover, float)? best = null;
        foreach (var other in all)
        {
            if (other.Car == car || other.Way != car.Way || !InLane(other, lane))
            {
                continue;
            }

            var ahead = Motorway.Wrap((other.S - car.S) * car.Way);
            var distance = behind ? Motorway.Total - ahead : ahead;
            var gap = distance - (car.Length + other.Length) / 2f;
            if (distance < 400f && (best is null || gap < best.Value.Item2))
            {
                best = (other, gap);
            }
        }

        return best;
    }

    // The intelligent driver model: the acceleration of a vehicle behind its leader.
    private static float Idm(TownMotorwayCar car, float speed, float wish, (Mover Other, float Gap)? lead)
    {
        var a = car.Lorry ? LorryAcceleration : CarAcceleration;
        var free = 1f - MathF.Pow(speed / MathF.Max(1f, wish), 4f);
        if (lead is not { } leader)
        {
            return a * free;
        }

        var star = Jam + speed * TimeGap + speed * (speed - leader.Other.Speed) / (2f * MathF.Sqrt(a * Brake));
        return a * (free - MathF.Pow(MathF.Max(0f, star) / MathF.Max(0.5f, leader.Gap), 2f));
    }

    // MOBIL: to the other lane when it is better by more than the bias against the left, the one behind not braking hard.
    private void Consider(TownMotorwayCar car, List<Mover> all)
    {
        var to = 1 - car.Lane;
        if (Near(car, all, to, true) is { } back)
        {
            var follower = back.Other.Car;
            var behindBrakes = follower is null ? 0f : Idm(follower, follower.Speed, follower.Wish, (new Mover(car.Way, car.S, car.D, car.Speed, car.Length, car), back.Gap));
            if (back.Gap < 6f || behindBrakes < Safe)
            {
                return;
            }
        }

        var gain = Idm(car, car.Speed, car.Wish, Near(car, all, to)) - Idm(car, car.Speed, car.Wish, Near(car, all, car.Lane)) + (to == 0 ? Bias : -Bias);
        if (gain > 0.2f)
        {
            car.From = car.Lane;
            car.Lane = to;
            car.Change = 0f;
        }
    }
}

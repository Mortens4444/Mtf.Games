using Mtf.Games.Town;
using System.Drawing;
using System.Numerics;

namespace Mtf.Games.Rescue;

/// <summary>The kinds of the rescue units, in the order of their number keys.</summary>
public enum RescueKind
{
    Fire,
    Police,
    Ambulance
}

/// <summary>A station: its building, and its bay in the lane in front of it where its unit waits.</summary>
public sealed record RescueStation(RescueKind Kind, TownBuilding Building, TownPose Bay);

/// <summary>
/// The town of the rescue game: the town of the driving game (the browser version shares it the same way), on the grid
/// or the varied one with its winding streets. Three of its lots are the fire station, the police station and the
/// hospital, each with its bay in the lane in front of it, on a plain street (not the school's, not the one-way one,
/// not the one without overtaking).
/// </summary>
public sealed class RescueCity
{
    private static readonly (int Column, int Row)[] FireBlocks = [(1, 1), (1, 2), (0, 1), (2, 1)];
    private static readonly (int Column, int Row)[] PoliceBlocks = [(3, 1), (3, 2), (2, 0), (4, 1)];
    private static readonly (int Column, int Row)[] HospitalBlocks = [(2, 3), (1, 3), (3, 3), (2, 4)];

    // How far ahead of a bay its lane must run on: room for the long fire engine's first turn.
    private const float Room = 45f;

    private readonly Dictionary<RescueKind, RescueStation> stations = [];

    public RescueCity(int seed, TownLayout layout = TownLayout.Grid)
    {
        Town = new TownMap(seed, layout);
        var taken = new HashSet<string>();
        if (layout == TownLayout.Grid)
        {
            Add(RescueKind.Fire, FireBlocks, new Vector3(20f, 16f, 9f), TownMap.Hex(0xb33a2e), TownMap.Hex(0x8e2a22), taken);
            Add(RescueKind.Police, PoliceBlocks, new Vector3(18f, 15f, 10f), TownMap.Hex(0x2f5d9a), TownMap.Hex(0x23466f), taken);
            Add(RescueKind.Ambulance, HospitalBlocks, new Vector3(20f, 20f, 22f), TownMap.Hex(0xf2f2ee), TownMap.Hex(0xd6d6d0), taken);
        }
        else
        {
            // Apart in the town: the fire station in its north-west, the police in its north-east, the hospital in its south.
            Place(RescueKind.Fire, new Vector2(0.3f, 0.32f), new Vector3(20f, 16f, 9f), TownMap.Hex(0xb33a2e), TownMap.Hex(0x8e2a22), taken);
            Place(RescueKind.Police, new Vector2(0.72f, 0.3f), new Vector3(18f, 15f, 10f), TownMap.Hex(0x2f5d9a), TownMap.Hex(0x23466f), taken);
            Place(RescueKind.Ambulance, new Vector2(0.5f, 0.72f), new Vector3(20f, 20f, 22f), TownMap.Hex(0xf2f2ee), TownMap.Hex(0xd6d6d0), taken);
        }

        Houses = [.. Town.Lots.Where(lot => lot.House is not null && !taken.Contains(lot.Key)).Select(lot => lot.House!)];
        Reachable = [.. Town.Lots.Where(lot => lot.House is not null && !taken.Contains(lot.Key) && lot.Street is not ({ From.DeadEnd: true } or { To.DeadEnd: true }))
            .Select(lot => lot.House!)];
        Buildings = [.. Houses, .. stations.Values.Select(station => station.Building)];
        Trees = [.. Town.Lots.Where(lot => !taken.Contains(lot.Key)).Select(lot => lot.Tree)
            .Where(tree => layout == TownLayout.Grid || stations.Values.All(station => station.Building.DistanceTo(tree) > 1.5f))];
    }

    public TownMap Town { get; }

    public IReadOnlyList<TownBuilding> Houses { get; }

    /// <summary>The houses a fire may break out in: not the ones along a dead end, where the long fire engine cannot turn round.</summary>
    public IReadOnlyList<TownBuilding> Reachable { get; }

    public IReadOnlyList<TownBuilding> Buildings { get; }

    public IReadOnlyList<Vector2> Trees { get; }

    public IReadOnlyDictionary<RescueKind, RescueStation> Stations => stations;

    /// <summary>A point at a kerb of a random street of the town (not of a dead end).</summary>
    public Vector2 StreetPoint(TownRandom random)
    {
        ArgumentNullException.ThrowIfNull(random);
        var streets = Town.Streets.Where(street => !street.Highway && !street.From.DeadEnd && !street.To.DeadEnd).ToList();
        var street = streets[random.Below(streets.Count)];
        var t = 0.2f + random.NextSingle() * 0.6f;
        var side = random.Next() < 0.5 ? -1f : 1f;
        var offset = side * (TownMap.Road / 2f - 1.2f);
        if (Town.Layout == TownLayout.Grid)
        {
            var a = street.From.Position;
            var b = street.To.Position;
            return street.Arm == 1 ? new Vector2(a.X + (b.X - a.X) * t, a.Y + offset) : new Vector2(a.X + offset, a.Y + (b.Y - a.Y) * t);
        }

        var pose = street.PoseAt(street.Length * t);
        return pose.Position + TownMap.RightOf(pose.Heading) * offset;
    }

    /// <summary>The lane in front of a building: on its street, on the building's side of the middle line.</summary>
    public static Vector2 FrontOf(TownBuilding building)
    {
        ArgumentNullException.ThrowIfNull(building);
        if (building.Front is { } front)
        {
            return front + Vector2.Normalize(building.Middle - front) * 1.5f;
        }

        // A building of the grid without its street: the one on its lot's open side.
        var east = building.X % TownMap.Block > TownMap.Block / 2f;
        var street = (MathF.Floor(building.X / TownMap.Block) + (east ? 1 : 0)) * TownMap.Block;
        return new Vector2(street + (east ? -1.5f : 1.5f), building.Z);
    }

    /// <summary>The way along the street in front of a building (a unit vector): the way its street side wall runs.</summary>
    public static Vector2 WallOf(TownBuilding building)
    {
        ArgumentNullException.ThrowIfNull(building);
        if (building.Front is not { } front)
        {
            return Vector2.UnitY;
        }

        // (one way of the two along the wall, the same for both sides of a street)
        var wall = TownMap.RightOf(Snap(building, front - building.Middle));
        return wall.X + wall.Y < 0f ? -wall : wall;
    }

    /// <summary>The middle of the street side wall of a building, so far out of it.</summary>
    public static Vector2 StreetWall(TownBuilding building, float beyond)
    {
        ArgumentNullException.ThrowIfNull(building);
        var toward = building.Front is { } front
            ? Snap(building, front - building.Middle)
            : new Vector2(building.X % TownMap.Block > TownMap.Block / 2f ? 1f : -1f, 0f);
        var half = MathF.Abs(Vector2.Dot(toward, building.Facing)) > 0.5f ? building.Width / 2f : building.Depth / 2f;
        return building.Middle + toward * (half + beyond);
    }

    // The side of a building that faces a way: along its width or across it.
    private static Vector2 Snap(TownBuilding building, Vector2 toward)
    {
        var along = Vector2.Dot(toward, building.Facing);
        var across = Vector2.Dot(toward, TownMap.RightOf(building.Facing));
        return MathF.Abs(along) >= MathF.Abs(across) ? building.Facing * MathF.Sign(along) : TownMap.RightOf(building.Facing) * MathF.Sign(across);
    }

    private void Add(RescueKind kind, (int Column, int Row)[] blocks, Vector3 size, Color wall, Color roof, HashSet<string> taken)
    {
        // A lot whose bay faces the street's far end: room for the long fire engine's first turn.
        static bool Roomy(TownLot lot) => (lot.X % TownMap.Block > TownMap.Block / 2f) == (lot.Z % TownMap.Block < TownMap.Block / 2f);
        var lot = blocks.SelectMany(block => Town.Lots.Where(l => l.Column == block.Column && l.Row == block.Row))
            .FirstOrDefault(l => !taken.Contains(l.Key) && Roomy(l) && Plain(l))
            ?? Town.Lots.First(l => !taken.Contains(l.Key) && Roomy(l));
        taken.Add(lot.Key);
        var east = lot.X % TownMap.Block > TownMap.Block / 2f;
        var street = (MathF.Floor(lot.X / TownMap.Block) + (east ? 1 : 0)) * TownMap.Block;

        // A lot east of its street faces the southbound lane, one west of it the northbound one.
        var bay = new TownPose(new Vector2(street + (east ? -TownMap.Lane : TownMap.Lane), lot.Z), east ? Vector2.UnitY : -Vector2.UnitY);
        var building = new TownBuilding(lot.Key, lot.X, lot.Z, size.X, size.Y, size.Z, wall, roof) { FlatRoof = true, Front = lot.Front };
        stations[kind] = new RescueStation(kind, building, bay);
    }

    // The street beside a lot is a plain one.
    private bool Plain(TownLot lot)
    {
        var east = lot.X % TownMap.Block > TownMap.Block / 2f;
        var column = (int)MathF.Floor(lot.X / TownMap.Block) + (east ? 1 : 0);
        var row = (int)MathF.Floor(lot.Z / TownMap.Block);
        var street = Town.JunctionAt(column, row)?.StreetOf(0);
        return street is { School: false, OneWay: 0, NoOvertaking: false };
    }

    // A station of the varied town: on the lot nearest a part of the town (given as fractions of its size) that lies
    // along a plain street between two ordinary crossroads, with room ahead of its bay, where the building (its long
    // side along the street) keeps off the roads, the pavements and the other stations. The houses it stands on go.
    private void Place(RescueKind kind, Vector2 where, Vector3 size, Color wall, Color roof, HashSet<string> taken)
    {
        static bool Plain(TownStreet street) => street is { School: false, OneWay: 0, NoOvertaking: false, Stop: 0, Perimeter: false, Main: false } &&
            !street.From.Round && !street.To.Round && !street.From.DeadEnd && !street.To.DeadEnd && street.From.ArmCount <= 4 && street.To.ArmCount <= 4;
        var target = where * Town.Size;
        var width = MathF.Max(size.X, size.Y);
        var depth = MathF.Min(size.X, size.Y);
        foreach (var lot in Town.Lots.Where(lot => lot.Street is { } street && Plain(street) && !taken.Contains(lot.Key)).OrderBy(lot => Vector2.Distance(lot.Front, target)))
        {
            var street = lot.Street!;
            var front = street.PoseAt(lot.Along);
            var normal = Vector2.Normalize(new Vector2(lot.X, lot.Z) - lot.Front);

            // The lane beside the lot: the lot lies on its right.
            var heading = new Vector2(normal.Y, -normal.X);
            var ahead = Vector2.Dot(heading, front.Heading) > 0f
                ? street.Length - lot.Along - street.To.StopOf(street.ToArm)
                : lot.Along - street.From.StopOf(street.Arm);
            var behind = street.Length - street.From.StopOf(street.Arm) - street.To.StopOf(street.ToArm) - ahead;
            if (ahead < Room || behind < width / 2f + 4f)
            {
                continue;
            }

            var middle = lot.Front + normal * (TownMap.Road / 2f + TownMap.Pavement + 2.6f + depth / 2f);
            var building = new TownBuilding(lot.Key, middle.X, middle.Y, width, depth, size.Z, wall, roof) { FlatRoof = true, Facing = front.Heading, Front = lot.Front };
            var outline = building.Corners(1f);
            var points = outline.Concat(outline.Select((corner, k) => (corner + outline[(k + 1) % 4]) / 2f)).Append(middle);
            if (points.Any(point => Town.IsOnRoad(point) || Town.IsOnPavement(point)) ||
                stations.Values.Any(station => Vector2.Distance(station.Building.Middle, middle) < 80f))
            {
                continue;
            }

            taken.Add(lot.Key);
            foreach (var other in Town.Lots.Where(other => other.House is { } house && building.Overlaps(house, 1.5f)))
            {
                taken.Add(other.Key);
            }

            stations[kind] = new RescueStation(kind, building, new TownPose(lot.Front + normal * TownMap.Lane, heading));
            return;
        }

        throw new InvalidOperationException($"The town has no lot for the {kind} station.");
    }
}

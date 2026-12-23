using System.Drawing;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace Mtf.Games.Town;

/// <summary>The kinds of flat ground of a town, in the order they lie on one another: a later one covers an earlier one.</summary>
public enum TownSurfaceKind
{
    /// <summary>The pavements beside the streets, round the roundabout and the car park.</summary>
    Pavement,

    /// <summary>The kerbstones between the pavements and the road.</summary>
    Kerb,

    /// <summary>The asphalt: the streets, the crossroads, the car park, the bus bays, the motorway and its ramps.</summary>
    Road,

    /// <summary>The strip of grass between the carriageways of the motorway.</summary>
    Median,

    /// <summary>The paint on the road: the lines, the stop lines, the arrows, the zebra, the bays of the car park.</summary>
    Marking,

    /// <summary>The grass island of the roundabout.</summary>
    Island,

    /// <summary>
    /// The bed of the tram line, paved. It lies under the pavements and the roads (it was added after them to this
    /// list): the crossings are asphalt over it.
    /// </summary>
    TramBed,

    /// <summary>The gravel bed of the railway with its sleepers, under the roads as <see cref="TramBed"/> is.</summary>
    Ballast,

    /// <summary>The steel of the rails: over everything, the asphalt of the crossings too.</summary>
    Rail
}

/// <summary>
/// The ground of one kind as triangles lying flat: its points on the map (x to the east, z to the south, in metres) and
/// three indices of them for every triangle. Every triangle turns the same way: its face looks up in a right-handed
/// frame of x east, y up, z south. Triangles of one kind may lie over one another.
/// </summary>
public sealed record TownSurface(TownSurfaceKind Kind, IReadOnlyList<Vector2> Points, IReadOnlyList<int> Triangles);

/// <summary>The traffic signs of a town.</summary>
public enum TownSignKind
{
    /// <summary>STOP: the red octagon.</summary>
    Stop,

    /// <summary>Give way: the triangle standing on its point.</summary>
    GiveWay,

    /// <summary>The main road: the yellow square on its corner.</summary>
    PriorityRoad,

    /// <summary>No left turn, on the pole of the crossroads' sign, below it.</summary>
    NoLeftTurn,

    /// <summary>A dead end, at the way into it.</summary>
    DeadEnd,

    /// <summary>The warning before a crossroads of equal roads: a triangle with a cross.</summary>
    EqualCrossroads,

    /// <summary>The warning of bends: a triangle with a winding line.</summary>
    Bends,

    /// <summary>A speed limit: its number is the <see cref="TownSign.Text"/>.</summary>
    SpeedLimit,

    /// <summary>A one-way street, at its way in.</summary>
    OneWay,

    /// <summary>No entry, at the way out of a one-way street.</summary>
    NoEntry,

    /// <summary>A bus stop, at the start of its bay.</summary>
    BusStop,

    /// <summary>The board with the name of the town where it begins.</summary>
    TownBegins,

    /// <summary>The crossed board where the town ends.</summary>
    TownEnds,

    /// <summary>The motorway begins: the blue square with the white bridge over the road, at the entry ramp.</summary>
    Motorway,

    /// <summary>The motorway ends: its sign crossed with a red bar, where the exit ramp meets the link road.</summary>
    MotorwayEnds,

    /// <summary>The St Andrew's cross of a level crossing of a railway, red and white, close before the track.</summary>
    LevelCrossing,

    /// <summary>The warning before a level crossing with barriers: a triangle with a fence.</summary>
    RailwayWarning,

    /// <summary>The warning before a tram crossing: a triangle with a tram.</summary>
    TramWarning
}

/// <summary>
/// A traffic sign on its pole: where the pole stands, the way the face of the sign looks (a unit vector, toward the
/// drivers it speaks to), and the height of the middle of its plate over the ground.
/// </summary>
public sealed record TownSign(TownSignKind Kind, Vector2 Position, Vector2 Facing, float Height = TownScenery.SignHeight)
{
    /// <summary>What is written on it: the number of a speed limit.</summary>
    public string Text { get; init; } = string.Empty;
}

/// <summary>
/// A traffic light on its pole beside an arm of a crossroads: where it stands, the way it looks (toward the drivers
/// who arrive by the arm), and the crossroads (its number in <see cref="TownMap.Junctions"/>) and the arm it rules.
/// What it shows at a time is in <see cref="TownMoment.Lights"/>, at the same place of the list.
/// </summary>
public sealed record TownSignal(Vector2 Position, Vector2 Facing, int Junction, int Arm);

/// <summary>The shelter of a bus stop behind the pavement: its middle, the way its street runs, its length along the street and its depth.</summary>
public sealed record TownShelter(Vector2 Position, Vector2 Heading, float Length = 6f, float Depth = 1.8f);

/// <summary>A place of the town with a name: where it is, and the building it is (its number in <see cref="TownScenery.Buildings"/>), or -1.</summary>
public sealed record TownSceneryPlace(string Name, Vector2 Position, int Building = -1);

/// <summary>
/// What stands still in a town, told without a way of drawing it: for a host that shows the town itself, in three
/// dimensions, with models of its own (<see cref="Interfaces.ISceneContext"/>). The ground as flat triangles by its
/// kinds; the buildings, the trees, the signs, the traffic lights, the bus shelters and the guard rails by their
/// places and sizes. The map is in metres, x to the east and z to the south (<see cref="Vector2.Y"/>), heights up from
/// the ground. What moves is a <see cref="TownMoment"/>.
/// </summary>
public sealed partial class TownScenery
{
    /// <summary>The height of a storey of a building: its windows are a row on every storey.</summary>
    public const float Storey = 3.2f;

    /// <summary>How high the top of a pitched roof stands over the walls.</summary>
    public const float RoofRise = 3.6f;

    /// <summary>The height of the middle of a sign's plate (the second sign of a pole hangs at <see cref="LowSignHeight"/>).</summary>
    public const float SignHeight = 2.5f;

    /// <summary>The height of a sign below another one on the same pole.</summary>
    public const float LowSignHeight = 1.6f;

    /// <summary>The height of the middle of a traffic light's box of lamps.</summary>
    public const float SignalHeight = 3f;

    /// <summary>The height of a tree's trunk; its crown is a ball of <see cref="TreeCrown"/> metres over it.</summary>
    public const float TreeTrunk = 2.6f;

    /// <summary>The radius of a tree's crown.</summary>
    public const float TreeCrown = 2.5f;

    /// <summary>The height of the top of a guard rail.</summary>
    public const float RailHeight = 0.8f;

    private readonly Dictionary<string, int> numbers = [];

    private TownScenery(TownMap town, IReadOnlyList<TownBuilding> buildings, IReadOnlyList<Vector2> trees)
    {
        Town = town;
        Buildings = buildings;
        Trees = trees;
        Extent = town.Extent;
        Bounds = town.Bounds;
        for (var k = 0; k < buildings.Count; k++)
        {
            numbers[buildings[k].Key] = k;
        }
    }

    // The town it tells of: the moments read the lights from it.
    internal TownMap Town { get; }

    /// <summary>The whole ground, grass where nothing else lies on it: the town, the roads out of it and the motorway.</summary>
    public RectangleF Extent { get; }

    /// <summary>The town itself with the country round it, without the motorway.</summary>
    public RectangleF Bounds { get; }

    /// <summary>The ground by its kinds, one mesh for each, in the order they lie on one another.</summary>
    public IReadOnlyList<TownSurface> Ground { get; private set; } = [];

    /// <summary>The buildings: boxes by their middle, the way they face, their width, depth and height, their walls and roofs.</summary>
    public IReadOnlyList<TownBuilding> Buildings { get; }

    /// <summary>The trees: where their trunks stand.</summary>
    public IReadOnlyList<Vector2> Trees { get; }

    public IReadOnlyList<TownSign> Signs { get; private set; } = [];

    /// <summary>The traffic lights.</summary>
    public IReadOnlyList<TownSignal> Signals { get; private set; } = [];

    /// <summary>The shelters of the bus stops.</summary>
    public IReadOnlyList<TownShelter> Shelters { get; private set; } = [];

    /// <summary>The guard rails of the motorway: lines along the ground, each a rail <see cref="RailHeight"/> high on its posts.</summary>
    public IReadOnlyList<IReadOnlyList<Vector2>> Rails { get; private set; } = [];

    /// <summary>The rail lines: their beds and tracks are on the <see cref="Ground"/>, the trams and trains in the moments.</summary>
    public IReadOnlyList<TownRailLine> RailLines => Town.RailLines;

    /// <summary>
    /// The crossings of the rail lines with the roads, in the order of <see cref="TownMoment.Crossings"/>. Each has two
    /// ways onto it (<see cref="TownRailCrossing.Approaches"/>): at a level crossing a post with the lamps under the St
    /// Andrew's cross (its sign is in <see cref="Signs"/>) and a half barrier of <see cref="TownRailCrossing.ArmLength"/>
    /// metres turning on its pivot, <see cref="BarrierHeight"/> metres up, from standing to lying across the right half
    /// of the road.
    /// </summary>
    public IReadOnlyList<TownRailCrossing> RailCrossings => Town.RailCrossings;

    /// <summary>The height of a half barrier's pivot, and of its arm when it is down.</summary>
    public const float BarrierHeight = 1f;

    /// <summary>The places with a name: the car park, the roundabout, the zebra, and the buildings the game names.</summary>
    public IReadOnlyList<TownSceneryPlace> Places { get; private set; } = [];

    /// <summary>
    /// The scenery of a town with these buildings and trees (a game may have changed the town's own), the zebra when
    /// the game has one, and the names the game gives to some buildings (a station, a hospital).
    /// </summary>
    public static TownScenery Of(TownMap town, IReadOnlyList<TownBuilding> buildings, IReadOnlyList<Vector2> trees, TownCrossing? zebra = null,
        Func<TownBuilding, string?>? names = null)
    {
        ArgumentNullException.ThrowIfNull(town);
        ArgumentNullException.ThrowIfNull(buildings);
        ArgumentNullException.ThrowIfNull(trees);
        var scenery = new TownScenery(town, buildings, trees);
        scenery.Ground = GroundOf(town, zebra);
        scenery.LayRoadside(town);
        scenery.Rails = RailsOf(town.Motorway);
        var places = new List<TownSceneryPlace>
        {
            new("Car park", new Vector2(TownMap.CarPark.X + TownMap.CarPark.Width / 2f, TownMap.CarPark.Y + TownMap.CarPark.Height / 2f)),
            new("Roundabout", town.Ring.Position)
        };
        if (zebra is not null)
        {
            places.Add(new TownSceneryPlace("Zebra crossing", zebra.Position));
        }

        for (var k = 0; k < buildings.Count && names is not null; k++)
        {
            if (names(buildings[k]) is { Length: > 0 } name)
            {
                places.Add(new TownSceneryPlace(name, buildings[k].Middle, k));
            }
        }

        scenery.Places = places;
        return scenery;
    }

    /// <summary>The number of a building in <see cref="Buildings"/>, or -1.</summary>
    public int IndexOf(TownBuilding building)
    {
        ArgumentNullException.ThrowIfNull(building);
        return numbers.TryGetValue(building.Key, out var number) ? number : -1;
    }

    private static readonly ConditionalWeakTable<TownMap, IReadOnlyList<TownSign>> SignsOfTowns = [];

    /// <summary>
    /// The traffic signs of a town, as every scenery of it has them (<see cref="Signs"/>): worked out once for a town,
    /// so the views from above and from the driver's seat stand the same signs in the same places.
    /// </summary>
    public static IReadOnlyList<TownSign> SignsOf(TownMap town)
    {
        ArgumentNullException.ThrowIfNull(town);
        return SignsOfTowns.GetValue(town, built => RoadSigns(built).Signs);
    }

    // The signs and the lights at the crossroads and along the streets, the bus stops with their shelters, the boards
    // of the town.
    private void LayRoadside(TownMap town)
    {
        var (_, signals, shelters) = RoadSigns(town);
        Signs = SignsOf(town);
        Signals = signals;
        Shelters = shelters;
    }

    private static (List<TownSign> Signs, List<TownSignal> Signals, List<TownShelter> Shelters) RoadSigns(TownMap town)
    {
        var signs = new List<TownSign>();
        var signals = new List<TownSignal>();
        var shelters = new List<TownShelter>();
        for (var number = 0; number < town.Junctions.Count; number++)
        {
            var junction = town.Junctions[number];
            foreach (var arm in junction.Arms)
            {
                // On the right of the drivers who arrive by the arm, a little before its stop line, facing them.
                var inbound = junction.Inbound(arm);
                var at = junction.Position - inbound * (junction.StopOf(arm) + 1.6f) + TownMap.RightOf(inbound) * (TownMap.Road / 2f + 1f);
                if (junction.Lights)
                {
                    signals.Add(new TownSignal(at, -inbound, number, arm));
                    continue;
                }

                TownSignKind? kind = junction.ControlOf(arm) switch
                {
                    TownControl.Stop => TownSignKind.Stop,
                    TownControl.Yield => TownSignKind.GiveWay,
                    TownControl.Main => TownSignKind.PriorityRoad,
                    _ => null
                };
                if (kind is { } control)
                {
                    signs.Add(new TownSign(control, at, -inbound));
                }

                if (junction.NoLeftTurn(arm))
                {
                    signs.Add(new TownSign(TownSignKind.NoLeftTurn, at, -inbound, LowSignHeight));
                }
            }
        }

        foreach (var street in town.Streets)
        {
            // A sign beside the street a little beyond an end of it, for the drivers who leave that crossroads.
            TownSign Leaving(TownSignKind kind, TownJunction end, float beyond, string text = "")
            {
                var (at, outward) = TownView.Roadside(street, end, beyond);
                return new TownSign(kind, at, -outward) { Text = text };
            }

            if (street.From.DeadEnd || street.To.DeadEnd)
            {
                signs.Add(Leaving(TownSignKind.DeadEnd, street.From.DeadEnd ? street.To : street.From, 3f));
            }

            foreach (var end in (ReadOnlySpan<TownJunction>)[street.From, street.To])
            {
                // Before the crossroads of equal roads, for the drivers who arrive at it.
                if (end == town.Star && !street.Other(end).DeadEnd)
                {
                    var (at, outward) = TownView.Roadside(street, end, 14f, arriving: true);
                    signs.Add(new TownSign(TownSignKind.EqualCrossroads, at, outward));
                }

                if (street.School)
                {
                    signs.Add(Leaving(TownSignKind.SpeedLimit, end, 3f, "30"));
                }
            }

            if (street == town.Hill)
            {
                signs.Add(Leaving(TownSignKind.SpeedLimit, street.From, 9f, ((int)street.Limit).ToString(System.Globalization.CultureInfo.InvariantCulture)));
                signs.Add(Leaving(TownSignKind.Bends, street.From, 15f));
            }

            if (street.OneWay != 0)
            {
                var entry = street.OneWay == 1 ? street.From : street.To;
                signs.Add(Leaving(TownSignKind.OneWay, entry, 3f));
                signs.Add(Leaving(TownSignKind.NoEntry, street.Other(entry), 3f));
            }

            // Out of the town the main road's sign stands again after every crossroads it keeps the right of way at.
            if (street.Highway && street != town.Hill)
            {
                foreach (var end in (ReadOnlySpan<TownJunction>)[street.From, street.To])
                {
                    if (end.ArmCount > 2 && end.ControlOf(end.ArmTo(street)) == TownControl.Main)
                    {
                        signs.Add(Leaving(TownSignKind.PriorityRoad, end, 12f));
                    }
                }
            }

            if (street.Stop != 0)
            {
                var bay = TownMap.BayOf(street);
                var outward = TownMap.RightOf(bay.Heading);
                var middle = street.Middle;
                shelters.Add(new TownShelter(middle + outward * (TownMap.Road / 2f + TownMap.Pavement + 1.6f), bay.Heading));
                signs.Add(new TownSign(TownSignKind.BusStop, middle - bay.Heading * (TownMap.BayHalf - 1f) + outward * (TownMap.BayOffset + 2.55f), -bay.Heading));
            }
        }

        // Where the main road leaves the town to the east: the board of the town on the right of those who come in, the
        // crossed one on the right of those who go out, and the limit of the open road beyond it.
        foreach (var row in (ReadOnlySpan<int>)[town.HighwayRows.North, town.HighwayRows.South])
        {
            if (town.JunctionAt(town.Span - 1, row) is not { } edge)
            {
                continue;
            }

            var outward = edge.Position + new Vector2(TownMap.Box + 8f, TownMap.Road / 2f + 1.2f);
            signs.Add(new TownSign(TownSignKind.TownBegins, edge.Position + new Vector2(TownMap.Box + 12f, -(TownMap.Road / 2f + 1.2f)), Vector2.UnitX));
            signs.Add(new TownSign(TownSignKind.TownEnds, outward, -Vector2.UnitX));
            signs.Add(new TownSign(TownSignKind.SpeedLimit, outward + new Vector2(14f, 0f), -Vector2.UnitX)
            {
                Text = ((int)TownMap.HighwayLimit).ToString(System.Globalization.CultureInfo.InvariantCulture)
            });
        }

        signs.AddRange(MotorwaySigns(town.Motorway));
        signs.AddRange(RailSigns(town));
        return (signs, signals, shelters);
    }

    // The signs of the rail crossings, for the drivers on both ways onto each. Before a level crossing: the warning of
    // its barriers well before it, the St Andrew's cross on the post of its lamps. Before a tram's crossing: the
    // warning of the tram, and give way at it.
    private static List<TownSign> RailSigns(TownMap town)
    {
        var signs = new List<TownSign>();
        foreach (var crossing in town.RailCrossings)
        {
            var street = crossing.Street;
            foreach (var (way, post, _, _) in crossing.Approaches())
            {
                var along = Vector2.Dot(way, crossing.Road) > 0f;
                var room = along ? crossing.StreetAlong : street.Length - crossing.StreetAlong;
                if (crossing.Line.Kind == TownRailKind.Train)
                {
                    signs.Add(new TownSign(TownSignKind.LevelCrossing, post, -way, 2.7f));
                    var before = MathF.Min(80f, room - 15f);
                    var at = street.PoseAt(crossing.StreetAlong + (along ? -before : before));
                    var heading = along ? at.Heading : -at.Heading;
                    signs.Add(new TownSign(TownSignKind.RailwayWarning, at.Position + TownMap.RightOf(heading) * (TownMap.Road / 2f + 1.2f), -heading));
                }
                else
                {
                    signs.Add(new TownSign(TownSignKind.GiveWay, post, -way));
                    var before = Math.Clamp(room - 16f, 6f, 28f);
                    var at = street.PoseAt(crossing.StreetAlong + (along ? -before : before));
                    var heading = along ? at.Heading : -at.Heading;
                    signs.Add(new TownSign(TownSignKind.TramWarning, at.Position + TownMap.RightOf(heading) * (TownMap.Road / 2f + 1f), -heading));
                }
            }
        }

        return signs;
    }

    // The signs of the motorway's ramps. On the right of the entry ramp where it leaves the link road: the motorway
    // begins. Along the exit ramp: its limit, then where it meets the link road the end of the motorway, and on both
    // sides of it, looking at anyone who would drive up it from the link road, no entry.
    private static IEnumerable<TownSign> MotorwaySigns(TownMotorway motorway)
    {
        (Vector2 At, Vector2 Way) Beside(IReadOnlyList<Vector2> ramp, float part, float aside)
        {
            var k = Math.Clamp((int)MathF.Round(part * (ramp.Count - 1)), 1, ramp.Count - 1);
            var way = Vector2.Normalize(ramp[k] - ramp[k - 1]);
            return (ramp[k] + TownMap.RightOf(way) * aside, way);
        }

        const float Off = 4.2f;
        var (begins, entry) = Beside(motorway.EntryRamp, 0.12f, Off);
        yield return new TownSign(TownSignKind.Motorway, begins, -entry);
        var (limit, exit) = Beside(motorway.ExitRamp, 0.15f, Off);
        yield return new TownSign(TownSignKind.SpeedLimit, limit, -exit) { Text = ((int)TownMotorway.RampLimit).ToString(System.Globalization.CultureInfo.InvariantCulture) };

        // The two ramps leave the link road side by side: the signs stand where there is room between them.
        var ramp = motorway.ExitRamp;
        var room = ramp.Count - 2;
        while (room > 1 && motorway.EntryRamp.Min(point => Vector2.Distance(point, ramp[room])) < 2f * Off + 2.6f)
        {
            room--;
        }

        var part = room / (float)(ramp.Count - 1);
        var (ends, last) = Beside(ramp, part - 0.04f, Off);
        yield return new TownSign(TownSignKind.MotorwayEnds, ends, -last);
        foreach (var side in new[] { -Off, Off })
        {
            var (wrong, way) = Beside(ramp, part, side);
            yield return new TownSign(TownSignKind.NoEntry, wrong, way);
        }
    }

    // The rails of the motorway: the one of the median, the outer one of the inner carriageway, and the outer one of
    // the outer carriageway, open where the lanes to and from the ramps run beside it.
    private static List<IReadOnlyList<Vector2>> RailsOf(TownMotorway motorway)
    {
        var rails = new List<IReadOnlyList<Vector2>>();
        foreach (var across in (ReadOnlySpan<float>)[0f, -TownMotorway.Outer])
        {
            var rail = new List<Vector2>();
            for (var s = 0f; s < motorway.Total; s += MotorwayStep)
            {
                rail.Add(motorway.PointAt(s, across).Position);
            }

            rail.Add(rail[0]);
            rails.Add(rail);
        }

        var open = new List<Vector2>();
        for (var s = 0f; s < motorway.Total; s += MotorwayStep)
        {
            if (motorway.RailOpen(s + MotorwayStep / 2f))
            {
                if (open.Count > 1)
                {
                    rails.Add(open);
                }

                open = [];
                continue;
            }

            if (open.Count == 0)
            {
                open.Add(motorway.PointAt(s, TownMotorway.Outer).Position);
            }

            open.Add(motorway.PointAt(MathF.Min(s + MotorwayStep, motorway.Total), TownMotorway.Outer).Position);
        }

        if (open.Count > 1)
        {
            rails.Add(open);
        }

        return rails;
    }
}

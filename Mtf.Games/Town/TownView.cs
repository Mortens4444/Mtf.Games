using Mtf.Games.General.Arcade;
using Mtf.Games.Interfaces;
using System.Drawing;
using System.Numerics;

namespace Mtf.Games.Town;

/// <summary>The kinds of vehicles the town view draws.</summary>
public enum TownVehicleKind
{
    Car,
    FireEngine,
    PoliceCar,
    Ambulance,

    /// <summary>A city bus of the traffic.</summary>
    Bus,

    /// <summary>A lorry of the motorway's traffic (the views draw it with their own lorry, not by this kind).</summary>
    Lorry,

    /// <summary>A section of a tram (the views draw the trams with their own, not by this kind).</summary>
    Tram,

    /// <summary>The locomotive of a train.</summary>
    Locomotive,

    /// <summary>A coach of a train.</summary>
    Coach
}

/// <summary>The bodies of the cars: their shape from above, their glass and their size.</summary>
public enum TownCarModel
{
    /// <summary>A saloon: bonnet, cabin, boot.</summary>
    Sedan,

    /// <summary>A short hatchback: the cabin reaches nearly to the back.</summary>
    Hatchback,

    /// <summary>An estate: a long roof down to the back.</summary>
    Estate,

    /// <summary>A van: a short nose and a long box.</summary>
    Van,

    /// <summary>A saloon taxi with its sign on the roof.</summary>
    Taxi,

    /// <summary>A sport utility vehicle: high, boxy, with roof rails.</summary>
    Suv,

    /// <summary>A pickup: a cab in front, an open bed behind it.</summary>
    Pickup,

    /// <summary>A sports car: a long bonnet, a low short cabin, stripes and a spoiler.</summary>
    Coupe
}

/// <summary>How a vehicle looks from above and what its lamps show.</summary>
public sealed record TownVehicleLook(TownVehicleKind Kind, Color Paint)
{
    /// <summary>The body of a car (<see cref="TownVehicleKind.Car"/> only).</summary>
    public TownCarModel Model { get; init; }

    /// <summary>The front wheels turned, -1 left to 1 right.</summary>
    public float Steer { get; init; }

    public bool Braking { get; init; }

    public bool Reversing { get; init; }

    /// <summary>-1 the left indicator, 1 the right one, 0 none.</summary>
    public int Indicator { get; init; }

    /// <summary>The hazard lights: all the indicators blink together.</summary>
    public bool Hazard { get; init; }

    /// <summary>The headlamps flash.</summary>
    public bool Flash { get; init; }

    /// <summary>The horn sounds.</summary>
    public bool Horn { get; init; }

    /// <summary>The blue lights and the siren are on.</summary>
    public bool Siren { get; init; }

    /// <summary>A ring round the vehicle the player drives now.</summary>
    public Color? Ring { get; init; }
}

/// <summary>
/// Draws the town from above with a camera that follows a point: the grass, the pavements, the streets with their
/// markings, the roundabout, the car park, the zebra and its walkers, the buildings with their roofs, the trees, the
/// signs and the lights at the crossroads, the vehicles, and a small map of the whole town.
/// </summary>
public sealed partial class TownView(ICanvas canvas)
{
    private static readonly Color Grass = TownMap.Hex(0x6d9a4a);
    private static readonly Color PavementColour = TownMap.Hex(0xb9b5ab);
    private static readonly Color Asphalt = TownMap.Hex(0x4b4e53);
    private static readonly Color Kerb = TownMap.Hex(0x8f8b84);
    private static readonly Color Marking = TownMap.Hex(0xf2f2ee);
    private static readonly Color IslandColour = TownMap.Hex(0x5f8f3d);
    private static readonly Color TreeColour = TownMap.Hex(0x3f7a35);
    private static readonly Color TreeShade = TownMap.Hex(0x2d5a27);
    private static readonly Color Shadow = Color.FromArgb(70, 0, 0, 0);

    private readonly ICanvas canvas = canvas ?? throw new ArgumentNullException(nameof(canvas));
    private RectangleF field;
    private Vector2 center;
    private float cosine = 1f;
    private float sine;

    /// <summary>The pixels of a metre.</summary>
    public float Scale { get; private set; } = 1f;

    /// <summary>The turn of the picture: 0 with the north up, else the town is turned so much clockwise on the screen.</summary>
    public float Rotation { get; private set; }

    /// <summary>
    /// Sets the part of the screen the town is drawn in, the point in its middle, the zoom and the turn of the
    /// picture (radians clockwise; 0 keeps the north up).
    /// </summary>
    public void Begin(RectangleF area, Vector2 middle, float pixelsPerMetre, float rotation = 0f)
    {
        field = area;
        center = middle;
        Scale = MathF.Max(0.2f, pixelsPerMetre);
        Rotation = rotation;
        cosine = MathF.Cos(rotation);
        sine = MathF.Sin(rotation);
    }

    /// <summary>The turn that puts a heading up on the screen.</summary>
    public static float HeadingUp(Vector2 heading) => -MathF.PI / 2f - TownPath.AngleOf(heading);

    public PointF ToScreen(Vector2 point)
    {
        var x = (point.X - center.X) * Scale;
        var y = (point.Y - center.Y) * Scale;
        return new PointF(field.X + field.Width / 2f + x * cosine - y * sine, field.Y + field.Height / 2f + x * sine + y * cosine);
    }

    /// <summary>Whether a circle of the town can be seen.</summary>
    public bool Visible(Vector2 point, float radius)
    {
        var screen = ToScreen(point);
        var reach = radius * Scale;
        return screen.X + reach >= field.Left && screen.X - reach <= field.Right && screen.Y + reach >= field.Top && screen.Y - reach <= field.Bottom;
    }

    /// <summary>The grass, the streets, their markings and the roundabout.</summary>
    public void DrawGround(TownMap town, TownCrossing? zebra)
    {
        ArgumentNullException.ThrowIfNull(town);
        canvas.DrawBox(field.X, field.Y, field.Width, field.Height, true, Grass);
        DrawMotorway(town.Motorway);
        DrawRailBeds(town);
        var outer = TownMap.Road / 2f + TownMap.Pavement;
        foreach (var street in town.Streets.Where(street => !street.Highway))
        {
            StreetStrip(street, outer, PavementColour);
        }

        foreach (var junction in town.Junctions.Where(junction => !junction.Highway))
        {
            JunctionArea(town, junction, outer, PavementColour);
        }

        WorldRect(TownMap.CarPark.Left - 2f, TownMap.CarPark.Top - 2f, TownMap.CarPark.Right + 2f, TownMap.CarPark.Bottom + 2f, PavementColour);
        WorldRect(TownMap.CarPark.Left, TownMap.CarPark.Top, TownMap.CarPark.Right, TownMap.CarPark.Bottom, Asphalt);
        for (var x = TownMap.CarPark.Left + 1f; x < TownMap.CarPark.Right - 1f; x += 3f)
        {
            WorldLine(new Vector2(x, TownMap.CarPark.Top + 1f), new Vector2(x, TownMap.CarPark.Top + 6f), Marking, 0.15f);
            WorldLine(new Vector2(x, TownMap.CarPark.Bottom - 6f), new Vector2(x, TownMap.CarPark.Bottom - 1f), Marking, 0.15f);
        }

        Circle(town.Ring.Position, TownMap.Entry + TownMap.Pavement - 2f, PavementColour);
        // The kerbstones between the pavement and the road.
        foreach (var street in town.Streets.Where(street => !street.Highway))
        {
            StreetStrip(street, TownMap.Road / 2f + 0.3f, Kerb);
        }

        foreach (var junction in town.Junctions.Where(junction => !junction.Highway))
        {
            JunctionArea(town, junction, TownMap.Road / 2f + 0.3f, Kerb);
        }

        Circle(town.Ring.Position, TownMap.Entry - 1.7f, Kerb);
        foreach (var street in town.Streets)
        {
            StreetStrip(street, TownMap.Road / 2f, Asphalt);
        }

        foreach (var junction in town.Junctions)
        {
            JunctionArea(town, junction, TownMap.Road / 2f, Asphalt);
        }

        Circle(town.Ring.Position, TownMap.Entry - 2f, Asphalt);
        foreach (var street in town.Streets.Where(street => street.Stop != 0))
        {
            DrawBusStop(street);
        }

        foreach (var street in town.Streets)
        {
            DrawMarkings(street);
        }

        foreach (var junction in town.Junctions)
        {
            DrawStopLines(junction);
        }

        Circle(town.Ring.Position, TownMap.Island + 0.6f, Marking);
        Circle(town.Ring.Position, TownMap.Island, IslandColour);
        if (zebra is not null)
        {
            DrawZebra(zebra);
        }

        DrawRailTracks(town);
    }

    // The paved area of a crossroads, its road half that wide (the kerb and the pavement wider): a square on the grid,
    // a turning circle at a dead end, else the mouths of its arms joined round it.
    private void JunctionArea(TownMap town, TownJunction junction, float half, Color colour)
    {
        if (!Visible(junction.Position, junction.Reach + TownMap.TurnRadius + TownMap.Pavement))
        {
            return;
        }

        if (junction.DeadEnd)
        {
            Circle(junction.Position, TownMap.TurnRadius + half - TownMap.Road / 2f, colour);
            return;
        }

        if (town.Layout == TownLayout.Grid || junction.ArmCount < 2)
        {
            WorldRect(junction.X - half, junction.Z - half, junction.X + half, junction.Z + half, colour);
            return;
        }

        Polygon(MouthsOf(junction, half), colour);
        Circle(junction.Position, half, colour);
    }

    /// <summary>The corners of the arms' mouths of a crossroads round it, at their stop lines, the road half that wide.</summary>
    public static IReadOnlyList<Vector2> MouthsOf(TownJunction junction, float half)
    {
        ArgumentNullException.ThrowIfNull(junction);
        var points = new List<Vector2>();
        foreach (var arm in junction.Arms)
        {
            var way = junction.Outbound(arm);
            var mouth = junction.Position + way * junction.StopOf(arm);
            points.Add(mouth - TownMap.RightOf(way) * half);
            points.Add(mouth + TownMap.RightOf(way) * half);
        }

        return [.. points.OrderBy(point => TownJunction.AngleOf(point - junction.Position))];
    }

    /// <summary>The buildings (their shadows first) and the trees.</summary>
    public void DrawBuildings(IEnumerable<TownBuilding> buildings, IEnumerable<Vector2> trees, Func<TownBuilding, Color?>? glow = null)
    {
        ArgumentNullException.ThrowIfNull(buildings);
        ArgumentNullException.ThrowIfNull(trees);
        var shown = buildings.Where(b => Visible(new Vector2(b.X, b.Z), MathF.Max(b.Width, b.Depth) + b.Height * 0.3f)).ToList();
        foreach (var building in shown)
        {
            var lean = new Vector2(building.Height * 0.18f);
            Polygon([.. building.Corners().Select(corner => corner + lean)], Shadow);
        }

        foreach (var building in shown)
        {
            DrawBuilding(building, glow?.Invoke(building));
        }

        foreach (var tree in trees)
        {
            if (Visible(tree, 3f))
            {
                Circle(tree + new Vector2(0.6f, 0.6f), 2.6f, Shadow);
                Circle(tree, 2.6f, TreeShade);
                Circle(tree - new Vector2(0.4f, 0.4f), 1.9f, TreeColour);
            }
        }
    }

    /// <summary>The traffic lights at the crossroads, and every sign of the town (the scenery's).</summary>
    public void DrawSigns(TownMap town, float time)
    {
        ArgumentNullException.ThrowIfNull(town);
        foreach (var junction in town.Junctions)
        {
            if (!junction.Lights || !Visible(junction.Position, TownMap.Entry + 6f))
            {
                continue;
            }

            foreach (var arm in junction.Arms)
            {
                var inbound = junction.Inbound(arm);
                var at = junction.Position - inbound * (junction.StopOf(arm) + 1.6f) + TownMap.RightOf(inbound) * (TownMap.Road / 2f + 1f);
                DrawLight(at, TownMap.LightOf(junction, arm, time));
            }
        }

        foreach (var sign in TownScenery.SignsOf(town))
        {
            if (Visible(sign.Position, 3f))
            {
                DrawSign(sign);
            }
        }
    }

    // A sign from above: its plate as it would be seen lying flat, a little bigger than it is.
    private void DrawSign(TownSign sign)
    {
        var at = sign.Position;
        var red = TownMap.Hex(0xc62828);
        var blue = TownMap.Hex(0x1f5fb0);
        var outward = -sign.Facing;
        var across = TownMap.RightOf(outward);
        switch (sign.Kind)
        {
            case TownSignKind.Stop:
                Polygon(at, 0.85f, 8, MathF.PI / 8f, red);
                WorldLine(at - new Vector2(0.45f, 0f), at + new Vector2(0.45f, 0f), Color.White, 0.22f);
                break;
            case TownSignKind.GiveWay:
                Polygon(at, 0.95f, 3, MathF.PI / 2f, red);
                Polygon(at, 0.55f, 3, MathF.PI / 2f, Color.White);
                break;
            case TownSignKind.PriorityRoad:
                Polygon(at, 0.9f, 4, 0f, Color.White);
                Polygon(at, 0.6f, 4, 0f, TownMap.Hex(0xf2c230));
                break;
            case TownSignKind.NoLeftTurn:
                // Below the crossroads' own sign: shown a little before it.
                var plate = at + sign.Facing * 2.2f;
                var side = TownMap.RightOf(-sign.Facing);
                Circle(plate, 0.85f, red);
                Circle(plate, 0.6f, Color.White);
                WorldLine(plate + side * 0.3f, plate - side * 0.45f, Color.Black, 0.18f);
                break;
            case TownSignKind.SpeedLimit:
                LimitSign(at, sign.Text);
                break;
            case TownSignKind.NoEntry:
                Circle(at, 0.85f, red);
                WorldLine(at - across * 0.5f, at + across * 0.5f, Color.White, 0.25f);
                break;
            case TownSignKind.DeadEnd:
                WorldRect(at.X - 0.8f, at.Y - 0.8f, at.X + 0.8f, at.Y + 0.8f, blue);
                WorldLine(at - outward * 0.5f, at + outward * 0.3f, Color.White, 0.3f);
                WorldLine(at + outward * 0.4f - across * 0.45f, at + outward * 0.4f + across * 0.45f, red, 0.3f);
                break;
            case TownSignKind.OneWay:
                WorldRect(at.X - 0.8f, at.Y - 0.8f, at.X + 0.8f, at.Y + 0.8f, blue);
                WorldLine(at - outward * 0.55f, at + outward * 0.55f, Color.White, 0.2f);
                break;
            case TownSignKind.EqualCrossroads:
                Warning(at);
                WorldLine(at + new Vector2(-0.25f, -0.05f), at + new Vector2(0.25f, 0.35f), Color.Black, 0.1f);
                WorldLine(at + new Vector2(0.25f, -0.05f), at + new Vector2(-0.25f, 0.35f), Color.Black, 0.1f);
                break;
            case TownSignKind.Bends:
                Warning(at);
                WorldLine(at + new Vector2(-0.12f, 0.38f), at + new Vector2(0.14f, 0.2f), Color.Black, 0.1f);
                WorldLine(at + new Vector2(0.14f, 0.2f), at + new Vector2(-0.12f, 0.02f), Color.Black, 0.1f);
                WorldLine(at + new Vector2(-0.12f, 0.02f), at + new Vector2(0.08f, -0.18f), Color.Black, 0.1f);
                break;
            case TownSignKind.RailwayWarning:
                Warning(at);
                WorldLine(at + new Vector2(-0.3f, 0.12f), at + new Vector2(0.3f, 0.12f), Color.Black, 0.1f);
                WorldLine(at + new Vector2(-0.3f, 0.3f), at + new Vector2(0.3f, 0.3f), Color.Black, 0.1f);
                break;
            case TownSignKind.TramWarning:
                Warning(at);
                WorldRect(at.X - 0.2f, at.Y + 0.02f, at.X + 0.2f, at.Y + 0.38f, Color.Black);
                break;
            case TownSignKind.TownBegins:
            case TownSignKind.TownEnds:
                // The white board across the road, in its black frame; crossed with a red bar on the way out.
                var half = across * 1.3f;
                var deep = outward * 0.9f;
                Polygon([at - half - deep, at + half - deep, at + half + deep, at - half + deep], Color.Black, true);
                Polygon([at - half * 0.88f - deep * 0.83f, at + half * 0.88f - deep * 0.83f, at + half * 0.88f + deep * 0.83f, at - half * 0.88f + deep * 0.83f], Color.White, true);
                if (sign.Kind == TownSignKind.TownEnds)
                {
                    WorldLine(at - half * 0.85f - deep * 0.6f, at + half * 0.85f + deep * 0.6f, red, 0.25f);
                }

                break;
            case TownSignKind.Motorway:
            case TownSignKind.MotorwayEnds:
                WorldRect(at.X - 0.9f, at.Y - 0.9f, at.X + 0.9f, at.Y + 0.9f, blue);
                WorldLine(at + new Vector2(-0.55f, -0.25f), at + new Vector2(0.55f, -0.25f), Color.White, 0.18f);
                WorldLine(at + new Vector2(-0.2f, 0.6f), at + new Vector2(-0.08f, -0.1f), Color.White, 0.14f);
                WorldLine(at + new Vector2(0.2f, 0.6f), at + new Vector2(0.08f, -0.1f), Color.White, 0.14f);
                if (sign.Kind == TownSignKind.MotorwayEnds)
                {
                    WorldLine(at + new Vector2(-0.75f, 0.75f), at + new Vector2(0.75f, -0.75f), red, 0.2f);
                }

                break;
            case TownSignKind.LevelCrossing:
                foreach (var way in (ReadOnlySpan<float>)[-1f, 1f])
                {
                    WorldLine(at - across * 0.9f - outward * (way * 0.5f), at + across * 0.9f + outward * (way * 0.5f), red, 0.35f);
                    WorldLine(at - across * 0.8f - outward * (way * 0.44f), at + across * 0.8f + outward * (way * 0.44f), Color.White, 0.18f);
                }

                break;
        }
    }

    // A warning triangle from above.
    private void Warning(Vector2 at)
    {
        Polygon(at, 1f, 3, MathF.PI / 2f + MathF.PI, TownMap.Hex(0xc62828));
        Polygon(at, 0.62f, 3, MathF.PI / 2f + MathF.PI, Color.White);
    }

    // A round speed limit sign.
    private void LimitSign(Vector2 at, string limit)
    {
        if (Visible(at, 2f))
        {
            Circle(at, 0.9f, TownMap.Hex(0xc62828));
            Circle(at, 0.65f, Color.White);
            Label(at, limit, Color.Black, 1.2f);
        }
    }

    /// <summary>
    /// The place of a sign beside a street, so many metres along it beyond the stop line of one of its ends, on the
    /// right of the drivers who leave that crossroads (or of the ones who arrive at it), and the street's way there
    /// away from the crossroads.
    /// </summary>
    public static (Vector2 At, Vector2 Outward) Roadside(TownStreet street, TownJunction end, float beyond, bool arriving = false)
    {
        ArgumentNullException.ThrowIfNull(street);
        ArgumentNullException.ThrowIfNull(end);
        var pose = street.PoseFrom(end, end.StopOf(end.ArmTo(street)) + beyond);
        return (pose.Position + TownMap.RightOf(pose.Heading) * ((arriving ? -1f : 1f) * (TownMap.Road / 2f + 1f)), pose.Heading);
    }

    /// <summary>The walkers of the zebra crossing.</summary>
    public void DrawWalkers(TownCrossing zebra)
    {
        ArgumentNullException.ThrowIfNull(zebra);
        foreach (var walker in zebra.Walkers)
        {
            var at = zebra.PlaceOf(walker);
            Circle(at, 0.45f, TownMap.Hex(0x2a4d8f));
            Circle(at, 0.28f, TownMap.Hex(0xe8c39e));
        }
    }

    /// <summary>The cars of the traffic.</summary>
    public void DrawTraffic(TownTraffic traffic)
    {
        ArgumentNullException.ThrowIfNull(traffic);
        foreach (var car in traffic.Cars)
        {
            var pose = car.Pose;
            if (Visible(pose.Position, car.Length))
            {
                DrawVehicle(pose, car.Length, car.Width, new TownVehicleLook(car.Kind, car.Paint)
                {
                    Braking = car.Braking,
                    Model = car.Model,
                    Indicator = car.Indicator,
                    Flash = car.Flash,
                    Horn = car.Horn > 0f,
                    Siren = car.Siren
                }, traffic.Time);
            }
        }
    }

    /// <summary>A marker in the town: a ring round a place, with a pulse.</summary>
    public void DrawMarker(Vector2 point, float radius, Color colour, float time)
    {
        var pulse = 0.85f + 0.15f * MathF.Sin(time * 5f);
        Circle(point, radius * pulse, Color.FromArgb(70, colour));
        Circle(point, radius * pulse * 0.35f, Color.FromArgb(170, colour));
    }

    /// <summary>
    /// A small map in a box of the screen: in the town its streets; outside it the town, the main road out of it, the
    /// link road and the motorway with its ramps. The marks given (a place and a colour), an arrow for the player.
    /// </summary>
    public void DrawMap(RectangleF box, TownMap town, TownPose player, IEnumerable<(Vector2 Point, Color Colour)> marks)
    {
        ArgumentNullException.ThrowIfNull(town);
        ArgumentNullException.ThrowIfNull(marks);
        canvas.DrawBox(box.X, box.Y, box.Width, box.Height, true, Color.FromArgb(185, 18, 26, 34));
        var area = player.Position.X > town.Size + 30f ? town.Extent : RectangleF.Inflate(town.Bounds, 20f, 20f);
        var margin = box.Width * 0.06f;
        var scale = MathF.Min(box.Width - 2f * margin, box.Height - 2f * margin) / MathF.Max(area.Width, area.Height);
        PointF Map(Vector2 point) => new(box.X + margin + (Math.Clamp(point.X, area.Left, area.Right) - area.Left) * scale,
            box.Y + margin + (Math.Clamp(point.Y, area.Top, area.Bottom) - area.Top) * scale);
        var street = TownMap.Hex(0x8194a1);
        var thickness = MathF.Max(1f, scale * 6f);
        foreach (var road in town.Streets)
        {
            var points = road.Points;
            var a = Map(points[0]);
            for (var k = road.Curved ? 1 : points.Count - 1; k < points.Count; k++)
            {
                var b = Map(points[k]);
                canvas.DrawSegment(a.X, a.Y, b.X, b.Y, road.Highway ? TownMap.Hex(0xc9b27c) : street, thickness);
                a = b;
            }
        }

        foreach (var line in town.RailLines)
        {
            var a = Map(line.From);
            var b = Map(line.To);
            canvas.DrawSegment(a.X, a.Y, b.X, b.Y, TownMap.Hex(0x3d4450), MathF.Max(1f, scale * 5f));
            for (var along = 0f; along < line.Length; along += 40f)
            {
                var c = Map(line.PointAt(along, 0f));
                var d = Map(line.PointAt(MathF.Min(line.Length, along + 20f), 0f));
                canvas.DrawSegment(c.X, c.Y, d.X, d.Y, TownMap.Hex(0xd9dde2), MathF.Max(1f, scale * 2.5f));
            }
        }

        if (area.Right > town.Size + 100f)
        {
            var motorway = town.Motorway;
            var previous = Map(motorway.PointAt(0f, 0f).Position);
            for (var s = 40f; s <= motorway.Total; s += 40f)
            {
                var next = Map(motorway.PointAt(s, 0f).Position);
                canvas.DrawSegment(previous.X, previous.Y, next.X, next.Y, TownMap.Hex(0x6fa8dc), MathF.Max(1f, scale * 20f));
                previous = next;
            }

            foreach (var ramp in (ReadOnlySpan<IReadOnlyList<Vector2>>)[motorway.ExitRamp, motorway.EntryRamp])
            {
                for (var k = 8; k < ramp.Count; k += 8)
                {
                    var a = Map(ramp[k - 8]);
                    var b = Map(ramp[k]);
                    canvas.DrawSegment(a.X, a.Y, b.X, b.Y, TownMap.Hex(0x6fa8dc), thickness);
                }
            }
        }

        var dot = MathF.Max(1.5f, box.Width / 40f);
        foreach (var (point, colour) in marks)
        {
            var at = Map(point);
            canvas.DrawDisc(at.X, at.Y, dot, true, colour);
        }

        var me = Map(player.Position);
        var forward = player.Heading;
        var right = TownMap.RightOf(forward);
        var size = dot * 2.2f;
        canvas.DrawPolygon(
        [
            new PointF(me.X + forward.X * size, me.Y + forward.Y * size),
            new PointF(me.X - forward.X * size * 0.7f + right.X * size * 0.6f, me.Y - forward.Y * size * 0.7f + right.Y * size * 0.6f),
            new PointF(me.X - forward.X * size * 0.7f - right.X * size * 0.6f, me.Y - forward.Y * size * 0.7f - right.Y * size * 0.6f)
        ], TownMap.Hex(0xff535b));
    }

    /// <summary>A filled circle of the town; a large one as a polygon, so it shows when its middle is off the screen.</summary>
    public void Circle(Vector2 point, float radius, Color colour)
    {
        if (!Visible(point, radius))
        {
            return;
        }

        var pixels = radius * Scale;
        var screen = ToScreen(point);
        if (pixels < 6f && field.Contains(screen))
        {
            canvas.DrawDisc(screen.X, screen.Y, MathF.Max(0.5f, pixels), true, colour);
            return;
        }

        Polygon(point, radius, Math.Clamp((int)(pixels / 2f), 10, 48), 0f, colour);
    }

    /// <summary>A regular polygon of the town round a point.</summary>
    public void Polygon(Vector2 point, float radius, int corners, float turn, Color colour)
    {
        var points = new Vector2[corners];
        for (var k = 0; k < corners; k++)
        {
            var angle = turn + k * 2f * MathF.PI / corners;
            points[k] = point + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * radius;
        }

        Polygon(points, colour);
    }

    public void Polygon(IReadOnlyList<Vector2> points, Color colour, bool smooth = false)
    {
        ArgumentNullException.ThrowIfNull(points);
        var screen = new PointF[points.Count];
        for (var k = 0; k < points.Count; k++)
        {
            screen[k] = ToScreen(points[k]);
        }

        canvas.DrawPolygon(screen, colour, smooth);
    }

    /// <summary>A line of the town, <paramref name="width"/> metres thick.</summary>
    public void WorldLine(Vector2 a, Vector2 b, Color colour, float width)
    {
        if (!Visible((a + b) / 2f, Vector2.Distance(a, b) / 2f + width))
        {
            return;
        }

        var direction = b - a;
        if (direction.LengthSquared() < 1e-6f)
        {
            return;
        }

        direction = Vector2.Normalize(direction);
        var side = TownMap.RightOf(direction) * (width / 2f);
        if (width * Scale < 1.5f)
        {
            var p = ToScreen(a);
            var q = ToScreen(b);
            canvas.DrawSegment(p.X, p.Y, q.X, q.Y, colour);
            return;
        }

        Quad(a - side, b - side, b + side, a + side, colour);
    }

    /// <summary>A text over a place of the town, in its middle; left out when wider than <paramref name="widest"/> metres.</summary>
    public void Label(Vector2 point, string text, Color colour, float widest = float.MaxValue)
    {
        if (Scale < 6f || String.IsNullOrEmpty(text))
        {
            return;
        }

        var size = canvas is ITextMeasureContext measure ? measure.MeasureText(text, Mtf.Drawing.FontType.Normal) : new SizeF(text.Length * 6f, 10f);
        if (size.Width > widest * Scale)
        {
            return;
        }

        var at = ToScreen(point);
        canvas.DrawLabel(at.X - size.Width / 2f, at.Y - size.Height / 2f, text, Mtf.Drawing.FontType.Normal, colour);
    }

    private void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color colour, float shift = 0f)
    {
        var offset = new Vector2(shift, shift);
        Polygon([a + offset, b + offset, c + offset, d + offset], colour);
    }

    // A building from above, its roof over its walls, lit from the upper left: a hipped roof of four slopes (the
    // ones toward the light lighter) round its ridge, or a flat roof with its parapet and the boxes of its machines.
    private void DrawBuilding(TownBuilding building, Color? glow)
    {
        const float overhang = 0.4f;
        var w = building.Width / 2f + overhang;
        var d = building.Depth / 2f + overhang;
        Vector2 At(float along, float across) => building.At(along, across);
        var middle = building.Middle;
        var roof = building.Roof;
        var along = building.Facing;
        var across = TownMap.RightOf(along);

        // The light comes from the north: a face turned that way is the brightest, one turned south the darkest.
        Color Lit(Vector2 normal) => Shade(roof, 0.94f - 0.2f * normal.Y - 0.07f * normal.X);
        if (building.FlatRoof)
        {
            Polygon([At(-w, -d), At(w, -d), At(w, d), At(-w, d)], Shade(roof, 0.78f));
            Polygon([At(-w + 0.6f, -d + 0.6f), At(w - 0.6f, -d + 0.6f), At(w - 0.6f, d - 0.6f), At(-w + 0.6f, d - 0.6f)], roof);
            foreach (var (dx, dz) in (ReadOnlySpan<(float, float)>)[(-0.25f, -0.2f), (0.2f, 0.15f)])
            {
                var (u, v) = (dx * building.Width, dz * building.Depth);
                Polygon([At(u - 1.1f, v - 0.8f), At(u + 1.1f, v - 0.8f), At(u + 1.1f, v + 0.8f), At(u - 1.1f, v + 0.8f)], Shade(roof, 0.88f));
                Polygon([At(u - 0.9f, v - 0.6f), At(u + 0.9f, v - 0.6f), At(u + 0.9f, v + 0.6f), At(u - 0.9f, v + 0.6f)], TownMap.Hex(0xb5b8bb));
            }
        }
        else
        {
            // A hipped roof: its ridge along the longer side.
            Vector2 a, b;
            Vector2[] front, back, left, right;
            Vector2 nw = At(-w, -d), ne = At(w, -d), sw = At(-w, d), se = At(w, d);
            if (w >= d)
            {
                a = At(-w + d, 0f);
                b = At(w - d, 0f);
                front = [nw, ne, b, a];
                back = [sw, a, b, se];
                left = [nw, a, sw];
                right = [ne, se, b];
            }
            else
            {
                a = At(0f, -d + w);
                b = At(0f, d - w);
                front = [nw, ne, a];
                back = [sw, b, se];
                left = [nw, a, b, sw];
                right = [ne, se, b, a];
            }

            Polygon(front, Lit(-across));
            Polygon(left, Lit(-along));
            Polygon(right, Lit(along));
            Polygon(back, Lit(across));
            WorldLine(a, b, Shade(roof, 1.25f), 0.14f);
            foreach (var (corner, end) in (ReadOnlySpan<(Vector2, Vector2)>)[(nw, a), (sw, a), (ne, b), (se, b)])
            {
                WorldLine(corner, end, Shade(roof, 0.66f), 0.08f);
            }
        }

        if (glow is { } fire)
        {
            Circle(middle, MathF.Min(building.Width, building.Depth) * 0.42f, Color.FromArgb(150, fire));
        }
    }

    // A bus stop: its bay paved beside the road with a kerb round it and BUS on it, the shelter with its roof and
    // bench behind the pavement, the blue sign at the bay's start.
    private void DrawBusStop(TownStreet street)
    {
        var bay = TownMap.BayOf(street);
        if (!Visible(bay.Position, TownMap.BayHalf + 6f))
        {
            return;
        }

        var along = bay.Heading;
        var outward = TownMap.RightOf(along);
        var middle = street.Middle;
        Vector2 At(float a, float across) => middle + along * a + outward * across;
        var inner = TownMap.Road / 2f - 0.1f;
        var outer = TownMap.BayOffset + 1.75f;
        Polygon([At(-TownMap.BayHalf - 4f, inner), At(TownMap.BayHalf + 4f, inner), At(TownMap.BayHalf, outer + 0.3f), At(-TownMap.BayHalf, outer + 0.3f)], Kerb);
        Polygon([At(-TownMap.BayHalf - 3.5f, inner), At(TownMap.BayHalf + 3.5f, inner), At(TownMap.BayHalf - 0.3f, outer), At(-TownMap.BayHalf + 0.3f, outer)], Asphalt);
        for (var d = -TownMap.BayHalf + 2f; d < TownMap.BayHalf - 1f; d += 2f)
        {
            WorldLine(At(d, inner + 0.1f), At(d + 1f, inner + 0.1f), Marking, 0.15f);
        }

        Label(At(0f, TownMap.BayOffset), "BUS", Marking);
        var shelter = TownMap.Road / 2f + TownMap.Pavement + 1.6f;
        Polygon([At(-3f, shelter - 0.9f), At(3f, shelter - 0.9f), At(3f, shelter + 0.9f), At(-3f, shelter + 0.9f)], TownMap.Hex(0x3d4f5c), true);
        Polygon([At(-2.8f, shelter - 0.7f), At(2.8f, shelter - 0.7f), At(2.8f, shelter - 0.35f), At(-2.8f, shelter - 0.35f)], TownMap.Hex(0x9fc3d6), true);
        var sign = At(-TownMap.BayHalf + 1f, outer + 0.8f);
        Polygon([sign + new Vector2(-0.5f, -0.5f), sign + new Vector2(0.5f, -0.5f), sign + new Vector2(0.5f, 0.5f), sign + new Vector2(-0.5f, 0.5f)], TownMap.Hex(0x1f5fb0), true);
        Circle(sign, 0.22f, Color.White);
    }

    private void DrawMarkings(TownStreet street)
    {
        var box = street.Bounds;
        if (!Visible(new Vector2(box.X + box.Width / 2f, box.Y + box.Height / 2f), MathF.Max(box.Width, box.Height) / 2f + 1f))
        {
            return;
        }

        var start = street.From.StopOf(street.Arm) + 0.5f;
        var end = street.Length - street.To.StopOf(street.ToArm) - 0.5f;
        if (street.OneWay != 0)
        {
            // Arrows along a one-way street.
            for (var d = start + 15f; d < end - 10f; d += 25f)
            {
                var pose = street.PoseAt(d);
                var at = pose.Position;
                var way = street.OneWay == 1 ? pose.Heading : -pose.Heading;
                WorldLine(at - way * 2f, at + way * 1.2f, Marking, 0.3f);
                Polygon([at + way * 2.2f, at + way * 1.1f + TownMap.RightOf(way) * 0.7f, at + way * 1.1f - TownMap.RightOf(way) * 0.7f], Marking);
            }

            return;
        }

        if (street.Highway)
        {
            // The edge lines of a road outside the built-up area.
            Along(street, TownMap.Road / 2f - 0.35f, 0.15f);
            Along(street, -(TownMap.Road / 2f - 0.35f), 0.15f);
        }

        if (street.NoOvertaking)
        {
            // The solid line: round a bend along the pieces of the street, between its stop lines.
            if (street.Curved)
            {
                Along(street, 0f, 0.2f, 1);
            }
            else
            {
                WorldLine(street.PoseAt(start).Position, street.PoseAt(end).Position, Marking, 0.2f);
            }

            return;
        }

        for (var d = start; d < end; d += 6f)
        {
            WorldLine(street.PoseAt(d).Position, street.PoseAt(MathF.Min(end, d + 3f)).Position, Marking, 0.16f);
        }
    }

    // A line along a street, so far to the right of its middle line, leaving out so many of its points at both ends.
    private void Along(TownStreet street, float aside, float width, int skip = 0)
    {
        var points = street.Points;
        if (!street.Curved)
        {
            var across = TownMap.RightOf(street.Direction) * aside;
            WorldLine(points[0] + across, points[^1] + across, Marking, width);
            return;
        }

        Vector2 Beside(int k)
        {
            var way = Vector2.Normalize(points[Math.Min(k + 1, points.Count - 1)] - points[Math.Max(k - 1, 0)]);
            return points[k] + TownMap.RightOf(way) * aside;
        }

        var before = Beside(skip);
        for (var k = skip + 1; k < points.Count - skip; k++)
        {
            var next = Beside(k);
            WorldLine(before, next, Marking, width);
            before = next;
        }
    }

    private void DrawStopLines(TownJunction junction)
    {
        if (!Visible(junction.Position, TownMap.Entry + 4f))
        {
            return;
        }

        foreach (var arm in junction.Arms)
        {
            var control = junction.ControlOf(arm);
            if (!junction.Lights && control is TownControl.None or TownControl.Main)
            {
                continue;
            }

            var inbound = junction.Inbound(arm);
            var right = TownMap.RightOf(inbound);
            var line = junction.Position - inbound * (junction.StopOf(arm) + 0.3f);
            if (control == TownControl.Yield && !junction.Lights)
            {
                for (var u = 0.3f; u < TownMap.Road / 2f - 0.3f; u += 1.2f)
                {
                    WorldLine(line + right * u, line + right * (u + 0.6f), Marking, 0.35f);
                }
            }
            else
            {
                WorldLine(line + right * 0.2f, line + right * (TownMap.Road / 2f - 0.3f), Marking, 0.5f);
            }
        }
    }

    private void DrawZebra(TownCrossing zebra)
    {
        var along = zebra.Along;
        var across = zebra.Across;
        for (var u = -TownMap.Road / 2f + 0.5f; u < TownMap.Road / 2f; u += 1f)
        {
            var at = zebra.Position + across * u;
            WorldLine(at - along * 1.6f, at + along * 1.6f, Marking, 0.5f);
        }
    }

    private void DrawLight(Vector2 at, TownLight light)
    {
        WorldRect(at.X - 0.6f, at.Y - 0.6f, at.X + 0.6f, at.Y + 0.6f, TownMap.Hex(0x222222));
        var colour = light switch
        {
            TownLight.Green => TownMap.Hex(0x37d65a),
            TownLight.Amber => TownMap.Hex(0xffb020),
            _ => TownMap.Hex(0xff3b30)
        };
        Circle(at, 0.45f, colour);
    }

    // A street, so wide to both sides of its middle line: a box when it is straight, else a strip of four-cornered
    // pieces along its bends (the crossroads' own areas cover its ends).
    private void StreetStrip(TownStreet street, float halfWidth, Color colour)
    {
        if (!street.Curved)
        {
            WorldBox(street.From.Position, street.To.Position, halfWidth, colour);
            return;
        }

        var points = street.Points;
        var before = TownMap.RightOf(Vector2.Normalize(points[1] - points[0])) * halfWidth;
        for (var k = 1; k < points.Count; k++)
        {
            var way = Vector2.Normalize(points[k] - points[k - 1]);
            var after = TownMap.RightOf(k + 1 < points.Count ? Vector2.Normalize(way + Vector2.Normalize(points[k + 1] - points[k])) : way) * halfWidth;
            if (Visible((points[k - 1] + points[k]) / 2f, Vector2.Distance(points[k - 1], points[k]) / 2f + halfWidth))
            {
                Polygon([points[k - 1] - before, points[k] - after, points[k] + after, points[k - 1] + before], colour);
            }

            before = after;
        }
    }

    // The box between two points of the town, half its width to both sides of the line between them.
    private void WorldBox(Vector2 a, Vector2 b, float halfWidth, Color colour)
    {
        if (a.X == b.X || a.Y == b.Y)
        {
            WorldRect(MathF.Min(a.X, b.X) - halfWidth, MathF.Min(a.Y, b.Y) - halfWidth, MathF.Max(a.X, b.X) + halfWidth, MathF.Max(a.Y, b.Y) + halfWidth, colour);
            return;
        }

        // A street askew: a turned box, half its width beyond its ends too.
        var along = Vector2.Normalize(b - a) * halfWidth;
        var across = TownMap.RightOf(along);
        var middle = (a + b) / 2f;
        if (Visible(middle, Vector2.Distance(a, b) / 2f + halfWidth * 1.5f))
        {
            Polygon([a - along - across, b + along - across, b + along + across, a - along + across], colour);
        }
    }

    private void WorldRect(float left, float top, float right, float bottom, Color colour)
    {
        if (Rotation != 0f)
        {
            // A turned picture: the box is a polygon on the screen.
            var middle = new Vector2((left + right) / 2f, (top + bottom) / 2f);
            if (Visible(middle, Vector2.Distance(middle, new Vector2(left, top))))
            {
                Polygon([new Vector2(left, top), new Vector2(right, top), new Vector2(right, bottom), new Vector2(left, bottom)], colour);
            }

            return;
        }

        var a = ToScreen(new Vector2(left, top));
        var b = ToScreen(new Vector2(right, bottom));
        var x0 = MathF.Max(a.X, field.Left);
        var y0 = MathF.Max(a.Y, field.Top);
        var x1 = MathF.Min(b.X, field.Right);
        var y1 = MathF.Min(b.Y, field.Bottom);
        if (x1 > x0 && y1 > y0)
        {
            canvas.DrawBox(x0, y0, x1 - x0, y1 - y0, true, colour);
        }
    }
}

using Mtf.Games.General.Arcade;
using Mtf.Games.Interfaces;
using System.Drawing;
using System.Numerics;

namespace Mtf.Games.Town;

/// <summary>What the driver's seat view shows: the town, its traffic and walkers, and the places to mark.</summary>
public sealed record TownScene(TownMap Town, IReadOnlyList<TownBuilding> Buildings, IReadOnlyList<Vector2> Trees, TownTraffic Traffic,
    TownCrossing? Zebra, float Time)
{
    /// <summary>The traffic of the motorway, or null.</summary>
    public TownMotorwayTraffic? Motorway { get; init; }

    /// <summary>The trams and the trains with their crossings, or null.</summary>
    public TownRailTraffic? Rails { get; init; }

    /// <summary>Beacons over places: a translucent column of light.</summary>
    public IReadOnlyList<(Vector2 Point, Color Colour)> Beacons { get; init; } = [];

    /// <summary>Other vehicles than the traffic: the other units of the rescue game, a wrecked car.</summary>
    public IReadOnlyList<TownSceneVehicle> Vehicles { get; init; } = [];

    /// <summary>Burning buildings, with how much they still burn (100 to 0).</summary>
    public IReadOnlyList<(TownBuilding Building, float Flame)> Fires { get; init; } = [];

    /// <summary>People: at windows, on the ground, lying, running.</summary>
    public IReadOnlyList<TownFigure> Figures { get; init; } = [];

    /// <summary>Raised ladders: their foot and top with their heights.</summary>
    public IReadOnlyList<(Vector2 Foot, float FootHeight, Vector2 Top, float TopHeight)> Ladders { get; init; } = [];

    /// <summary>Water jets: from a nozzle to a place, the nozzle's height.</summary>
    public IReadOnlyList<(Vector2 From, Vector2 To, float Height)> Jets { get; init; } = [];
}

/// <summary>A vehicle of a scene: where, which kind (its size), its paint, its blue lights and brake lamps.</summary>
public sealed record TownSceneVehicle(TownPose Pose, TownVehicleSpec Spec, TownVehicleKind Kind, Color Paint, bool Siren = false, bool Braking = false)
{
    /// <summary>The body of a car (<see cref="TownVehicleKind.Car"/> only).</summary>
    public TownCarModel Model { get; init; }

    /// <summary>
    /// Its number among the vehicles of the game, the same in every moment (below <see cref="TownMoment.TrafficIds"/>),
    /// or -1: a <see cref="TownMoment"/> then numbers it by its place in the scene.
    /// </summary>
    public int Id { get; init; } = -1;
}

/// <summary>A person of a scene: the place, the height of the feet, the clothes; waving at a window, or lying.</summary>
public sealed record TownFigure(Vector2 Point, float Height, Color Clothes, bool Waving = false, bool Lying = false)
{
    /// <summary>The person walks or runs, the way of <see cref="Heading"/>.</summary>
    public bool Walking { get; init; }

    /// <summary>The way the person faces (a unit vector), or zero when it is not known.</summary>
    public Vector2 Heading { get; init; }
}

/// <summary>
/// The town from the driver's seat, in perspective, drawn with filled polygons (the painter's way: the sky, the ground
/// and its markings, then the upright things from the farthest to the nearest): the streets, the roundabout, the car
/// park and the zebra on the ground; the houses with their windows and pyramid roofs, the trees, the signs and the
/// traffic lights, the cars of the traffic and the walkers standing up. The things far off fade into the haze. In
/// front of the driver the bonnet, below the dashboard with the steering wheel, the speed and the indicators.
/// </summary>
public sealed partial class TownCockpitView(ICanvas canvas)
{
    private const float Near = 0.35f;
    private const float Far = 170f;
    private const float Roof = 3.6f;
    private const float Eaves = 0.55f;
    private const float Storey = 3.2f;

    private static readonly Color SkyTop = TownMap.Hex(0x6fa8dc);
    private static readonly Color Haze = TownMap.Hex(0xc9dbe6);
    private static readonly Color Grass = TownMap.Hex(0x6d9a4a);
    private static readonly Color PavementColour = TownMap.Hex(0xb9b5ab);
    private static readonly Color Asphalt = TownMap.Hex(0x4b4e53);
    private static readonly Color Marking = TownMap.Hex(0xf2f2ee);
    private static readonly Color IslandColour = TownMap.Hex(0x5f8f3d);
    private static readonly Color Glass = TownMap.Hex(0x3a4d5e);
    private static readonly Color Trunk = TownMap.Hex(0x6b4a2e);
    private static readonly Color Leaves = TownMap.Hex(0x3f7a35);
    private static readonly Color LeavesLight = TownMap.Hex(0x58923f);
    private static readonly Color Pole = TownMap.Hex(0x8a8f96);
    private static readonly Color Dashboard = TownMap.Hex(0x1d1f22);
    private static readonly Color Pillar = TownMap.Hex(0x111214);

    private readonly ICanvas canvas = canvas ?? throw new ArgumentNullException(nameof(canvas));
    private readonly List<(PointF[] Points, Color Colour, float Depth)> faces = [];
    private RectangleF field;
    private Vector2 eye;
    private Vector2 forward;
    private Vector2 right;
    private float focal;
    private float horizon;
    private float eyeHeight = 1.2f;
    private float time;

    // The east edge of the town: the motorway is drawn beyond it only.
    private float townEdge;
    private float dashboardTop;

    /// <summary>
    /// The picture from the driver's seat of <paramref name="car"/>: the town of the scene, then the bonnet in the
    /// car's paint (a lorry or a van has none) and the dashboard with the indicator (-1, 0, 1), the hazard lights and
    /// the blue light of the siren. <paramref name="look"/> turns the driver's head (radians, + to the right): the
    /// windscreen's pillars and the dashboard slide away, the side windows over the doors come into sight.
    /// </summary>
    public void Draw(RectangleF area, TownScene scene, TownVehicle car, Color paint, int indicator, bool siren = false, bool hazard = false, float look = 0f)
    {
        ArgumentNullException.ThrowIfNull(scene);
        ArgumentNullException.ThrowIfNull(car);
        time = scene.Time;
        var heading = TownPath.HeadingOf(TownPath.AngleOf(car.Heading) + look);
        var side = TownMap.RightOf(heading);

        var (driver, height) = SeatOf(car);
        Aim(area, driver, heading, side, area.Width * 0.62f, area.Y + area.Height * 0.4f, height);
        RenderScene(scene, true);
        DrawCabin(car, paint, indicator, siren, hazard, look);
        if (area.Width >= 320f && MathF.Abs(look) < 0.15f)
        {
            DrawMirrors(scene, car, paint, area);
        }
    }

    /// <summary>
    /// The eyes of the driver of a vehicle and their height. The driver sits on the left: in a car a little behind its
    /// middle, in a lorry or a van over its front wheels.
    /// </summary>
    public static (Vector2 Position, float Height) SeatOf(TownVehicle car)
    {
        ArgumentNullException.ThrowIfNull(car);
        var heading = car.Heading;
        var side = TownMap.RightOf(heading);
        return (car.Spec.CabOver
            ? car.Position + heading * (car.Spec.Length / 2f - 1.3f) - side * (car.Spec.Width / 2f - 0.7f)
            : car.Position - heading * 0.3f - side * 0.38f, car.Spec.EyeHeight);
    }

    // The camera: the part of the screen, the eye, the way it looks, its right (the left in a mirror), the lens and
    // the screen height of the horizon. Every polygon is cut to the part of the screen.
    private void Aim(RectangleF area, Vector2 at, Vector2 look, Vector2 across, float lens, float level, float height)
    {
        field = area;
        eye = at;
        forward = look;
        right = across;
        focal = lens;
        horizon = level;
        eyeHeight = height;
    }

    // The town as the camera sees it: the sky, the ground, then the upright things from the farthest to the nearest.
    private void RenderScene(TownScene scene, bool detailed)
    {
        townEdge = scene.Town.Size;
        DrawSky();
        DrawGround(scene);
        faces.Clear();
        AddBuildings(scene.Buildings, detailed);
        AddTrees(scene.Trees);
        AddSigns(scene.Town, scene.Time);
        AddTraffic(scene.Traffic);
        if (scene.Motorway is { } motorway)
        {
            AddMotorwayTraffic(motorway);
        }

        AddRails(scene.Town.Motorway);
        if (scene.Rails is { } rails)
        {
            AddRailTraffic(rails);
        }

        AddVehicles(scene.Vehicles);
        AddFires(scene.Fires);
        AddFigures(scene.Figures);
        AddLadders(scene.Ladders);
        AddJets(scene.Jets);
        if (scene.Zebra is { } zebra)
        {
            AddWalkers(zebra);
        }

        if (detailed)
        {
            foreach (var (point, colour) in scene.Beacons)
            {
                Billboard(point, 0f, 30f, 0.9f, Color.FromArgb(70, colour));
            }
        }

        foreach (var (points, colour, _) in faces.OrderByDescending(face => face.Depth))
        {
            Fill(points, colour);
        }
    }

    // The mirrors: the inner one at the top of the windscreen, the two side ones low at its edges; each shows the
    // road behind, the left and the right swapped as in a mirror, in its dark frame. The side ones show the flank of
    // the car at their inner edge.
    private void DrawMirrors(TownScene scene, TownVehicle car, Color paint, RectangleF main)
    {
        var w = main.Width;
        var h = main.Height;
        var heading = car.Heading;
        var side = TownMap.RightOf(heading);
        var frame = TownMap.Hex(0x111214);
        var inner = new RectangleF(main.X + w * 0.37f, main.Y + h * 0.04f, w * 0.26f, h * 0.085f);
        Frame(inner, frame, h * 0.012f);
        Aim(inner, car.Position + heading * 0.2f, -heading, side, inner.Width * 0.8f, inner.Y + inner.Height * 0.45f, car.Spec.EyeHeight + 0.05f);
        RenderScene(scene, false);
        foreach (var way in (ReadOnlySpan<float>)[-1f, 1f])
        {
            var rect = new RectangleF(way < 0f ? main.X + w * 0.025f : main.Right - w * 0.145f, dashboardTop - h * 0.21f, w * 0.12f, h * 0.1f);
            Frame(rect, frame, h * 0.012f);
            var mount = car.Position + heading * (car.Spec.Length / 2f - (car.Spec.CabOver ? 0.9f : 1.7f)) + side * (way * (car.Spec.Width / 2f + 0.25f));
            var look = Vector2.Normalize(-heading + side * (way * 0.1f));
            Aim(rect, mount, look, -TownMap.RightOf(look), rect.Width * 1.1f, rect.Y + rect.Height * 0.5f, car.Spec.EyeHeight - 0.15f);
            RenderScene(scene, false);

            // The flank of the own car at the mirror's inner edge.
            var edge = way < 0f ? rect.Right : rect.X;
            var wide = rect.Width * 0.22f;
            canvas.DrawPolygon([new PointF(edge, rect.Y + rect.Height * 0.35f), new PointF(edge + way * wide, rect.Y + rect.Height * 0.55f),
                new PointF(edge + way * wide * 0.9f, rect.Bottom), new PointF(edge, rect.Bottom)], Scale(paint, 0.85f), true);
        }
    }

    private void Frame(RectangleF rect, Color colour, float border) =>
        canvas.DrawBox(rect.X - border, rect.Y - border, rect.Width + 2f * border, rect.Height + 2f * border, true, colour);

    // A polygon cut to the camera's part of the screen.
    private void Fill(PointF[] points, Color colour)
    {
        var cut = new List<PointF>(points);
        foreach (var (axis, limit, keepBelow) in (ReadOnlySpan<(int, float, bool)>)[(0, field.Left, false), (0, field.Right, true), (1, field.Top, false), (1, field.Bottom, true)])
        {
            if (cut.Count < 3)
            {
                return;
            }

            var input = cut;
            cut = new List<PointF>(input.Count + 4);
            for (var i = 0; i < input.Count; i++)
            {
                var a = input[i];
                var b = input[(i + 1) % input.Count];
                var va = axis == 0 ? a.X : a.Y;
                var vb = axis == 0 ? b.X : b.Y;
                var inA = keepBelow ? va <= limit : va >= limit;
                var inB = keepBelow ? vb <= limit : vb >= limit;
                if (inA)
                {
                    cut.Add(a);
                }

                if (inA != inB)
                {
                    var t = (limit - va) / (vb - va);
                    cut.Add(new PointF(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t));
                }
            }
        }

        if (cut.Count >= 3)
        {
            canvas.DrawPolygon([.. cut], colour);
        }
    }

    private Vector3 ToCamera(Vector2 point, float height)
    {
        var offset = point - eye;
        return new Vector3(Vector2.Dot(offset, right), height - eyeHeight, Vector2.Dot(offset, forward));
    }

    private PointF Project(Vector3 camera) => new(field.X + field.Width / 2f + camera.X / camera.Z * focal, horizon - camera.Y / camera.Z * focal);

    private float DistanceOf(Vector2 point) => Vector2.Distance(point, eye);

    // A polygon in the camera's space, cut off at the near plane and projected; null when nothing of it is in front.
    private PointF[]? Clip(Vector3[] polygon)
    {
        var kept = new List<Vector3>(polygon.Length + 2);
        for (var i = 0; i < polygon.Length; i++)
        {
            var a = polygon[i];
            var b = polygon[(i + 1) % polygon.Length];
            if (a.Z >= Near)
            {
                kept.Add(a);
            }

            if ((a.Z >= Near) != (b.Z >= Near))
            {
                kept.Add(Vector3.Lerp(a, b, (Near - a.Z) / (b.Z - a.Z)));
            }
        }

        if (kept.Count < 3)
        {
            return null;
        }

        var points = new PointF[kept.Count];
        for (var k = 0; k < kept.Count; k++)
        {
            points[k] = Project(kept[k]);
        }

        return points;
    }

    private void Ground(IReadOnlyList<Vector2> polygon, Color colour)
    {
        if (Clip([.. polygon.Select(point => ToCamera(point, 0f))]) is { } points)
        {
            Fill(points, colour);
        }
    }

    private void GroundRect(float left, float top, float right, float bottom, Color colour)
    {
        // Far boxes are lost in the haze.
        var nearest = new Vector2(Math.Clamp(eye.X, left, right), Math.Clamp(eye.Y, top, bottom));
        if (DistanceOf(nearest) > Far)
        {
            return;
        }

        Ground([new Vector2(left, top), new Vector2(right, top), new Vector2(right, bottom), new Vector2(left, bottom)], colour);
    }

    // A street from the middle of one crossroads to the middle of the other, half its width to both sides (and beyond
    // its ends): a box of the grid, else a turned one.
    private void GroundBox(Vector2 a, Vector2 b, float half, Color colour)
    {
        if (a.X == b.X || a.Y == b.Y)
        {
            GroundRect(MathF.Min(a.X, b.X) - half, MathF.Min(a.Y, b.Y) - half, MathF.Max(a.X, b.X) + half, MathF.Max(a.Y, b.Y) + half, colour);
            return;
        }

        if (TownWorld.SegmentToPoint(a, b, eye) - half > Far)
        {
            return;
        }

        var along = Vector2.Normalize(b - a) * half;
        var across = TownMap.RightOf(along);
        Ground([a - along - across, b + along - across, b + along + across, a - along + across], colour);
    }

    // A street, so wide to both sides of its middle line: a box when it is straight, else a strip of four-cornered
    // pieces along its bends.
    private void GroundStreet(TownStreet street, float half, Color colour)
    {
        if (!street.Curved)
        {
            GroundBox(street.From.Position, street.To.Position, half, colour);
            return;
        }

        var box = street.Bounds;
        if (eye.X < box.Left - Far - half || eye.X > box.Right + Far + half || eye.Y < box.Top - Far - half || eye.Y > box.Bottom + Far + half)
        {
            return;
        }

        var points = street.Points;
        var before = TownMap.RightOf(Vector2.Normalize(points[1] - points[0])) * half;
        for (var k = 1; k < points.Count; k++)
        {
            var way = Vector2.Normalize(points[k] - points[k - 1]);
            var after = TownMap.RightOf(k + 1 < points.Count ? Vector2.Normalize(way + Vector2.Normalize(points[k + 1] - points[k])) : way) * half;
            if (TownWorld.SegmentToPoint(points[k - 1], points[k], eye) - half <= Far)
            {
                Ground([points[k - 1] - before, points[k] - after, points[k] + after, points[k - 1] + before], colour);
            }

            before = after;
        }
    }

    // The paved area of a crossroads of the varied town (on the grid its streets' boxes cover it): a turning circle at
    // a dead end, else the mouths of its arms joined round it.
    private void JunctionArea(TownMap town, TownJunction junction, float half, Color colour)
    {
        if (town.Layout == TownLayout.Grid || DistanceOf(junction.Position) - junction.Reach - TownMap.TurnRadius > Far)
        {
            return;
        }

        if (junction.DeadEnd)
        {
            GroundDisc(junction.Position, TownMap.TurnRadius + half - TownMap.Road / 2f, colour);
            return;
        }

        if (junction.ArmCount >= 2)
        {
            Ground(TownView.MouthsOf(junction, half), colour);
        }

        GroundDisc(junction.Position, half, colour);
    }

    private void GroundLine(Vector2 a, Vector2 b, float width, Color colour, float reach = 90f)
    {
        if (DistanceOf((a + b) / 2f) > reach + Vector2.Distance(a, b) / 2f)
        {
            return;
        }

        var side = TownMap.RightOf(Vector2.Normalize(b - a)) * (width / 2f);
        Ground([a - side, b - side, b + side, a + side], colour);
    }

    private void GroundDisc(Vector2 middle, float radius, Color colour)
    {
        if (DistanceOf(middle) - radius > Far)
        {
            return;
        }

        var points = new Vector2[32];
        for (var k = 0; k < points.Length; k++)
        {
            var angle = k * MathF.Tau / points.Length;
            points[k] = middle + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * radius;
        }

        Ground(points, colour);
    }

    // An upright face of the town: its corners on the ground and in the air, sorted with the others by its distance.
    // (A small face lying on a bigger one - a lamp on the tail, a window in a wall - is given the middle of that one
    // as its anchor: it is sorted with it and drawn just after it, at whatever angle the two are seen. Sorted by its
    // own middle, the one of two lamps farther from the driver would be painted over by the face it lies on.)
    private void Face((Vector2 Point, float Height)[] corners, Color colour, float bias = 0f, Vector2? anchor = null)
    {
        var middle = Vector2.Zero;
        foreach (var (point, _) in corners)
        {
            middle += point;
        }

        middle /= corners.Length;
        var distance = DistanceOf(anchor ?? middle);
        if (distance > Far)
        {
            return;
        }

        if (Clip([.. corners.Select(corner => ToCamera(corner.Point, corner.Height))]) is { } points)
        {
            faces.Add((points, Fog(colour, distance), distance - bias));
        }
    }

    // A flat shape that always faces the driver, standing at a place between two heights.
    private void Billboard(Vector2 point, float bottom, float top, float halfWidth, Color colour, float bias = 0f)
    {
        Face([(point - right * halfWidth, bottom), (point + right * halfWidth, bottom), (point + right * halfWidth, top), (point - right * halfWidth, top)], colour, bias);
    }

    // A regular polygon facing the driver, its middle at a height.
    private void Plate(Vector2 point, float height, float radius, int corners, float turn, Color colour, float bias)
    {
        var points = new (Vector2, float)[corners];
        for (var k = 0; k < corners; k++)
        {
            var angle = turn + k * MathF.Tau / corners;
            points[k] = (point + right * (MathF.Cos(angle) * radius), height - MathF.Sin(angle) * radius);
        }

        Face(points, colour, bias);
    }

    private static Color Fog(Color colour, float distance)
    {
        var amount = Math.Clamp((distance - 60f) / 110f, 0f, 0.85f);
        return Color.FromArgb(colour.A, (int)(colour.R + (Haze.R - colour.R) * amount), (int)(colour.G + (Haze.G - colour.G) * amount),
            (int)(colour.B + (Haze.B - colour.B) * amount));
    }

    private void DrawSky()
    {
        const int bands = 8;
        var height = (horizon - field.Y) / bands;
        for (var k = 0; k < bands; k++)
        {
            var amount = k / (float)(bands - 1);
            var colour = Color.FromArgb((int)(SkyTop.R + (Haze.R - SkyTop.R) * amount), (int)(SkyTop.G + (Haze.G - SkyTop.G) * amount),
                (int)(SkyTop.B + (Haze.B - SkyTop.B) * amount));
            canvas.DrawBox(field.X, field.Y + k * height, field.Width, height + 1f, true, colour);
        }

        canvas.DrawBox(field.X, horizon, field.Width, field.Bottom - horizon, true, Fog(Grass, Far));
    }

    private void DrawGround(TownScene scene)
    {
        var town = scene.Town;
        var outer = TownMap.Road / 2f + TownMap.Pavement;
        var half = TownMap.Road / 2f;
        Ground([eye + forward * 0.5f - right * 600f, eye + forward * 0.5f + right * 600f, eye + forward * 140f + right * 600f, eye + forward * 140f - right * 600f], Grass);
        GroundMotorway(town.Motorway);
        GroundRails(town);
        foreach (var street in town.Streets.Where(street => !street.Highway))
        {
            GroundStreet(street, outer, PavementColour);
        }

        foreach (var junction in town.Junctions.Where(junction => !junction.Highway))
        {
            JunctionArea(town, junction, outer, PavementColour);
        }

        var park = TownMap.CarPark;
        GroundRect(park.Left - 2f, park.Top - 2f, park.Right + 2f, park.Bottom + 2f, PavementColour);
        GroundDisc(town.Ring.Position, TownMap.Entry + TownMap.Pavement - 2f, PavementColour);
        foreach (var street in town.Streets)
        {
            GroundStreet(street, half, Asphalt);
        }

        foreach (var junction in town.Junctions.Where(junction => !junction.Highway))
        {
            JunctionArea(town, junction, half, Asphalt);
        }

        GroundRect(park.Left, park.Top, park.Right, park.Bottom, Asphalt);
        GroundDisc(town.Ring.Position, TownMap.Entry - 2f, Asphalt);
        foreach (var street in town.Streets.Where(street => street.Stop != 0))
        {
            var bay = TownMap.BayOf(street);
            var side = TownMap.RightOf(bay.Heading);
            if (DistanceOf(bay.Position) < Far)
            {
                Ground([street.Middle + bay.Heading * (TownMap.BayHalf + 3.5f) + side * (TownMap.Road / 2f - 0.1f), street.Middle - bay.Heading * (TownMap.BayHalf + 3.5f) + side * (TownMap.Road / 2f - 0.1f),
                    bay.Position - bay.Heading * TownMap.BayHalf + side * 1.75f, bay.Position + bay.Heading * TownMap.BayHalf + side * 1.75f], Asphalt);
            }
        }

        foreach (var street in town.Streets)
        {
            Markings(street);
        }

        foreach (var junction in town.Junctions)
        {
            StopLines(junction);
        }

        GroundRailTops(town);
        GroundDisc(town.Ring.Position, TownMap.Island + 0.6f, Marking);
        GroundDisc(town.Ring.Position, TownMap.Island, IslandColour);
        if (scene.Zebra is { } zebra && DistanceOf(zebra.Position) < 90f)
        {
            var along = zebra.Along;
            var across = zebra.Across;
            for (var u = -half + 0.5f; u < half; u += 1f)
            {
                var at = zebra.Position + across * u;
                GroundLine(at - along * 1.6f, at + along * 1.6f, 0.5f, Marking);
            }
        }
    }

    private void Markings(TownStreet street)
    {
        var box = street.Bounds;
        if (street.OneWay != 0 || eye.X < box.Left - 120f || eye.X > box.Right + 120f || eye.Y < box.Top - 120f || eye.Y > box.Bottom + 120f)
        {
            return;
        }

        var start = street.From.StopOf(street.Arm) + 0.5f;
        var end = street.Length - street.To.StopOf(street.ToArm) - 0.5f;
        if (street.NoOvertaking)
        {
            // The solid line: round a bend along the pieces of the street, between its stop lines.
            if (street.Curved)
            {
                var points = street.Points;
                for (var k = 2; k < points.Count - 1; k++)
                {
                    GroundLine(points[k - 1], points[k], 0.2f, Marking, 120f);
                }
            }
            else
            {
                GroundLine(street.PoseAt(start).Position, street.PoseAt(end).Position, 0.2f, Marking, 120f);
            }

            return;
        }

        for (var d = start; d < end; d += 6f)
        {
            GroundLine(street.PoseAt(d).Position, street.PoseAt(MathF.Min(end, d + 3f)).Position, 0.16f, Marking);
        }
    }

    private void StopLines(TownJunction junction)
    {
        if (DistanceOf(junction.Position) > 90f)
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
            var side = TownMap.RightOf(inbound);
            var line = junction.Position - inbound * (junction.StopOf(arm) + 0.3f);
            if (control == TownControl.Yield && !junction.Lights)
            {
                for (var u = 0.3f; u < TownMap.Road / 2f - 0.3f; u += 1.2f)
                {
                    GroundLine(line + side * u, line + side * (u + 0.6f), 0.35f, Marking);
                }
            }
            else
            {
                GroundLine(line + side * 0.2f, line + side * (TownMap.Road / 2f - 0.3f), 0.5f, Marking);
            }
        }
    }

    private void AddBuildings(IEnumerable<TownBuilding> buildings, bool detailed)
    {
        foreach (var building in buildings)
        {
            var middle = new Vector2(building.X, building.Z);
            var reach = MathF.Max(building.Width, building.Depth);
            if (DistanceOf(middle) - reach > Far || Vector2.Dot(middle - eye, forward) < -reach)
            {
                continue;
            }

            var corners = building.Corners();
            var near = detailed && DistanceOf(middle) - reach < 60f;
            for (var k = 0; k < 4; k++)
            {
                var a = corners[k];
                var b = corners[(k + 1) % 4];
                var outward = Vector2.Normalize((a + b) / 2f - middle);
                if (Vector2.Dot(eye - (a + b) / 2f, outward) <= 0f)
                {
                    continue;
                }

                // A wall lit by the sun from the south-west is lighter.
                var shade = 0.82f + 0.18f * Vector2.Dot(outward, Vector2.Normalize(new Vector2(-1f, 1f)));
                Face([(a, 0f), (b, 0f), (b, building.Height), (a, building.Height)], Scale(building.Wall, shade));
                if (near)
                {
                    Windows(a, b, building.Height);
                }

                if (building.FlatRoof)
                {
                    continue;
                }

                var apex = (middle, building.Height + Roof);
                var ea = a + (a - middle) * (Eaves / (Vector2.Distance(a, middle) + 0.01f));
                var eb = b + (b - middle) * (Eaves / (Vector2.Distance(b, middle) + 0.01f));
                Face([(ea, building.Height), (eb, building.Height), apex], Scale(building.Roof, shade), -0.5f);
            }
        }
    }

    // Five windows on every floor of a wall (the ground floor's middle one a door).
    private void Windows(Vector2 a, Vector2 b, float height)
    {
        var floors = Math.Max(1, (int)MathF.Round(height / Storey));
        var along = b - a;
        var outward = TownMap.RightOf(Vector2.Normalize(along)) * -0.05f;
        for (var floor = 0; floor < floors; floor++)
        {
            for (var k = 0; k < 5; k++)
            {
                var u = (k + 0.5f) / 5f;
                var door = floor == 0 && k == 2;
                var low = floor * Storey + (door ? 0f : 1f);
                var high = floor * Storey + (door ? 2.2f : 2.3f);
                var p = a + along * (u - 0.05f) + outward;
                var q = a + along * (u + 0.05f) + outward;
                Face([(p, low), (q, low), (q, high), (p, high)], door ? TownMap.Hex(0x5a3a22) : Glass, 0.3f, (a + b) / 2f);
            }
        }
    }

    private void AddTrees(IEnumerable<Vector2> trees)
    {
        foreach (var tree in trees)
        {
            var distance = DistanceOf(tree);
            if (distance > Far || Vector2.Dot(tree - eye, forward) < -3f)
            {
                continue;
            }

            Billboard(tree, 0f, 2.6f, 0.22f, Trunk);
            Plate(tree, 4.2f, 2.5f, 10, 0f, Leaves, 0.1f);
            Plate(tree + right * 0.4f, 4.6f, 1.6f, 8, 0.3f, LeavesLight, 0.2f);
        }
    }

    // The traffic lights at the crossroads, and every sign of the town (the scenery's, so the view from above and
    // this one stand the same signs): from behind only its pole and the grey back of its plate are seen.
    private void AddSigns(TownMap town, float time)
    {
        foreach (var junction in town.Junctions)
        {
            if (!junction.Lights || DistanceOf(junction.Position) > 120f)
            {
                continue;
            }

            foreach (var arm in junction.Arms)
            {
                var inbound = junction.Inbound(arm);
                var at = junction.Position - inbound * (junction.StopOf(arm) + 1.6f) + TownMap.RightOf(inbound) * (TownMap.Road / 2f + 1f);
                Billboard(at, 0f, 3.4f, 0.07f, Pole);
                Billboard(at, 2.4f, 3.6f, 0.3f, TownMap.Hex(0x222222), 0.1f);
                if (Vector2.Dot(forward, inbound) > 0.2f)
                {
                    var light = TownMap.LightOf(junction, arm, time);
                    var height = light switch { TownLight.Red => 3.35f, TownLight.Amber => 3f, _ => 2.65f };
                    var colour = light switch { TownLight.Red => TownMap.Hex(0xff3b30), TownLight.Amber => TownMap.Hex(0xffb020), _ => TownMap.Hex(0x37d65a) };
                    Plate(at, height, 0.16f, 8, 0f, colour, 0.2f);
                }
            }
        }

        foreach (var sign in TownScenery.SignsOf(town))
        {
            if (DistanceOf(sign.Position) > 120f || Vector2.Dot(sign.Position - eye, forward) < -2f)
            {
                continue;
            }

            AddSign(sign, Vector2.Dot(forward, sign.Facing) < -0.2f);
        }
    }

    private static readonly Color SignRed = TownMap.Hex(0xc62828);
    private static readonly Color SignBlue = TownMap.Hex(0x1f5fb0);
    private static readonly Color SignBack = TownMap.Hex(0x9aa0a6);

    // A sign on its pole; its face with its picture when it looks at the driver.
    private void AddSign(TownSign sign, bool facing)
    {
        var at = sign.Position;
        var h = sign.Height;
        var board = sign.Kind is TownSignKind.TownBegins or TownSignKind.TownEnds;
        Billboard(at, 0f, board ? h - 0.35f : h, board ? 0.04f : 0.05f, Pole);
        if (board)
        {
            Billboard(at + right * 0.55f, 0f, h - 0.35f, 0.04f, Pole);
        }

        if (!facing)
        {
            if (sign.Kind != TownSignKind.LevelCrossing)
            {
                Billboard(board ? at + right * 0.275f : at, h - (board ? 0.35f : 0.4f), h + (board ? 0.35f : 0.4f), board ? 0.65f : 0.38f, SignBack, 0.1f);
            }

            return;
        }

        switch (sign.Kind)
        {
            case TownSignKind.Stop:
                Plate(at, h, 0.42f, 8, MathF.PI / 8f, SignRed, 0.1f);
                Billboard(at, h - 0.04f, h + 0.04f, 0.25f, Color.White, 0.2f);
                break;
            case TownSignKind.GiveWay:
                // The triangle standing on its point.
                Plate(at, h, 0.5f, 3, MathF.PI / 2f, SignRed, 0.1f);
                Plate(at, h + 0.02f, 0.3f, 3, MathF.PI / 2f, Color.White, 0.2f);
                break;
            case TownSignKind.PriorityRoad:
                Plate(at, h, 0.45f, 4, 0f, Color.White, 0.1f);
                Plate(at, h, 0.3f, 4, 0f, TownMap.Hex(0xf2c230), 0.2f);
                break;
            case TownSignKind.NoLeftTurn:
                Plate(at, h, 0.32f, 12, 0f, SignRed, 0.1f);
                Plate(at, h, 0.24f, 12, 0f, Color.White, 0.2f);
                Sheet(at, h, [(0.05f, -0.15f), (0.11f, -0.15f), (0.11f, 0.04f), (0.05f, 0.04f)], Color.Black, 0.3f);
                Sheet(at, h, [(-0.12f, 0.04f), (0.11f, 0.04f), (0.11f, 0.1f), (-0.12f, 0.1f)], Color.Black, 0.3f);
                Sheet(at, h, [(-0.2f, -0.2f), (0.2f, 0.17f), (0.17f, 0.21f), (-0.17f, -0.23f)], SignRed, 0.4f);
                break;
            case TownSignKind.SpeedLimit:
                Plate(at, h, 0.42f, 16, 0f, SignRed, 0.1f);
                Plate(at, h, 0.32f, 16, 0f, Color.White, 0.2f);
                Digits(at, h, sign.Text, 0.2f, Color.Black, 0.3f);
                break;
            case TownSignKind.NoEntry:
                Plate(at, h, 0.42f, 16, 0f, SignRed, 0.1f);
                Billboard(at, h - 0.07f, h + 0.07f, 0.28f, Color.White, 0.2f);
                break;
            case TownSignKind.DeadEnd:
                Plate(at, h, 0.42f, 4, MathF.PI / 4f, SignBlue, 0.1f);
                Billboard(at, h - 0.2f, h + 0.12f, 0.06f, Color.White, 0.2f);
                Billboard(at, h + 0.12f, h + 0.2f, 0.16f, SignRed, 0.2f);
                break;
            case TownSignKind.OneWay:
                Plate(at, h, 0.42f, 4, MathF.PI / 4f, SignBlue, 0.1f);
                Billboard(at, h - 0.2f, h + 0.08f, 0.05f, Color.White, 0.2f);
                Sheet(at, h, [(-0.14f, 0.06f), (0.14f, 0.06f), (0f, 0.22f)], Color.White, 0.2f);
                break;
            case TownSignKind.BusStop:
                Plate(at, h, 0.42f, 4, MathF.PI / 4f, SignBlue, 0.1f);
                Billboard(at, h - 0.12f, h + 0.14f, 0.18f, Color.White, 0.2f);
                Billboard(at, h + 0.02f, h + 0.1f, 0.14f, SignBlue, 0.3f);
                break;
            case TownSignKind.EqualCrossroads:
                Warning(at, h);
                Billboard(at, h - 0.12f, h + 0.16f, 0.035f, Color.Black, 0.3f);
                Billboard(at, h + 0.0f, h + 0.05f, 0.13f, Color.Black, 0.3f);
                break;
            case TownSignKind.Bends:
                Warning(at, h);
                Sheet(at, h, [(-0.1f, -0.14f), (0.07f, -0.02f), (0.03f, 0.01f), (-0.13f, -0.11f)], Color.Black, 0.3f);
                Sheet(at, h, [(0.07f, -0.02f), (-0.08f, 0.1f), (-0.04f, 0.13f), (0.1f, 0.01f)], Color.Black, 0.3f);
                break;
            case TownSignKind.RailwayWarning:
                // A fence: the barrier's posts and rails.
                Warning(at, h);
                foreach (var post in (ReadOnlySpan<float>)[-0.12f, 0f, 0.12f])
                {
                    Sheet(at, h, [(post - 0.02f, -0.14f), (post + 0.02f, -0.14f), (post + 0.02f, 0.1f), (post - 0.02f, 0.1f)], Color.Black, 0.3f);
                }

                Billboard(at, h - 0.06f, h - 0.02f, 0.16f, Color.Black, 0.3f);
                Billboard(at, h + 0.03f, h + 0.07f, 0.16f, Color.Black, 0.3f);
                break;
            case TownSignKind.TramWarning:
                // A tram from the front: its body, its windows, the pole up to the wire.
                Warning(at, h);
                Billboard(at, h - 0.15f, h + 0.07f, 0.11f, Color.Black, 0.3f);
                Billboard(at, h - 0.03f, h + 0.04f, 0.08f, Color.White, 0.35f);
                Billboard(at, h + 0.07f, h + 0.16f, 0.012f, Color.Black, 0.3f);
                break;
            case TownSignKind.TownBegins:
            case TownSignKind.TownEnds:
                var middle = at + right * 0.275f;
                Billboard(middle, h - 0.35f, h + 0.35f, 0.65f, Color.Black, 0.1f);
                Billboard(middle, h - 0.3f, h + 0.3f, 0.6f, Color.White, 0.2f);
                Billboard(middle, h + 0.02f, h + 0.12f, 0.4f, TownMap.Hex(0x333333), 0.3f);
                Billboard(middle, h - 0.14f, h - 0.08f, 0.25f, TownMap.Hex(0x555555), 0.3f);
                if (sign.Kind == TownSignKind.TownEnds)
                {
                    Sheet(middle, h, [(-0.6f, -0.26f), (0.54f, 0.3f), (0.6f, 0.26f), (-0.54f, -0.3f)], SignRed, 0.4f);
                }

                break;
            case TownSignKind.Motorway:
            case TownSignKind.MotorwayEnds:
                // The white bridge over the road with its two carriageways.
                Plate(at, h, 0.45f, 4, MathF.PI / 4f, SignBlue, 0.1f);
                Billboard(at, h + 0.06f, h + 0.14f, 0.24f, Color.White, 0.2f);
                foreach (var leg in (ReadOnlySpan<float>)[-0.2f, 0.2f])
                {
                    Sheet(at, h, [(leg - 0.03f, -0.04f), (leg + 0.03f, -0.04f), (leg + 0.03f, 0.08f), (leg - 0.03f, 0.08f)], Color.White, 0.2f);
                }

                Sheet(at, h, [(-0.13f, -0.22f), (-0.05f, -0.22f), (-0.02f, 0.04f), (-0.05f, 0.04f)], Color.White, 0.2f);
                Sheet(at, h, [(0.05f, -0.22f), (0.13f, -0.22f), (0.05f, 0.04f), (0.02f, 0.04f)], Color.White, 0.2f);
                if (sign.Kind == TownSignKind.MotorwayEnds)
                {
                    Sheet(at, h, [(-0.3f, -0.26f), (0.26f, 0.3f), (0.3f, 0.26f), (-0.26f, -0.3f)], SignRed, 0.4f);
                }

                break;
            case TownSignKind.LevelCrossing:
                // The St Andrew's cross: two crossed bars, white with a red rim.
                foreach (var way in (ReadOnlySpan<float>)[-1f, 1f])
                {
                    Bar(at, h, way, 0.62f, 0.12f, SignRed, 0.1f);
                    Bar(at, h, way, 0.56f, 0.07f, Color.White, 0.2f);
                }

                break;
        }
    }

    // A warning sign: the red triangle on its base, white inside.
    private void Warning(Vector2 at, float height)
    {
        Plate(at, height, 0.55f, 3, -MathF.PI / 2f, SignRed, 0.1f);
        Plate(at, height - 0.02f, 0.38f, 3, -MathF.PI / 2f, Color.White, 0.2f);
    }

    // A shape on the face of a sign: its corners across the face (+ to the right) and up from the middle.
    private void Sheet(Vector2 at, float height, ReadOnlySpan<(float Across, float Up)> shape, Color colour, float bias)
    {
        var corners = new (Vector2, float)[shape.Length];
        for (var k = 0; k < shape.Length; k++)
        {
            corners[k] = (at + right * shape[k].Across, height + shape[k].Up);
        }

        Face(corners, colour, bias, at);
    }

    // A bar of the St Andrew's cross, leaning to the right (1) or to the left (-1), of a half length and a half width.
    private void Bar(Vector2 at, float height, float lean, float half, float thick, Color colour, float bias)
    {
        var along = new Vector2(lean * 0.8f, 0.6f) * half;
        var across = new Vector2(-0.6f, lean * 0.8f) * thick;
        Sheet(at, height, [(-along.X - across.X, -along.Y - across.Y), (along.X - across.X, along.Y - across.Y), (along.X + across.X, along.Y + across.Y),
            (-along.X + across.X, -along.Y + across.Y)], colour, bias);
    }

    // The segments of the digits 0-9 (a, b, c, d, e, f, g as on a display).
    private static readonly string[] Segments = ["abcdef", "bc", "abged", "abgcd", "fgbc", "afgcd", "afgedc", "abc", "abcdefg", "abcdfg"];

    // A number on a sign, as lines of a display, the digits so high, side by side round the middle.
    private void Digits(Vector2 at, float height, string text, float size, Color colour, float bias)
    {
        var width = size * 0.5f;
        var gap = size * 0.2f;
        var stroke = size * 0.11f;
        var left = -(text.Length * width + (text.Length - 1) * gap) / 2f;
        foreach (var character in text)
        {
            if (character is >= '0' and <= '9')
            {
                var (x0, x1, y0, y1, ym) = (left, left + width, -size / 2f, size / 2f, 0f);
                foreach (var segment in Segments[character - '0'])
                {
                    var (a, b) = segment switch
                    {
                        'a' => ((x0, y1), (x1, y1)),
                        'b' => ((x1, y1), (x1, ym)),
                        'c' => ((x1, ym), (x1, y0)),
                        'd' => ((x0, y0), (x1, y0)),
                        'e' => ((x0, ym), (x0, y0)),
                        'f' => ((x0, y1), (x0, ym)),
                        _ => ((x0, ym), (x1, ym))
                    };
                    var horizontal = MathF.Abs(a.Item2 - b.Item2) < 1e-4f;
                    var (dx, dy) = horizontal ? (0f, stroke / 2f) : (stroke / 2f, 0f);
                    Sheet(at, height, [(MathF.Min(a.Item1, b.Item1) - dx, MathF.Min(a.Item2, b.Item2) - dy), (MathF.Max(a.Item1, b.Item1) + dx, MathF.Min(a.Item2, b.Item2) - dy),
                        (MathF.Max(a.Item1, b.Item1) + dx, MathF.Max(a.Item2, b.Item2) + dy), (MathF.Min(a.Item1, b.Item1) - dx, MathF.Max(a.Item2, b.Item2) + dy)], colour, bias);
                }
            }

            left += width + gap;
        }
    }

    private void AddTraffic(TownTraffic traffic)
    {
        foreach (var car in traffic.Cars)
        {
            var pose = car.Pose;
            if (DistanceOf(pose.Position) > 130f || Vector2.Dot(pose.Position - eye, forward) < -car.Length)
            {
                continue;
            }

            if (car.Bus)
            {
                AddBus(pose, car.Length, car.Width, car.Paint, car.Braking, car.Indicator);
            }
            else if (car.Service)
            {
                // A police car or an ambulance: its stripe, and the bar of blue lights on its roof.
                var police = car.Kind == TownVehicleKind.PoliceCar;
                AddCar(pose, car.Length, car.Width, car.Model, car.Paint, car.Braking, police ? TownMap.Hex(0x1f4e9c) : TownMap.Hex(0xd32f2f), car.Indicator, car.Flash);
                var roof = police ? 1.6f : 2.55f;
                var bar = pose.Position + pose.Heading * (police ? -0.3f : car.Length / 2f - 0.6f);
                var blue = car.Siren && time * 4f % 1f < 0.5f ? TownMap.Hex(0x4aa3ff) : TownMap.Hex(0x1b3f73);
                Box(new TownPose(bar, pose.Heading), 0.35f, car.Width - 0.3f, roof - 0.15f, roof, blue);
            }
            else
            {
                AddCar(pose, car.Length, car.Width, car.Model, car.Paint, car.Braking, null, car.Indicator, car.Flash);
            }
        }
    }

    private void Box(TownPose pose, float length, float width, float bottom, float top, Color colour)
    {
        var along = pose.Heading * (length / 2f);
        var across = TownMap.RightOf(pose.Heading) * (width / 2f);
        var corners = new[] { pose.Position + along - across, pose.Position + along + across, pose.Position - along + across, pose.Position - along - across };
        for (var k = 0; k < 4; k++)
        {
            var a = corners[k];
            var b = corners[(k + 1) % 4];
            var outward = (a + b) / 2f - pose.Position;
            if (Vector2.Dot(eye - (a + b) / 2f, outward) > 0f)
            {
                Face([(a, bottom), (b, bottom), (b, top), (a, top)], Scale(colour, k % 2 == 0 ? 0.92f : 0.8f));
            }
        }

        if (top < eyeHeight)
        {
            Face([.. corners.Select(corner => (corner, top))], Scale(colour, 1.08f), -0.1f);
        }
    }

    private void AddVehicles(IEnumerable<TownSceneVehicle> vehicles)
    {
        foreach (var vehicle in vehicles)
        {
            var pose = vehicle.Pose;
            var spec = vehicle.Spec;
            if (DistanceOf(pose.Position) > 140f || Vector2.Dot(pose.Position - eye, forward) < -spec.Length)
            {
                continue;
            }

            var on = time * 4f % 1f < 0.5f;
            switch (vehicle.Kind)
            {
                case TownVehicleKind.FireEngine:
                    Box(pose, spec.Length, spec.Width, 0.5f, 2.7f, vehicle.Paint);
                    Box(new TownPose(pose.Position - pose.Heading * 0.8f, pose.Heading), spec.Length - 2.6f, 0.8f, 2.7f, 3f, TownMap.Hex(0xc9c9c9));
                    Box(new TownPose(pose.Position + pose.Heading * (spec.Length / 2f - 0.05f), pose.Heading), 0.1f, spec.Width - 0.3f, 1.4f, 2.5f, Glass);
                    Wheels(pose, spec.Length, spec.Width, 0.5f);
                    break;
                case TownVehicleKind.Ambulance:
                    AddCar(pose, spec.Length, spec.Width, TownCarModel.Van, Color.White, vehicle.Braking, TownMap.Hex(0xd32f2f));
                    break;
                case TownVehicleKind.PoliceCar:
                    AddCar(pose, spec.Length, spec.Width, TownCarModel.Sedan, Color.White, vehicle.Braking, TownMap.Hex(0x1f4e9c));
                    break;
                default:
                    AddCar(pose, spec.Length, spec.Width, vehicle.Model, vehicle.Paint, vehicle.Braking);
                    break;
            }

            if (vehicle.Kind != TownVehicleKind.Car)
            {
                var roof = vehicle.Kind switch { TownVehicleKind.FireEngine => 3.1f, TownVehicleKind.Ambulance => 2.55f, _ => 1.6f };
                var bar = pose.Position + pose.Heading * (vehicle.Kind == TownVehicleKind.PoliceCar ? -0.3f : spec.Length / 2f - 0.6f);
                var blue = vehicle.Siren && on ? TownMap.Hex(0x4aa3ff) : TownMap.Hex(0x1b3f73);
                Box(new TownPose(bar, pose.Heading), 0.35f, spec.Width - 0.3f, roof - 0.15f, roof, blue);
            }
        }
    }

    // The flames over a burning house and out of its windows, the smoke rising, all flickering.
    private void AddFires(IEnumerable<(TownBuilding Building, float Flame)> fires)
    {
        foreach (var (building, flame) in fires)
        {
            var middle = new Vector2(building.X, building.Z);
            if (DistanceOf(middle) > Far || flame <= 0f)
            {
                continue;
            }

            var strength = 0.5f + flame / 200f;
            var count = 3 + (int)(flame / 20f);
            for (var k = 0; k < count; k++)
            {
                var angle = k * 2.4f + time * 0.7f;
                var spot = middle + new Vector2(MathF.Cos(angle) * building.Width * 0.3f, MathF.Sin(angle) * building.Depth * 0.3f);
                var size = (1.3f + 0.7f * MathF.Sin(time * 9f + k)) * strength;
                var height = building.Height + Roof * 0.4f + size;
                Plate(spot, height, size * 1.5f, 7, time * 3f + k, Color.FromArgb(220, 255, 90, 20), -0.5f);
                Plate(spot, height - size * 0.2f, size * 0.8f, 6, -time * 2f + k, Color.FromArgb(240, 255, 210, 60), -0.6f);
            }

            // Flames out of the windows of the walls toward the driver.
            for (var k = 0; k < 4; k++)
            {
                var side = k % 2 == 0 ? new Vector2(building.Width / 2f + 0.3f, 0f) : new Vector2(0f, building.Depth / 2f + 0.3f);
                var outward = k < 2 ? side : -side;
                var spot = middle + outward + TownMap.RightOf(Vector2.Normalize(outward)) * ((k - 1.5f) * 2.5f);
                if (Vector2.Dot(eye - spot, outward) <= 0f)
                {
                    continue;
                }

                var floor = 1 + k % Math.Max(1, (int)(building.Height / Storey) - 1);
                Plate(spot, floor * Storey + 1.7f + 0.2f * MathF.Sin(time * 11f + k), 0.7f * strength, 6, time * 4f, Color.FromArgb(230, 255, 120, 30), -0.4f);
            }

            for (var k = 0; k < 4; k++)
            {
                var rise = (time * 2f + k * 3f) % 12f;
                var spot = middle + new Vector2(rise * 0.4f, -rise * 0.3f);
                Plate(spot, building.Height + Roof + 2f + rise, 1.6f + rise * 0.25f, 9, k, Color.FromArgb(Math.Max(30, 150 - (int)(rise * 10f)), 70, 70, 70), -1f);
            }
        }
    }

    private void AddFigures(IEnumerable<TownFigure> figures)
    {
        foreach (var figure in figures)
        {
            if (DistanceOf(figure.Point) > 120f)
            {
                continue;
            }

            var foot = figure.Height;
            if (figure.Lying)
            {
                Billboard(figure.Point, foot, foot + 0.35f, 0.85f, figure.Clothes, 0.2f);
                Plate(figure.Point + right * 0.95f, foot + 0.2f, 0.15f, 8, 0f, TownMap.Hex(0xe8c39e), 0.3f);
                continue;
            }

            Billboard(figure.Point, foot, foot + 0.85f, 0.16f, TownMap.Hex(0x2b2b40), 0.2f);
            Billboard(figure.Point, foot + 0.85f, foot + 1.45f, 0.23f, figure.Clothes, 0.25f);
            Plate(figure.Point, foot + 1.62f, 0.13f, 8, 0f, TownMap.Hex(0xe8c39e), 0.3f);
            if (figure.Waving)
            {
                var swing = MathF.Sin(time * 8f) * 0.25f;
                var hand = figure.Point + right * (0.35f + swing);
                Face([(figure.Point + right * 0.2f, foot + 1.35f), (figure.Point + right * 0.27f, foot + 1.35f), (hand + right * 0.05f, foot + 1.9f), (hand, foot + 1.9f)], figure.Clothes, 0.3f);
            }
        }
    }

    private void AddLadders(IEnumerable<(Vector2 Foot, float FootHeight, Vector2 Top, float TopHeight)> ladders)
    {
        var rail = TownMap.Hex(0xd9d9d9);
        foreach (var (foot, low, top, high) in ladders)
        {
            var along = top - foot;
            var side = along.LengthSquared() > 0.01f ? TownMap.RightOf(Vector2.Normalize(along)) * 0.4f : right * 0.4f;
            Face([(foot - side, low), (foot + side, low), (top + side, high), (top - side, high)], Color.FromArgb(150, rail), -0.2f);
            var length = MathF.Sqrt(along.LengthSquared() + (high - low) * (high - low));
            for (var d = 0.5f; d < length; d += 1f)
            {
                var u = d / length;
                var point = foot + along * u;
                var height = low + (high - low) * u;
                Face([(point - side, height), (point + side, height), (point + side, height + 0.08f), (point - side, height + 0.08f)], rail, -0.1f);
            }
        }
    }

    // A water jet: drops along an arc from the nozzle to its place.
    private void AddJets(IEnumerable<(Vector2 From, Vector2 To, float Height)> jets)
    {
        foreach (var (from, to, height) in jets)
        {
            for (var k = 1; k <= 12; k++)
            {
                var u = (k + time * 6f % 1f) / 12f;
                var point = Vector2.Lerp(from, to, u);
                var lift = height + (2.5f - height * 0.4f) * u + 4f * MathF.Sin(MathF.PI * u);
                Plate(point, lift, 0.25f + 0.25f * u, 6, k, Color.FromArgb(170, 150, 205, 255), -0.3f);
            }
        }
    }

    private void AddWalkers(TownCrossing zebra)
    {
        foreach (var walker in zebra.Walkers)
        {
            var at = zebra.PlaceOf(walker);
            Billboard(at, 0f, 0.9f, 0.18f, TownMap.Hex(0x2b2b40));
            Billboard(at, 0.9f, 1.5f, 0.24f, TownMap.Hex(0x2a4d8f), 0.05f);
            Plate(at, 1.65f, 0.13f, 8, 0f, TownMap.Hex(0xe8c39e), 0.1f);
        }
    }

    // The bonnet in front, the pillars of the windscreen, the dashboard, the steering wheel, the speed, the indicators.
    private void DrawCabin(TownVehicle car, Color paint, int indicator, bool siren, bool hazard, float look)
    {
        var w = field.Width;
        var h = field.Height;
        var bottom = field.Bottom;
        var top = bottom - h * 0.2f;
        var ahead = car.Heading;
        var aside = TownMap.RightOf(ahead);

        // The windscreen's pillars stand at the edges of the picture while the driver looks ahead; a turned head sees
        // them slide away, and past them the side window, over the door, up to the next pillar.
        var edge = MathF.Atan(w / 2f / focal);
        var left = ScreenX(-edge, look);
        var right = ScreenX(edge, look);

        // The bonnet in perspective, from the nose to the foot of the windscreen, a lighter crease along its middle;
        // the dashboard starts where the windscreen does (within reason), so no road shows below the bonnet. It is
        // seen through the windscreen only.
        if (!car.Spec.CabOver && right > field.X && left < field.Right)
        {
            var nose = car.Position + ahead * (car.Spec.Length / 2f - 0.15f);
            var cowl = car.Position + ahead * 0.3f;
            Vector3[] bonnet =
            [
                ToCamera(nose - aside * 0.74f, 0.82f), ToCamera(nose + aside * 0.74f, 0.82f),
                ToCamera(cowl + aside * 0.88f, 1f), ToCamera(cowl - aside * 0.88f, 1f)
            ];
            if (Clip(bonnet) is { } whole)
            {
                top = Math.Clamp(whole.Max(point => point.Y), bottom - h * 0.3f, bottom - h * 0.16f);
                if (Between(whole, left, right, look) is { } hood)
                {
                    canvas.DrawPolygon(hood, Scale(paint, 0.9f), true);
                }
            }

            if (Clip([ToCamera(nose - aside * 0.06f, 0.84f), ToCamera(nose + aside * 0.06f, 0.84f), ToCamera(cowl + aside * 0.08f, 1.01f), ToCamera(cowl - aside * 0.08f, 1.01f)]) is { } line &&
                Between(line, left, right, look) is { } crease)
            {
                canvas.DrawPolygon(crease, Scale(paint, 1.12f), true);
            }
        }
        if (car.Spec.CabOver && right > field.X && left < field.Right)
        {
            // The bottom of the big windscreen, in the cab's paint.
            canvas.DrawBox(MathF.Max(field.X, left), top - h * 0.05f, MathF.Min(field.Right, right) - MathF.Max(field.X, left), h * 0.05f, true, Scale(paint, 0.75f));
        }

        if (look != 0f)
        {
            var sill = bottom - h * 0.11f;
            var door = Scale(Dashboard, 1.5f);
            foreach (var (from, to) in (ReadOnlySpan<(float, float)>)[(field.X, MathF.Min(left, field.Right)), (MathF.Max(right, field.X), field.Right)])
            {
                if (to > from)
                {
                    canvas.DrawBox(from, sill, to - from, bottom - sill, true, door);
                    canvas.DrawBox(from, sill, to - from, MathF.Max(1f, h * 0.012f), true, Pillar);
                }
            }

            // The pillars between the side windows, behind the driver's shoulders.
            foreach (var way in (ReadOnlySpan<float>)[-1f, 1f])
            {
                var x = ScreenX(way * 1.9f, look);
                if (x > field.X - w * 0.05f && x < field.Right + w * 0.05f)
                {
                    canvas.DrawPolygon([new PointF(x - w * 0.04f, field.Y), new PointF(x + w * 0.04f, field.Y), new PointF(x + w * 0.03f, sill), new PointF(x - w * 0.03f, sill)], Pillar);
                }
            }
        }

        if (left > field.X - w * 0.05f && left < field.Right)
        {
            canvas.DrawPolygon([new PointF(left, field.Y), new PointF(left + w * 0.05f, field.Y), new PointF(left + w * 0.015f, top), new PointF(left, top)], Pillar);
        }

        if (right < field.Right + w * 0.05f && right > field.X)
        {
            canvas.DrawPolygon([new PointF(right - w * 0.05f, field.Y), new PointF(right, field.Y), new PointF(right, top), new PointF(right - w * 0.015f, top)], Pillar);
        }

        canvas.DrawBox(field.X, field.Y, w, MathF.Max(2f, h * 0.025f), true, Pillar);
        dashboardTop = top;
        if (right <= field.X || left >= field.Right)
        {
            // The head turned so far that the dashboard is out of sight.
            return;
        }

        var span = right - left;
        canvas.DrawPolygon([new PointF(left, top), new PointF(left + span * 0.3f, top - h * 0.03f), new PointF(left + span * 0.7f, top - h * 0.03f),
            new PointF(right, top), new PointF(right, bottom), new PointF(left, bottom)], Dashboard);

        // The steering wheel, turned as the wheels are.
        var shift = left - field.X;
        var hub = new PointF(field.X + shift + w * 0.3f, bottom + h * 0.02f);
        var radius = h * 0.17f;
        var thickness = MathF.Max(1f, h * 0.022f);
        var rim = TownMap.Hex(0x0c0c0d);
        const int segments = 28;
        for (var k = 0; k < segments; k++)
        {
            var a = MathF.PI + k * MathF.PI / segments;
            var b = MathF.PI + (k + 1) * MathF.PI / segments;
            canvas.DrawSegment(hub.X + MathF.Cos(a) * radius, hub.Y + MathF.Sin(a) * radius, hub.X + MathF.Cos(b) * radius, hub.Y + MathF.Sin(b) * radius, rim, thickness);
        }

        var turn = car.Steer * 1.6f;
        foreach (var spoke in (ReadOnlySpan<float>)[MathF.PI, 0f, -MathF.PI / 2f])
        {
            var angle = spoke + turn;
            canvas.DrawSegment(hub.X, hub.Y, hub.X + MathF.Cos(angle) * radius, hub.Y + MathF.Sin(angle) * radius, rim, thickness * 0.8f);
        }

        // The speedometer: a dial with its needle, and the indicator arrows over it.
        var dial = new PointF(field.X + shift + w * 0.62f, bottom - h * 0.08f);
        var size = h * 0.065f;
        canvas.DrawDisc(dial.X, dial.Y, size, true, TownMap.Hex(0x2c3036));
        var kmh = MathF.Abs(car.Speed) * 3.6f;
        var needle = MathF.PI * (0.75f + 1.5f * MathF.Min(1f, kmh / 200f));
        canvas.DrawSegment(dial.X, dial.Y, dial.X + MathF.Cos(needle) * size * 0.9f, dial.Y + MathF.Sin(needle) * size * 0.9f, TownMap.Hex(0xff6a2a), MathF.Max(1f, size * 0.08f));
        if (siren)
        {
            var on = time * 4f % 1f < 0.5f;
            canvas.DrawDisc(dial.X + size * 3.4f, dial.Y, size * 0.35f, true, on ? TownMap.Hex(0x4aa3ff) : TownMap.Hex(0x1b3f73));
            canvas.DrawDisc(dial.X + size * 4.3f, dial.Y, size * 0.35f, true, on ? TownMap.Hex(0x5a1b1b) : TownMap.Hex(0xff4a4a));
        }

        // The indicators' tell-tales on both sides of the dial: dark when off, blinking green when on (both with the
        // hazard lights, and the red triangle of their switch above the dial).
        var blink = time * 1.6f % 1f < 0.5f;
        if (hazard)
        {
            var y = dial.Y - size * 1.55f;
            canvas.DrawPolygon([new PointF(dial.X, y - size * 0.45f), new PointF(dial.X + size * 0.5f, y + size * 0.4f), new PointF(dial.X - size * 0.5f, y + size * 0.4f)],
                blink ? TownMap.Hex(0xff3b30) : TownMap.Hex(0x7a1d18));
        }

        foreach (var way in (ReadOnlySpan<int>)[-1, 1])
        {
            var x = dial.X + way * size * 1.8f;
            var tip = way * size * 0.5f;
            var lit = (indicator == way || hazard) && blink;
            canvas.DrawPolygon([new PointF(x + tip, dial.Y), new PointF(x - tip, dial.Y - size * 0.4f), new PointF(x - tip, dial.Y + size * 0.4f)],
                lit ? TownMap.Hex(0x37d65a) : TownMap.Hex(0x1f3326));
        }
    }

    // The part of a polygon of the picture between two columns (all of it while the driver looks ahead), or null.
    private static PointF[]? Between(PointF[] polygon, float from, float to, float look)
    {
        if (look == 0f)
        {
            return polygon;
        }

        var points = new List<PointF>(polygon);
        foreach (var (limit, keepLeft) in (ReadOnlySpan<(float, bool)>)[(from, false), (to, true)])
        {
            var kept = new List<PointF>(points.Count + 2);
            for (var k = 0; k < points.Count; k++)
            {
                var a = points[k];
                var b = points[(k + 1) % points.Count];
                var aIn = keepLeft ? a.X <= limit : a.X >= limit;
                var bIn = keepLeft ? b.X <= limit : b.X >= limit;
                if (aIn)
                {
                    kept.Add(a);
                }

                if (aIn != bIn)
                {
                    var t = (limit - a.X) / (b.X - a.X);
                    kept.Add(new PointF(limit, a.Y + (b.Y - a.Y) * t));
                }
            }

            points = kept;
        }

        return points.Count >= 3 ? [.. points] : null;
    }

    // The column of the picture a way (radians from the car's heading, + to the right) is seen in, with the head
    // turned so: far beyond the edges for a way beside or behind the eyes.
    private float ScreenX(float way, float look)
    {
        var turn = way - look;
        return MathF.Abs(turn) >= 1.45f
            ? field.X + field.Width / 2f + MathF.Sign(turn) * field.Width * 10f
            : field.X + field.Width / 2f + MathF.Tan(turn) * focal;
    }

    private static Color Scale(Color colour, float amount) => Color.FromArgb(colour.A,
        Math.Clamp((int)(colour.R * amount), 0, 255), Math.Clamp((int)(colour.G * amount), 0, 255), Math.Clamp((int)(colour.B * amount), 0, 255));
}

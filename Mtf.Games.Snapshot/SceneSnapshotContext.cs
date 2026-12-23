using Mtf.Games.General.Arcade;
using Mtf.Games.Interfaces;
using Mtf.Games.Town;
using System.Numerics;

namespace Mtf.Games.Snapshot;

/// <summary>
/// A host that shows the town itself (<see cref="ISceneContext"/>), as plainly as it can be shown: from above, the
/// ground by its triangles, the buildings as their roofs, the vehicles as boxes with their lamps, the signs and the
/// lights as dots that look the way they face. It paints nothing but what the game told it in the scenery and in the
/// moment, so its picture shows what a host of three dimensions would have to work with; the game draws its status
/// lines and its small map over it as in any host.
/// </summary>
internal sealed class SceneSnapshotContext(Form form) : QuietWinFormsContext(form), ISceneContext
{
    private static readonly Color Grass = Color.FromArgb(0x6d, 0x9a, 0x4a);
    private readonly List<string> moments = [];
    private TownScenery? town;
    private string? sceneryJson;
    private Vector2 middle;
    private float scale = 1f;
    private float cosine = 1f;
    private float sine;

    /// <summary>Keeps the scenery and every moment as JSON (<see cref="TownSceneJson"/>) for <see cref="Recording"/>.</summary>
    public bool Record { get; init; }

    /// <summary>The run as the web page of a host takes it: <c>{"scenery":{...},"moments":[{...},...]}</c>.</summary>
    public string Recording => $"{{\"scenery\":{sceneryJson ?? "null"},\"moments\":[{string.Join(',', moments)}]}}";

    public void ShowScenery(TownScenery scenery)
    {
        town = scenery;
        if (Record)
        {
            sceneryJson = TownSceneJson.Write(scenery);
        }
    }

    public void ShowMoment(TownMoment moment)
    {
        ArgumentNullException.ThrowIfNull(moment);
        if (Record)
        {
            moments.Add(TownSceneJson.Write(moment));
        }

        if (town is not { } scenery)
        {
            return;
        }

        // The camera: over the driven vehicle, the north up or (heading up and from the driver's seat) its heading up.
        var driven = moment.Vehicles.First(vehicle => vehicle.Driven);
        var turn = moment.View is TownCamera.HeadingUp or TownCamera.Inside ? TownView.HeadingUp(driven.Heading) : 0f;
        middle = driven.Position;
        scale = ScreenHeight / (moment.View == TownCamera.Overview ? 200f : 72f);
        cosine = MathF.Cos(turn);
        sine = MathF.Sin(turn);
        this.DrawBox(0f, 0f, ScreenWidth, ScreenHeight, true, Grass);
        foreach (var surface in scenery.Ground)
        {
            var colour = surface.Kind switch
            {
                TownSurfaceKind.Pavement => Color.FromArgb(0xb9, 0xb5, 0xab),
                TownSurfaceKind.Kerb => Color.FromArgb(0x8f, 0x8b, 0x84),
                TownSurfaceKind.Road => Color.FromArgb(0x4b, 0x4e, 0x53),
                TownSurfaceKind.Median => Color.FromArgb(0x7d, 0x8a, 0x6a),
                TownSurfaceKind.Marking => Color.FromArgb(0xf2, 0xf2, 0xee),
                _ => Color.FromArgb(0x5f, 0x8f, 0x3d)
            };
            for (var k = 0; k + 2 < surface.Triangles.Count; k += 3)
            {
                Fill(colour, surface.Points[surface.Triangles[k]], surface.Points[surface.Triangles[k + 1]], surface.Points[surface.Triangles[k + 2]]);
            }
        }

        foreach (var beacon in moment.Beacons)
        {
            Disc(beacon.Point, 6f, Color.FromArgb(90, beacon.Colour));
        }

        foreach (var rail in scenery.Rails)
        {
            for (var k = 1; k < rail.Count; k++)
            {
                Line(rail[k - 1], rail[k], 0.3f, Color.FromArgb(0xc9, 0xcc, 0xd1));
            }
        }

        foreach (var shelter in scenery.Shelters)
        {
            Box(shelter.Position, shelter.Heading, shelter.Length, shelter.Depth, Color.FromArgb(0x3d, 0x4f, 0x5c));
        }

        var burning = moment.Fires.ToDictionary(fire => fire.Building, fire => fire.Flame);
        for (var k = 0; k < scenery.Buildings.Count; k++)
        {
            var building = scenery.Buildings[k];
            var corners = building.Corners();
            Fill(Shade(building.Wall, 0.7f), [.. building.Corners(0.4f)]);
            Fill(building.Roof, corners);
            if (!building.FlatRoof)
            {
                // The ridge of a pitched roof along the longer side.
                var along = building.Width >= building.Depth ? building.Facing : TownMap.RightOf(building.Facing);
                var reach = MathF.Abs(building.Width - building.Depth) / 2f;
                Line(building.Middle - along * reach, building.Middle + along * reach, 0.25f, Shade(building.Roof, 1.3f));
            }

            if (burning.TryGetValue(k, out var flame))
            {
                Disc(building.Middle, 2f + flame / 25f, Color.FromArgb(200, 255, 120, 30));
            }
        }

        foreach (var place in scenery.Places.Where(place => place.Building >= 0))
        {
            Disc(place.Position, 1.6f, Color.White);
        }

        foreach (var tree in scenery.Trees)
        {
            Disc(tree, TownScenery.TreeCrown, Color.FromArgb(0x3f, 0x7a, 0x35));
        }

        foreach (var sign in scenery.Signs)
        {
            var colour = sign.Kind switch
            {
                TownSignKind.PriorityRoad => Color.FromArgb(0xf2, 0xc2, 0x30),
                TownSignKind.DeadEnd or TownSignKind.OneWay or TownSignKind.BusStop => Color.FromArgb(0x1f, 0x5f, 0xb0),
                TownSignKind.TownBegins or TownSignKind.TownEnds => Color.White,
                _ => Color.FromArgb(0xc6, 0x28, 0x28)
            };
            Faced(sign.Position, sign.Facing, sign.Height < TownScenery.SignHeight ? 0.45f : 0.75f, colour);
        }

        for (var k = 0; k < scenery.Signals.Count; k++)
        {
            var colour = moment.Lights[k] switch
            {
                TownLight.Green => Color.FromArgb(0x37, 0xd6, 0x5a),
                TownLight.Amber => Color.FromArgb(0xff, 0xb0, 0x20),
                _ => Color.FromArgb(0xff, 0x3b, 0x30)
            };
            Faced(scenery.Signals[k].Position, scenery.Signals[k].Facing, 0.8f, Color.FromArgb(0x22, 0x22, 0x22));
            Disc(scenery.Signals[k].Position, 0.5f, colour);
        }

        foreach (var ladder in moment.Ladders)
        {
            Line(ladder.Foot, ladder.Top, 0.9f, Color.FromArgb(0xd9, 0xd9, 0xd9));
        }

        foreach (var jet in moment.Jets)
        {
            Line(jet.From, jet.To, 0.6f, Color.FromArgb(200, 120, 190, 255));
        }

        foreach (var vehicle in moment.Vehicles)
        {
            Vehicle(vehicle, moment);
        }

        foreach (var figure in moment.Figures)
        {
            Disc(figure.Point, figure.Lying ? 0.8f : 0.45f, figure.Clothes);
            if (figure.Walking)
            {
                Line(figure.Point, figure.Point + figure.Heading * 0.9f, 0.2f, Color.White);
            }
        }
    }

    // A vehicle as a box in its paint: its windscreen toward its front, its lamps at its corners as the moment tells
    // them, a white edge round the one the player drives.
    private void Vehicle(TownMomentVehicle vehicle, TownMoment moment)
    {
        var heading = vehicle.Heading;
        var side = TownMap.RightOf(heading);
        var half = vehicle.Length / 2f;
        if (vehicle.Driven)
        {
            Box(vehicle.Position, heading, vehicle.Length + 0.5f, vehicle.Width + 0.5f, Color.White);
        }

        Box(vehicle.Position, heading, vehicle.Length, vehicle.Width, vehicle.Paint);
        var cab = vehicle.Kind is TownVehicleKind.Bus or TownVehicleKind.Lorry or TownVehicleKind.FireEngine or TownVehicleKind.Ambulance ? half - 0.8f : half * 0.35f;
        Box(vehicle.Position + heading * cab, heading, 0.7f, vehicle.Width - 0.3f, Color.FromArgb(0x22, 0x30, 0x3d));
        foreach (var way in (ReadOnlySpan<float>)[-1f, 1f])
        {
            var across = side * (way * (vehicle.Width / 2f - 0.3f));
            Disc(vehicle.Position - heading * half + across, 0.25f, vehicle.Braking ? Color.FromArgb(0xff, 0x4a, 0x3a) : Color.FromArgb(0x8a, 0x1a, 0x16));
            if (vehicle.Flash)
            {
                Disc(vehicle.Position + heading * half + across, 0.45f, Color.White);
            }

            if (moment.IndicatorsLit && (vehicle.Hazard || vehicle.Indicator == (int)way))
            {
                Disc(vehicle.Position + heading * half + across, 0.3f, Color.FromArgb(0xff, 0xa0, 0x20));
                Disc(vehicle.Position - heading * half + across, 0.3f, Color.FromArgb(0xff, 0xa0, 0x20));
            }
        }

        if (vehicle.Siren)
        {
            Disc(vehicle.Position, 0.5f, moment.BlueLit ? Color.FromArgb(0x4a, 0xa3, 0xff) : Color.FromArgb(0x1b, 0x3f, 0x73));
        }
    }

    private PointF ToScreen(Vector2 point)
    {
        var x = (point.X - middle.X) * scale;
        var y = (point.Y - middle.Y) * scale;
        return new PointF(ScreenWidth / 2f + x * cosine - y * sine, ScreenHeight / 2f + x * sine + y * cosine);
    }

    // A polygon of the town, left out when it is off the screen.
    private void Fill(Color colour, params ReadOnlySpan<Vector2> corners)
    {
        var points = new PointF[corners.Length];
        float left = float.MaxValue, top = float.MaxValue, right = float.MinValue, bottom = float.MinValue;
        for (var k = 0; k < corners.Length; k++)
        {
            points[k] = ToScreen(corners[k]);
            left = MathF.Min(left, points[k].X);
            top = MathF.Min(top, points[k].Y);
            right = MathF.Max(right, points[k].X);
            bottom = MathF.Max(bottom, points[k].Y);
        }

        if (right >= 0f && bottom >= 0f && left <= ScreenWidth && top <= ScreenHeight)
        {
            this.DrawPolygon(points, colour);
        }
    }

    private void Box(Vector2 at, Vector2 heading, float length, float width, Color colour)
    {
        var along = heading * (length / 2f);
        var across = TownMap.RightOf(heading) * (width / 2f);
        Fill(colour, at + along - across, at + along + across, at - along + across, at - along - across);
    }

    private void Line(Vector2 a, Vector2 b, float width, Color colour)
    {
        if (Vector2.DistanceSquared(a, b) > 1e-6f)
        {
            var side = TownMap.RightOf(Vector2.Normalize(b - a)) * (width / 2f);
            Fill(colour, a - side, b - side, b + side, a + side);
        }
    }

    private void Disc(Vector2 at, float radius, Color colour)
    {
        var corners = new Vector2[14];
        for (var k = 0; k < corners.Length; k++)
        {
            var angle = k * MathF.Tau / corners.Length;
            corners[k] = at + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * radius;
        }

        Fill(colour, corners);
    }

    // A sign or a light: a dot on its pole, and a short stroke the way its face looks.
    private void Faced(Vector2 at, Vector2 facing, float radius, Color colour)
    {
        Line(at, at + facing * (radius + 0.9f), 0.25f, Color.Black);
        Disc(at, radius, colour);
    }

    private static Color Shade(Color colour, float amount) => Color.FromArgb(colour.A,
        Math.Clamp((int)(colour.R * amount), 0, 255), Math.Clamp((int)(colour.G * amount), 0, 255), Math.Clamp((int)(colour.B * amount), 0, 255));
}

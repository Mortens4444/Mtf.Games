using System.Drawing;
using System.Numerics;

namespace Mtf.Games.Town;

/// <summary>
/// The cars of the driver's seat view as low polygon bodies instead of boxes: along the car a top line from the nose
/// over the bonnet, the sloping windscreen, the roof, the rear window and the boot down to the tail, the cabin
/// narrower than the body; its sides with their windows, the nose with its head lamps, the tail with its rear lamps,
/// octagonal wheels at the sides. Only the faces turned toward the driver are drawn.
/// </summary>
public sealed partial class TownCockpitView
{
    private const float Clearance = 0.28f;

    // The top line of a body from the nose to the tail: places along the car as parts of its half length (+ ahead) and
    // their heights; the windscreen runs from the second point to the third, the rear window from the fourth to the
    // fifth. The cabin is this much narrower than the body at the roof.
    private readonly record struct Profile(Vector2[] Top, float Tumblehome);

    private static readonly Profile Saloon = new([new(1f, 0.72f), new(0.4f, 0.88f), new(0.08f, 1.42f), new(-0.4f, 1.44f), new(-0.62f, 0.95f), new(-1f, 0.9f)], 0.22f);
    private static readonly Profile Hatch = new([new(1f, 0.72f), new(0.32f, 0.88f), new(0.02f, 1.45f), new(-0.62f, 1.43f), new(-0.92f, 1f), new(-1f, 0.95f)], 0.22f);
    private static readonly Profile Estate = new([new(1f, 0.72f), new(0.38f, 0.88f), new(0.08f, 1.45f), new(-0.78f, 1.45f), new(-0.94f, 1.05f), new(-1f, 1f)], 0.2f);
    private static readonly Profile SportUtility = new([new(1f, 0.9f), new(0.42f, 1.05f), new(0.12f, 1.7f), new(-0.8f, 1.72f), new(-0.95f, 1.25f), new(-1f, 1.15f)], 0.15f);
    private static readonly Profile PickupBody = new([new(1f, 0.95f), new(0.45f, 1.1f), new(0.2f, 1.75f), new(-0.2f, 1.77f), new(-0.3f, 1.15f), new(-1f, 1.15f)], 0.15f);
    private static readonly Profile Sports = new([new(1f, 0.62f), new(0.3f, 0.8f), new(0f, 1.25f), new(-0.35f, 1.27f), new(-0.7f, 0.88f), new(-1f, 0.85f)], 0.25f);
    private static readonly Profile VanBody = new([new(1f, 0.95f), new(0.82f, 1.1f), new(0.58f, 1.95f), new(-0.97f, 1.98f), new(-0.99f, 1.9f), new(-1f, 1.85f)], 0.08f);

    /// <summary>
    /// A car of the scene: its body by the model, its paint, a stripe along its sides (the police car's blue, the
    /// ambulance's red), its rear lamps bright while it brakes.
    /// </summary>
    private void AddCar(TownPose pose, float length, float width, TownCarModel model, Color paint, bool braking, Color? stripe = null, int indicator = 0, bool flash = false)
    {
        var profile = model switch
        {
            TownCarModel.Hatchback => Hatch,
            TownCarModel.Estate => Estate,
            TownCarModel.Van => VanBody,
            TownCarModel.Suv => SportUtility,
            TownCarModel.Pickup => PickupBody,
            TownCarModel.Coupe => Sports,
            _ => Saloon
        };
        var half = length / 2f;
        var side = width / 2f;
        var top = profile.Top;
        Vector3 Point(int k, float across) => new(top[k].X * half, across, top[k].Y);
        float Across(int k) => k is 2 or 3 ? side - profile.Tumblehome : side;

        // The middles of the faces the small things lie on: the nose, the tail, a side.
        var nose = new Vector2(half, 0f);
        var tail = new Vector2(-half, 0f);
        var flank = (top[0].X + top[1].X + top[4].X + top[5].X) * half / 6f;

        // The top line: the bonnet, the windscreen, the roof, the rear window, the boot.
        Color[] tops = [Scale(paint, 1.04f), Glass, Scale(paint, 1.1f), Glass, model == TownCarModel.Pickup ? TownMap.Hex(0x2e2e2e) : paint];
        for (var k = 0; k + 1 < top.Length; k++)
        {
            Solid(pose, [Point(k, -Across(k)), Point(k, Across(k)), Point(k + 1, Across(k + 1)), Point(k + 1, -Across(k + 1))], tops[k]);
        }

        foreach (var way in (ReadOnlySpan<float>)[-1f, 1f])
        {
            // The side below the windows, a stripe along it, and the windows of the cabin.
            Solid(pose, [new(half, way * side, Clearance), Point(0, way * side), Point(1, way * side), Point(4, way * side), Point(5, way * side), new(-half, way * side, Clearance)],
                Scale(paint, 0.82f));
            if (stripe is { } colour)
            {
                Solid(pose, [new(half * 0.98f, way * (side + 0.01f), 0.5f), new(half * 0.98f, way * (side + 0.01f), 0.68f), new(-half * 0.98f, way * (side + 0.01f), 0.68f), new(-half * 0.98f, way * (side + 0.01f), 0.5f)],
                    colour, 0.05f, new Vector2(flank, way * side));
            }

            Solid(pose, [Point(1, way * side), Point(2, way * Across(2)), Point(3, way * Across(3)), Point(4, way * side)], Scale(Glass, 1.2f));
        }

        // The nose with its lamps, the tail with its lamps.
        Solid(pose, [new(half, -side, Clearance), new(half, side, Clearance), Point(0, side), Point(0, -side)], Scale(paint, 0.75f));
        Solid(pose, [new(-half, -side, Clearance), new(-half, side, Clearance), Point(5, side), Point(5, -side)], Scale(paint, 0.75f));
        var lampTop = MathF.Min(top[0].Y, top[5].Y) - 0.08f;
        foreach (var way in (ReadOnlySpan<float>)[-1f, 1f])
        {
            Solid(pose, [new(half + 0.02f, way * (side - 0.12f), lampTop - 0.16f), new(half + 0.02f, way * (side - 0.5f), lampTop - 0.16f),
                new(half + 0.02f, way * (side - 0.5f), lampTop), new(half + 0.02f, way * (side - 0.12f), lampTop)], TownMap.Hex(0xfff6d2), 0.1f, nose);
            if (flash)
            {
                // The headlamps flashed: a blaze round each lamp.
                Solid(pose, [new(half + 0.05f, way * (side + 0.15f), lampTop - 0.45f), new(half + 0.05f, way * (side - 0.8f), lampTop - 0.45f),
                    new(half + 0.05f, way * (side - 0.8f), lampTop + 0.3f), new(half + 0.05f, way * (side + 0.15f), lampTop + 0.3f)], Color.White, 0.3f, nose);
            }
            Solid(pose, [new(-half - 0.02f, way * (side - 0.1f), lampTop - 0.2f), new(-half - 0.02f, way * (side - 0.45f), lampTop - 0.2f),
                new(-half - 0.02f, way * (side - 0.45f), lampTop), new(-half - 0.02f, way * (side - 0.1f), lampTop)],
                braking ? BrakeLight : PositionLight, 0.1f, tail);
        }

        Indicators(pose, half, side, lampTop, indicator, flank);

        if (model == TownCarModel.Taxi)
        {
            var roof = (top[2].X + top[3].X) / 2f * half;
            Solid(pose, [new(roof + 0.18f, -0.4f, top[2].Y + 0.25f), new(roof + 0.18f, 0.4f, top[2].Y + 0.25f), new(roof + 0.18f, 0.4f, top[2].Y), new(roof + 0.18f, -0.4f, top[2].Y)], TownMap.Hex(0xfff2a0), 0.1f);
            Solid(pose, [new(roof - 0.18f, -0.4f, top[2].Y + 0.25f), new(roof - 0.18f, 0.4f, top[2].Y + 0.25f), new(roof - 0.18f, 0.4f, top[2].Y), new(roof - 0.18f, -0.4f, top[2].Y)], TownMap.Hex(0xfff2a0), 0.1f);
        }

        Wheels(pose, length, width, 0.32f, flank);
    }

    private static readonly Color PositionLight = TownMap.Hex(0xd0231d);
    private static readonly Color BrakeLight = TownMap.Hex(0xff4a3a);
    private static readonly Color IndicatorLight = TownMap.Hex(0xffa020);

    // The indicator lamps of one side at the four corners, blinking (the side of the body has its middle so far along).
    private void Indicators(TownPose pose, float half, float side, float height, int indicator, float flank = 0f)
    {
        if (indicator == 0 || time * 1.6f % 1f >= 0.5f)
        {
            return;
        }

        var across = indicator * (side + 0.03f);
        foreach (var along in (ReadOnlySpan<float>)[half - 0.2f, -half + 0.2f])
        {
            Solid(pose, [new(along + 0.18f, across, height - 0.12f), new(along - 0.18f, across, height - 0.12f), new(along - 0.18f, across, height + 0.02f), new(along + 0.18f, across, height + 0.02f)], IndicatorLight, 0.15f,
                new Vector2(flank, indicator * side));
        }

        foreach (var end in (ReadOnlySpan<float>)[half + 0.03f, -half - 0.03f])
        {
            var inner = indicator * (side - 0.08f);
            Solid(pose, [new(end, inner, height - 0.12f), new(end, inner + indicator * 0.2f, height - 0.12f), new(end, inner + indicator * 0.2f, height + 0.02f), new(end, inner, height + 0.02f)], IndicatorLight, 0.2f,
                new Vector2(MathF.Sign(end) * half, 0f));
        }
    }

    /// <summary>A city bus: its blue body, the band of its windows, its white roof, its lamps and wheels.</summary>
    private void AddBus(TownPose pose, float length, float width, Color paint, bool braking, int indicator = 0)
    {
        Box(pose, length, width, 0.35f, 1.2f, paint);
        Box(pose, length - 0.1f, width - 0.04f, 1.2f, 2.5f, Glass);
        Box(pose, length, width, 2.5f, 2.9f, TownMap.Hex(0xeef0f2));
        var half = length / 2f;
        var side = width / 2f;
        foreach (var way in (ReadOnlySpan<float>)[-1f, 1f])
        {
            Solid(pose, [new(-half - 0.02f, way * (side - 0.1f), 0.6f), new(-half - 0.02f, way * (side - 0.45f), 0.6f), new(-half - 0.02f, way * (side - 0.45f), 0.85f), new(-half - 0.02f, way * (side - 0.1f), 0.85f)],
                braking ? BrakeLight : PositionLight, 0.1f, new Vector2(-half, 0f));
            Solid(pose, [new(half + 0.02f, way * (side - 0.15f), 0.55f), new(half + 0.02f, way * (side - 0.55f), 0.55f), new(half + 0.02f, way * (side - 0.55f), 0.75f), new(half + 0.02f, way * (side - 0.15f), 0.75f)],
                TownMap.Hex(0xfff6d2), 0.1f, new Vector2(half, 0f));
        }

        Indicators(pose, half, side, 0.85f, indicator);
        Wheels(pose, length, width, 0.48f);
    }

    // Four wheels, octagons at the sides of the body (its middle so far along), their hubs lighter.
    private void Wheels(TownPose pose, float length, float width, float radius, float flank = 0f)
    {
        var half = length / 2f;
        var side = width / 2f + 0.02f;
        foreach (var along in (ReadOnlySpan<float>)[half - 0.75f - radius * 0.5f, -half + 0.8f + radius * 0.5f])
        {
            foreach (var way in (ReadOnlySpan<float>)[-1f, 1f])
            {
                Solid(pose, Octagon(along, way * side, radius, radius), TownMap.Hex(0x1a1a1a), 0.3f, new Vector2(flank, way * (side - 0.02f)));
                Solid(pose, Octagon(along, way * (side + 0.01f), radius, radius * 0.45f), TownMap.Hex(0x8a8f96), 0.35f, new Vector2(flank, way * (side - 0.02f)));
            }
        }
    }

    private static Vector3[] Octagon(float along, float across, float height, float radius)
    {
        var points = new Vector3[8];
        for (var k = 0; k < 8; k++)
        {
            var angle = k * MathF.PI / 4f + MathF.PI / 8f;
            points[k] = new Vector3(along + MathF.Cos(angle) * radius, across, height + MathF.Sin(angle) * radius);
        }

        return points;
    }

    // A face of a body given in its own frame (along, across, height): turned into the town, drawn only when it faces
    // the driver (its outward side: away from the middle of the body). A small face lying on a bigger one is sorted
    // with that one: by its middle (along, across), given as the anchor.
    private void Solid(TownPose pose, Vector3[] local, Color colour, float bias = 0f, Vector2? on = null)
    {
        var right = TownMap.RightOf(pose.Heading);
        var corners = new (Vector2 Point, float Height)[local.Length];
        var world = new Vector3[local.Length];
        var centroid = Vector3.Zero;
        for (var k = 0; k < local.Length; k++)
        {
            var point = pose.Position + pose.Heading * local[k].X + right * local[k].Y;
            corners[k] = (point, local[k].Z);
            world[k] = new Vector3(point.X, local[k].Z, point.Y);
            centroid += world[k];
        }

        centroid /= local.Length;

        // Newell's normal of the polygon, turned outward from the middle of the body.
        var normal = Vector3.Zero;
        for (var k = 0; k < world.Length; k++)
        {
            var a = world[k];
            var b = world[(k + 1) % world.Length];
            normal += new Vector3((a.Y - b.Y) * (a.Z + b.Z), (a.Z - b.Z) * (a.X + b.X), (a.X - b.X) * (a.Y + b.Y));
        }

        var middle = new Vector3(pose.Position.X, 0.8f, pose.Position.Y);
        if (Vector3.Dot(normal, centroid - middle) < 0f)
        {
            normal = -normal;
        }

        var viewer = new Vector3(eye.X, eyeHeight, eye.Y);
        if (Vector3.Dot(normal, viewer - centroid) <= 0f)
        {
            return;
        }

        Face(corners, colour, bias, on is { } anchor ? pose.Position + pose.Heading * anchor.X + right * anchor.Y : null);
    }
}

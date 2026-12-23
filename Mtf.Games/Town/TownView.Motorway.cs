using System.Drawing;
using System.Numerics;

namespace Mtf.Games.Town;

/// <summary>
/// The motorway from above: its carriageways with their lanes, edge lines and hard shoulders, the median with its
/// guard rail, the outer rails, the deceleration and acceleration lanes, the ramps; its traffic of cars and lorries.
/// </summary>
public sealed partial class TownView
{
    private static readonly Color MedianColour = TownMap.Hex(0x7d8a6a);
    private static readonly Color Rail = TownMap.Hex(0xc9ccd1);
    private const float MotorwayStep = 10f;

    private void DrawMotorway(TownMotorway motorway)
    {
        var width = TownMotorway.Edge + TownMotorway.Shoulder;
        for (var s = 0f; s < motorway.Total; s += MotorwayStep)
        {
            var middle = motorway.PointAt(s + MotorwayStep / 2f, 0f).Position;
            if (!Visible(middle, width + MotorwayStep + 4f))
            {
                continue;
            }

            var next = s + MotorwayStep + 0.3f;
            Vector2 At(float along, float across) => motorway.PointAt(along, across).Position;
            Polygon([At(s, -width), At(next, -width), At(next, width), At(s, width)], Asphalt);
            if (motorway.HasExtraLane(s + MotorwayStep / 2f))
            {
                var extra = TownMotorway.ExtraLane + TownMotorway.LaneWidth / 2f;
                Polygon([At(s, width - 0.5f), At(next, width - 0.5f), At(next, extra), At(s, extra)], Asphalt);
            }

            Polygon([At(s, -TownMotorway.Median + 0.4f), At(next, -TownMotorway.Median + 0.4f), At(next, TownMotorway.Median - 0.4f), At(s, TownMotorway.Median - 0.4f)], MedianColour);
            WorldLine(At(s, 0f), At(next, 0f), Rail, 0.25f);
            var extraHere = motorway.HasExtraLane(s + MotorwayStep / 2f);
            var railOpen = motorway.RailOpen(s + MotorwayStep / 2f);
            foreach (var way in (ReadOnlySpan<float>)[-1f, 1f])
            {
                WorldLine(At(s, way * (TownMotorway.Median + 0.15f)), At(next - 0.3f, way * (TownMotorway.Median + 0.15f)), Marking, 0.15f);
                if (way > 0f && extraHere)
                {
                    // The thick short dashes beside the acceleration or the deceleration lane, its own edge line beyond it.
                    for (var dash = MathF.Ceiling(s / TownMotorway.ExtraDashes) * TownMotorway.ExtraDashes; dash < s + MotorwayStep; dash += TownMotorway.ExtraDashes)
                    {
                        WorldLine(At(dash, TownMotorway.Edge), At(dash + TownMotorway.ExtraDashes / 2f, TownMotorway.Edge), Marking, 0.3f);
                    }

                    WorldLine(At(s, TownMotorway.ExtraEdge), At(next - 0.3f, TownMotorway.ExtraEdge), Marking, 0.15f);
                }
                else
                {
                    WorldLine(At(s, way * TownMotorway.Edge), At(next - 0.3f, way * TownMotorway.Edge), Marking, 0.15f);
                }

                if (way < 0f || !railOpen)
                {
                    WorldLine(At(s, way * TownMotorway.Outer), At(next - 0.3f, way * TownMotorway.Outer), Rail, 0.25f);
                }

                // The dashed line between the lanes: 6 m of paint, 9 m of gap.
                var line = way * (TownMotorway.Median + TownMotorway.LaneWidth);
                for (var dash = MathF.Ceiling(s / 15f) * 15f; dash < s + MotorwayStep; dash += 15f)
                {
                    WorldLine(At(dash, line), At(dash + 6f, line), Marking, 0.15f);
                }
            }
        }

        foreach (var ramp in (ReadOnlySpan<IReadOnlyList<Vector2>>)[motorway.ExitRamp, motorway.EntryRamp])
        {
            for (var k = 1; k < ramp.Count; k++)
            {
                if (!Visible(ramp[k], 8f))
                {
                    continue;
                }

                var direction = Vector2.Normalize(ramp[k] - ramp[k - 1]);
                var side = TownMap.RightOf(direction);
                var next = ramp[k] + direction * 0.3f;
                Polygon([ramp[k - 1] - side * 2.6f, next - side * 2.6f, next + side * 2.6f, ramp[k - 1] + side * 2.6f], Asphalt);
                WorldLine(ramp[k - 1] - side * 2.3f, next - side * 2.3f, Marking, 0.15f);
                WorldLine(ramp[k - 1] + side * 2.3f, next + side * 2.3f, Marking, 0.15f);
            }
        }
    }

    /// <summary>The cars and the lorries of the motorway.</summary>
    public void DrawMotorwayTraffic(TownMotorwayTraffic traffic, float time)
    {
        ArgumentNullException.ThrowIfNull(traffic);
        foreach (var car in traffic.Cars)
        {
            var pose = traffic.PoseOf(car);
            if (!Visible(pose.Position, car.Length))
            {
                continue;
            }

            if (car.Lorry)
            {
                DrawLorry(new Frame(pose, car.Length / 2f, car.Width / 2f), car.Braking);
            }
            else
            {
                DrawVehicle(pose, car.Length, car.Width, new TownVehicleLook(TownVehicleKind.Car, car.Paint)
                {
                    Model = car.Model,
                    Braking = car.Braking,
                    Indicator = car.From is { } from ? (car.Lane > from ? -1 : 1) : 0
                }, time);
            }
        }
    }

    // A lorry from above: its cab in front, its long trailer with its tarpaulin.
    private void DrawLorry(Frame lorry, bool braking)
    {
        var half = lorry.Half;
        var side = lorry.Side;
        var shadow = new Frame(new TownPose(lorry.Pose.Position + new Vector2(0.4f, 0.5f), lorry.Heading), half, side);
        Polygon(shadow.Rounded(0.3f, 0.2f), Color.FromArgb(50, 0, 0, 0), true);
        DrawTyres(lorry, 0f, 0.8f, true);
        var cab = half - 2.4f;
        Polygon([lorry.At(half, -side + 0.1f), lorry.At(half, side - 0.1f), lorry.At(cab, side), lorry.At(cab, -side)], TownMap.Hex(0x1f5fb0), true);
        Polygon([lorry.At(half - 0.1f, -side + 0.3f), lorry.At(half - 0.1f, side - 0.3f), lorry.At(half - 0.45f, side - 0.2f), lorry.At(half - 0.45f, -side + 0.2f)], TownMap.Hex(0x22303d), true);
        Polygon([lorry.At(cab - 0.4f, -side), lorry.At(cab - 0.4f, side), lorry.At(-half, side), lorry.At(-half, -side)], Shade(TownMap.Hex(0xe6e6e6), 0.8f), true);
        Polygon([lorry.At(cab - 0.5f, -side + 0.15f), lorry.At(cab - 0.5f, side - 0.15f), lorry.At(-half + 0.1f, side - 0.15f), lorry.At(-half + 0.1f, -side + 0.15f)], TownMap.Hex(0xe6e6e6), true);
        for (var rib = cab - 1.5f; rib > -half + 0.5f; rib -= 1.5f)
        {
            WorldLine(lorry.At(rib, -side + 0.2f), lorry.At(rib, side - 0.2f), TownMap.Hex(0xc9c9c9), 0.08f);
        }

        var rear = braking ? BrakeLamp : RearLamp;
        Polygon([lorry.At(-half + 0.2f, -side), lorry.At(-half + 0.2f, -side + 0.4f), lorry.At(-half, -side + 0.4f), lorry.At(-half, -side)], rear, true);
        Polygon([lorry.At(-half + 0.2f, side - 0.4f), lorry.At(-half + 0.2f, side), lorry.At(-half, side), lorry.At(-half, side - 0.4f)], rear, true);
    }
}

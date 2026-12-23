using System.Drawing;
using System.Numerics;

namespace Mtf.Games.Town;

/// <summary>
/// The motorway from the driver's seat: its carriageways, the median and the lines on the ground, the guard rails
/// standing up, its cars and lorries.
/// </summary>
public sealed partial class TownCockpitView
{
    private const float MotorwayStep = 10f;

    private void GroundMotorway(TownMotorway motorway)
    {
        if (eye.X < townEdge)
        {
            return;
        }

        var (here, _) = motorway.FrameOf(eye);
        var width = TownMotorway.Edge + TownMotorway.Shoulder;
        var marking = TownMap.Hex(0xf2f2ee);
        for (var k = -16; k <= 16; k++)
        {
            var s = MathF.Floor(here / MotorwayStep) * MotorwayStep + k * MotorwayStep;
            var middle = motorway.PointAt(s, 0f).Position;
            if (DistanceOf(middle) > Far + 20f)
            {
                continue;
            }

            Vector2 At(float along, float across) => motorway.PointAt(along, across).Position;
            var next = s + MotorwayStep + 0.2f;
            var outer = motorway.HasExtraLane(s + MotorwayStep / 2f) ? TownMotorway.ExtraLane + TownMotorway.LaneWidth / 2f : width;
            Ground([At(s, -width), At(next, -width), At(next, outer), At(s, outer)], Asphalt);
            Ground([At(s, -TownMotorway.Median + 0.4f), At(next, -TownMotorway.Median + 0.4f), At(next, TownMotorway.Median - 0.4f), At(s, TownMotorway.Median - 0.4f)], TownMap.Hex(0x7d8a6a));
            if (DistanceOf(middle) > 90f)
            {
                continue;
            }

            var extraHere = motorway.HasExtraLane(s + MotorwayStep / 2f);
            foreach (var way in (ReadOnlySpan<float>)[-1f, 1f])
            {
                GroundLine(At(s, way * (TownMotorway.Median + 0.15f)), At(next, way * (TownMotorway.Median + 0.15f)), 0.15f, marking);
                if (way > 0f && extraHere)
                {
                    // Beside the acceleration and the deceleration lane: its thick short dashes, and its own edge line.
                    for (var dash = MathF.Ceiling(s / TownMotorway.ExtraDashes) * TownMotorway.ExtraDashes; dash < s + MotorwayStep; dash += TownMotorway.ExtraDashes)
                    {
                        GroundLine(At(dash, TownMotorway.Edge), At(dash + TownMotorway.ExtraDashes / 2f, TownMotorway.Edge), 0.3f, marking);
                    }

                    GroundLine(At(s, TownMotorway.ExtraEdge), At(next, TownMotorway.ExtraEdge), 0.15f, marking);
                }
                else
                {
                    GroundLine(At(s, way * TownMotorway.Edge), At(next, way * TownMotorway.Edge), 0.15f, marking);
                }

                var line = way * (TownMotorway.Median + TownMotorway.LaneWidth);
                for (var dash = MathF.Ceiling(s / 15f) * 15f; dash < s + MotorwayStep; dash += 15f)
                {
                    GroundLine(At(dash, line), At(dash + 6f, line), 0.15f, marking);
                }
            }
        }

        foreach (var ramp in (ReadOnlySpan<IReadOnlyList<Vector2>>)[motorway.ExitRamp, motorway.EntryRamp])
        {
            for (var k = 1; k < ramp.Count; k++)
            {
                if (DistanceOf(ramp[k]) > Far)
                {
                    continue;
                }

                var direction = Vector2.Normalize(ramp[k] - ramp[k - 1]);
                var side = TownMap.RightOf(direction);
                var next = ramp[k] + direction * 0.3f;
                Ground([ramp[k - 1] - side * 2.6f, next - side * 2.6f, next + side * 2.6f, ramp[k - 1] + side * 2.6f], Asphalt);
                if (DistanceOf(ramp[k]) < 90f)
                {
                    // Its edge lines on both sides.
                    GroundLine(ramp[k - 1] - side * 2.3f, ramp[k] - side * 2.3f, 0.15f, marking);
                    GroundLine(ramp[k - 1] + side * 2.3f, ramp[k] + side * 2.3f, 0.15f, marking);
                }
            }
        }
    }

    // The guard rails near the driver: the median's and the outer ones, a low silver wall on posts.
    private void AddRails(TownMotorway motorway)
    {
        if (eye.X < townEdge)
        {
            return;
        }

        var (here, _) = motorway.FrameOf(eye);
        var rail = TownMap.Hex(0xc9ccd1);
        for (var k = -6; k <= 12; k++)
        {
            var s = MathF.Floor(here / MotorwayStep) * MotorwayStep + k * MotorwayStep;
            if (DistanceOf(motorway.PointAt(s, 0f).Position) > 120f)
            {
                continue;
            }

            var next = s + MotorwayStep;
            var open = motorway.RailOpen(s + MotorwayStep / 2f);
            foreach (var across in (ReadOnlySpan<float>)[0f, -TownMotorway.Outer, TownMotorway.Outer])
            {
                if (across > 0f && open)
                {
                    continue;
                }

                var a = motorway.PointAt(s, across).Position;
                var b = motorway.PointAt(next, across).Position;
                Face([(a, 0.45f), (b, 0.45f), (b, 0.8f), (a, 0.8f)], rail);
                Face([(a, 0f), (a + (b - a) * 0.02f, 0f), (a + (b - a) * 0.02f, 0.75f), (a, 0.75f)], TownMap.Hex(0x6e7277), 0.05f);
            }
        }
    }

    private void AddMotorwayTraffic(TownMotorwayTraffic traffic)
    {
        foreach (var car in traffic.Cars)
        {
            var pose = traffic.PoseOf(car);
            if (DistanceOf(pose.Position) > 160f || Vector2.Dot(pose.Position - eye, forward) < -car.Length)
            {
                continue;
            }

            if (car.Lorry)
            {
                AddLorry(pose, car.Length, car.Width, car.Braking);
            }
            else
            {
                AddCar(pose, car.Length, car.Width, car.Model, car.Paint, car.Braking, null, car.From is { } from ? (car.Lane > from ? -1 : 1) : 0);
            }
        }
    }

    // A lorry: its blue cab in front, its tall white trailer, its lamps and wheels.
    private void AddLorry(TownPose pose, float length, float width, bool braking)
    {
        var cab = 2.4f;
        Box(new TownPose(pose.Position + pose.Heading * (length / 2f - cab / 2f), pose.Heading), cab, width, 0.6f, 3.1f, TownMap.Hex(0x1f5fb0));
        Box(new TownPose(pose.Position + pose.Heading * (length / 2f - 0.05f), pose.Heading), 0.1f, width - 0.3f, 1.8f, 2.8f, Glass);
        Box(new TownPose(pose.Position - pose.Heading * (cab / 2f + 0.2f), pose.Heading), length - cab - 0.4f, width, 1.1f, 4f, TownMap.Hex(0xe6e6e6));
        var half = length / 2f;
        var side = width / 2f;
        foreach (var way in (ReadOnlySpan<float>)[-1f, 1f])
        {
            Solid(pose, [new(-half - 0.02f, way * (side - 0.1f), 0.8f), new(-half - 0.02f, way * (side - 0.45f), 0.8f), new(-half - 0.02f, way * (side - 0.45f), 1.05f), new(-half - 0.02f, way * (side - 0.1f), 1.05f)],
                braking ? BrakeLight : PositionLight, 0.1f);
        }

        Wheels(pose, length, width, 0.5f);
    }
}

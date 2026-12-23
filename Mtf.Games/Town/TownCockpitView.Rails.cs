using System.Drawing;
using System.Numerics;

namespace Mtf.Games.Town;

/// <summary>
/// The rail lines from the driver's seat: the beds, the sleepers and the rails on the ground, the stop lines before
/// the crossings; the half barriers on their posts, the lamps of the level crossings; the trams and the trains.
/// </summary>
public sealed partial class TownCockpitView
{
    private const float RailStep = 10f;

    // The beds of the lines near the driver, and the sleepers of the railway, under the streets.
    private void GroundRails(TownMap town)
    {
        foreach (var line in town.RailLines)
        {
            var (here, _) = line.FrameOf(eye);
            var hw = line.HalfWidth;
            var bed = line.Kind == TownRailKind.Tram ? TownMap.Hex(0x77736b) : TownMap.Hex(0x8c8478);
            for (var k = -16; k <= 16; k++)
            {
                var along = MathF.Floor(here / RailStep) * RailStep + k * RailStep;
                if (along < -RailStep || along > line.Length || DistanceOf(line.PointAt(along + RailStep / 2f, 0f)) > Far + 10f)
                {
                    continue;
                }

                var from = MathF.Max(0f, along);
                var to = MathF.Min(line.Length, along + RailStep + 0.2f);
                Ground([line.PointAt(from, -hw), line.PointAt(to, -hw), line.PointAt(to, hw), line.PointAt(from, hw)], bed);
                if (line.Kind == TownRailKind.Train && DistanceOf(line.PointAt(along + RailStep / 2f, 0f)) < 40f)
                {
                    for (var sleeper = from; sleeper < to; sleeper += 1.2f)
                    {
                        GroundLine(line.PointAt(sleeper, -1.3f), line.PointAt(sleeper, 1.3f), 0.25f, TownMap.Hex(0x5e4b3a), 40f);
                    }
                }
            }
        }
    }

    // The rails near the driver, over the asphalt of the crossings; the stop lines before the crossings.
    private void GroundRailTops(TownMap town)
    {
        var steel = TownMap.Hex(0xc4c9cf);
        foreach (var line in town.RailLines)
        {
            var (here, _) = line.FrameOf(eye);
            for (var k = -7; k <= 7; k++)
            {
                var along = MathF.Floor(here / RailStep) * RailStep + k * RailStep;
                if (along < -RailStep || along > line.Length || DistanceOf(line.PointAt(along + RailStep / 2f, 0f)) > 70f)
                {
                    continue;
                }

                var from = MathF.Max(0f, along);
                var to = MathF.Min(line.Length, along + RailStep + 0.05f);
                foreach (var track in line.Tracks)
                {
                    foreach (var rail in (ReadOnlySpan<float>)[-TownRailLine.Gauge / 2f, TownRailLine.Gauge / 2f])
                    {
                        GroundLine(line.PointAt(from, track + rail), line.PointAt(to, track + rail), 0.1f, steel, 70f);
                    }
                }
            }

            foreach (var crossing in line.Crossings)
            {
                if (DistanceOf(crossing.Point) > 90f)
                {
                    continue;
                }

                foreach (var (way, _, _, _) in crossing.Approaches())
                {
                    var at = crossing.Point - way * crossing.StopLine;
                    var right = TownMap.RightOf(way);
                    if (line.Kind == TownRailKind.Train)
                    {
                        GroundLine(at + right * 0.1f, at + right * (TownMap.Road / 2f - 0.2f), 0.4f, Marking);
                    }
                    else
                    {
                        for (var dash = 0.1f; dash < TownMap.Road / 2f - 0.3f; dash += 1f)
                        {
                            GroundLine(at + right * dash, at + right * (dash + 0.5f), 0.3f, Marking);
                        }
                    }
                }
            }
        }
    }

    // The trams and the trains, the barriers and the lamps of the level crossings.
    private void AddRailTraffic(TownRailTraffic rails)
    {
        foreach (var line in rails.Town.RailLines.Where(line => line.Kind == TownRailKind.Train))
        {
            foreach (var crossing in line.Crossings)
            {
                if (DistanceOf(crossing.Point) > 130f)
                {
                    continue;
                }

                var down = rails.BarrierOf(crossing);
                var red = rails.LightOf(crossing) == TownCrossingLight.Red;
                foreach (var (way, post, pivot, arm) in crossing.Approaches())
                {
                    AddBarrier(pivot, arm, down);
                    if (Vector2.Dot(forward, way) <= 0.2f)
                    {
                        continue;
                    }

                    // The lamps under the St Andrew's cross: two red ones side by side blinking in turns, a white one
                    // over them blinking slowly while the crossing is open.
                    Billboard(post, 1.65f, 2.3f, 0.36f, TownMap.Hex(0x161616), 0.15f);
                    foreach (var lamp in (ReadOnlySpan<int>)[0, 1])
                    {
                        var lit = red && rails.Lit(crossing, lamp);
                        Plate(post + right * (lamp == 0 ? -0.18f : 0.18f), 1.85f, 0.11f, 10, 0f, lit ? TownMap.Hex(0xff3b30) : TownMap.Hex(0x4a1512), 0.3f);
                    }

                    Plate(post, 2.17f, 0.09f, 10, 0f, !red && rails.Lit(crossing, 0) ? Color.White : TownMap.Hex(0x55595e), 0.3f);
                }
            }
        }

        foreach (var vehicle in rails.Active)
        {
            var k = 0;
            foreach (var pose in vehicle.CarPoses())
            {
                if (DistanceOf(pose.Position) < Far && Vector2.Dot(pose.Position - eye, forward) > -vehicle.CarLength)
                {
                    AddRailCar(vehicle, pose, k);
                }

                k++;
            }
        }
    }

    // A half barrier on its post: the arm, red and white, from up (standing) to down (across the right half of the road).
    private void AddBarrier(Vector2 pivot, Vector2 arm, float down)
    {
        Billboard(pivot, 0f, 1.15f, 0.16f, TownMap.Hex(0xe8e8e8));
        var angle = (1f - down) * MathF.PI / 2f * 0.95f;
        var (cos, sin) = (MathF.Cos(angle), MathF.Sin(angle));
        const float height = 1f;
        const int pieces = 6;
        for (var k = 0; k < pieces; k++)
        {
            var a = k / (float)pieces * TownRailCrossing.ArmLength;
            var b = (k + 1) / (float)pieces * TownRailCrossing.ArmLength;
            var (pa, ha) = (pivot + arm * (a * cos), height + a * sin);
            var (pb, hb) = (pivot + arm * (b * cos), height + b * sin);
            var side = right * (0.06f * sin);
            var lift = 0.06f * cos;
            Face([(pa - side, ha - lift), (pb - side, hb - lift), (pb + side, hb + lift), (pa + side, ha + lift)], k % 2 == 0 ? TownMap.Hex(0xd32f2f) : Color.White, 0.1f);
        }
    }

    // A car of a tram (yellow, its windows in a band, a pantograph on the middle one) or of a train (the red
    // locomotive, the green coaches).
    private void AddRailCar(TownRailVehicle vehicle, TownPose pose, int index)
    {
        var length = vehicle.CarLength;
        var width = vehicle.Width;
        if (vehicle.Kind == TownRailKind.Tram)
        {
            var paint = vehicle.Paint;
            Box(pose, length, width, 0.35f, 1.25f, paint);
            Box(pose, length, width, 1.25f, 2.5f, Glass);
            Box(pose, length, width, 2.5f, 3.3f, paint);
            if (index == vehicle.Cars / 2)
            {
                Box(pose, 1.6f, 1f, 3.3f, 3.5f, TownMap.Hex(0x333333));
                Box(pose, 0.15f, 1.6f, 3.5f, 4.2f, TownMap.Hex(0x333333));
            }

            return;
        }

        var locomotive = index == 0;
        var body = locomotive ? TownMap.Hex(0xb8312f) : vehicle.Paint;
        Box(pose, length, width, 0.9f, 2.2f, body);
        Box(pose, length, width, 2.2f, 3.1f, locomotive ? body : Glass);
        Box(pose, length, width, 3.1f, 4.1f, locomotive ? body : Scale(body, 1.15f));
        if (locomotive)
        {
            // Its windscreen at the front.
            var front = new TownPose(pose.Position + pose.Heading * (length / 2f - 0.05f), pose.Heading);
            Box(front, 0.12f, width - 0.4f, 2.5f, 3.4f, Glass);
        }
    }
}

using System.Drawing;
using System.Numerics;

namespace Mtf.Games.Town;

/// <summary>
/// The rail lines from above: the tram's bed of paving stones with its two tracks and their crossovers at the termini,
/// the railway's bed of gravel with its sleepers; the rails over the asphalt of the crossings; the half barriers and the
/// lamps of the level crossings; the trams and the trains.
/// </summary>
public sealed partial class TownView
{
    private static readonly Color Ballast = TownMap.Hex(0x8c8478);
    private static readonly Color TramBed = TownMap.Hex(0x77736b);
    private static readonly Color Sleeper = TownMap.Hex(0x5e4b3a);
    private static readonly Color RailSteel = TownMap.Hex(0xc4c9cf);
    private static readonly Color BarrierRed = TownMap.Hex(0xd32f2f);
    private const float RailStep = 20f;

    // The beds of the lines and their sleepers, under the streets.
    private void DrawRailBeds(TownMap town)
    {
        foreach (var line in town.RailLines)
        {
            var hw = line.HalfWidth;
            for (var along = 0f; along < line.Length; along += RailStep)
            {
                var next = MathF.Min(line.Length, along + RailStep + 0.3f);
                if (!Visible(line.PointAt(along + RailStep / 2f, 0f), RailStep + hw))
                {
                    continue;
                }

                Polygon([line.PointAt(along, -hw), line.PointAt(next, -hw), line.PointAt(next, hw), line.PointAt(along, hw)], line.Kind == TownRailKind.Tram ? TramBed : Ballast);
                if (line.Kind == TownRailKind.Train && Scale > 4f)
                {
                    for (var sleeper = along; sleeper < next; sleeper += 1.2f)
                    {
                        WorldLine(line.PointAt(sleeper, -1.3f), line.PointAt(sleeper, 1.3f), Sleeper, 0.25f);
                    }
                }
            }
        }
    }

    // The rails, over the asphalt of the crossings; the stop lines before the crossings (a solid one before a level
    // crossing, a dashed one where the tram is given way).
    private void DrawRailTracks(TownMap town)
    {
        foreach (var line in town.RailLines)
        {
            foreach (var crossing in line.Crossings)
            {
                if (!Visible(crossing.Point, 15f))
                {
                    continue;
                }

                foreach (var (way, _, _, _) in crossing.Approaches())
                {
                    var at = crossing.Point - way * crossing.StopLine;
                    var right = TownMap.RightOf(way);
                    if (line.Kind == TownRailKind.Train)
                    {
                        WorldLine(at + right * 0.1f, at + right * (TownMap.Road / 2f - 0.2f), Marking, 0.4f);
                    }
                    else
                    {
                        for (var dash = 0.1f; dash < TownMap.Road / 2f - 0.3f; dash += 1f)
                        {
                            WorldLine(at + right * dash, at + right * (dash + 0.5f), Marking, 0.3f);
                        }
                    }
                }
            }

            foreach (var track in line.Tracks)
            {
                for (var along = 0f; along < line.Length; along += RailStep)
                {
                    var next = MathF.Min(line.Length, along + RailStep + 0.05f);
                    if (!Visible(line.PointAt(along + RailStep / 2f, 0f), RailStep + 3f))
                    {
                        continue;
                    }

                    foreach (var rail in (ReadOnlySpan<float>)[-TownRailLine.Gauge / 2f, TownRailLine.Gauge / 2f])
                    {
                        WorldLine(line.PointAt(along, track + rail), line.PointAt(next, track + rail), RailSteel, 0.12f);
                    }
                }
            }

            if (line.Kind != TownRailKind.Tram)
            {
                continue;
            }

            // The crossovers a tram takes after it turned at a terminus.
            foreach (var way in (ReadOnlySpan<int>)[1, -1])
            {
                var (from, to) = TownRailTraffic.Crossover(line, TownRailTraffic.TramLength, way);
                if (!Visible(line.PointAt((from + to) / 2f, 0f), to - from))
                {
                    continue;
                }

                for (var k = 0; k < 12; k++)
                {
                    float At(float u) => from + (to - from) * u;
                    float Across(float u) => way * TownRailLine.TrackSpread * (-1f + 2f * u * u * (3f - 2f * u));
                    var u0 = k / 12f;
                    var u1 = (k + 1) / 12f;
                    var (a, b) = way > 0 ? (u0, u1) : (1f - u0, 1f - u1);
                    foreach (var rail in (ReadOnlySpan<float>)[-TownRailLine.Gauge / 2f, TownRailLine.Gauge / 2f])
                    {
                        WorldLine(line.PointAt(At(u0), Across(a) + rail), line.PointAt(At(u1), Across(b) + rail), RailSteel, 0.12f);
                    }
                }
            }
        }
    }

    /// <summary>The trams and the trains, the half barriers and the lamps of the level crossings.</summary>
    public void DrawRailTraffic(TownRailTraffic rails)
    {
        ArgumentNullException.ThrowIfNull(rails);
        foreach (var line in rails.Town.RailLines)
        {
            foreach (var crossing in line.Crossings)
            {
                if (line.Kind != TownRailKind.Train || !Visible(crossing.Point, 20f))
                {
                    continue;
                }

                var down = rails.BarrierOf(crossing);
                foreach (var (_, post, pivot, arm) in crossing.Approaches())
                {
                    // The arm from above: shorter the higher it stands, red and white.
                    var reach = TownRailCrossing.ArmLength * MathF.Cos((1f - down) * MathF.PI / 2f * 0.95f);
                    for (var k = 0; k < 6; k++)
                    {
                        WorldLine(pivot + arm * (reach * k / 6f), pivot + arm * (reach * (k + 1) / 6f), k % 2 == 0 ? BarrierRed : Color.White, 0.18f);
                    }

                    Circle(pivot, 0.3f, TownMap.Hex(0x3a3a3a));
                    Circle(post, 0.35f, TownMap.Hex(0x222222));
                    var lit = rails.Lit(crossing, 0) || rails.Lit(crossing, 1);
                    if (lit)
                    {
                        Circle(post, 0.25f, rails.LightOf(crossing) == TownCrossingLight.Red ? TownMap.Hex(0xff3b30) : Color.White);
                    }
                }
            }
        }

        foreach (var vehicle in rails.Active)
        {
            var k = 0;
            foreach (var pose in vehicle.CarPoses())
            {
                if (Visible(pose.Position, vehicle.CarLength))
                {
                    DrawRailCar(vehicle, pose, k);
                }

                k++;
            }
        }
    }

    // A car of a tram or a train from above: its roof, its ends, a pantograph or the locomotive's cab.
    private void DrawRailCar(TownRailVehicle vehicle, TownPose pose, int index)
    {
        var car = new Frame(pose, vehicle.CarLength / 2f, vehicle.Width / 2f);
        var shadow = new Frame(new TownPose(pose.Position + new Vector2(0.4f, 0.5f), pose.Heading), car.Half, car.Side);
        Polygon(shadow.Rounded(0.4f, 0.4f), Color.FromArgb(50, 0, 0, 0), true);
        var locomotive = vehicle.Kind == TownRailKind.Train && index == 0;
        var paint = locomotive ? TownMap.Hex(0xb8312f) : vehicle.Paint;
        var first = index == 0;
        var last = index == vehicle.Cars - 1;
        Polygon(car.Rounded(first ? 0.9f : 0.2f, last ? 0.9f : 0.2f), Shade(paint, 0.85f), true);
        Polygon(car.Rounded(first ? 0.8f : 0.15f, last ? 0.8f : 0.15f, -0.25f), vehicle.Kind == TownRailKind.Tram ? TownMap.Hex(0xe9e4d8) : Shade(paint, 1.1f), true);
        if (vehicle.Kind == TownRailKind.Tram && index == vehicle.Cars / 2)
        {
            // The pantograph up to the wire.
            WorldLine(car.At(-1.2f, 0f), car.At(1.2f, 0f), TownMap.Hex(0x333333), 0.15f);
            WorldLine(car.At(0f, -0.8f), car.At(0f, 0.8f), TownMap.Hex(0x333333), 0.1f);
        }

        if (locomotive)
        {
            Polygon([car.At(car.Half - 0.3f, -car.Side + 0.2f), car.At(car.Half - 0.3f, car.Side - 0.2f), car.At(car.Half - 1.2f, car.Side - 0.2f), car.At(car.Half - 1.2f, -car.Side + 0.2f)], TownMap.Hex(0x22303d), true);
        }
        else if (vehicle.Kind == TownRailKind.Tram && (first || last))
        {
            var end = first ? car.Half - 0.35f : -car.Half + 0.35f;
            var inward = first ? -0.6f : 0.6f;
            Polygon([car.At(end, -car.Side + 0.3f), car.At(end, car.Side - 0.3f), car.At(end + inward, car.Side - 0.25f), car.At(end + inward, -car.Side + 0.25f)], TownMap.Hex(0x22303d), true);
        }

        if (last && vehicle.Braking)
        {
            var rear = -car.Half + 0.15f;
            Circle(car.At(rear, -car.Side + 0.35f), 0.2f, BrakeLamp);
            Circle(car.At(rear, car.Side - 0.35f), 0.2f, BrakeLamp);
        }
    }
}

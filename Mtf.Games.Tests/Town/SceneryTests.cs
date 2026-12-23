using Mtf.Games.Driving;
using Mtf.Games.Rescue;
using Mtf.Games.Tests.Fakes;
using Mtf.Games.Town;
using System.Drawing;
using System.Numerics;
using System.Text.Json;

namespace Mtf.Games.Tests.Town;

/// <summary>
/// The town told to a host that shows it itself: what stands still (<see cref="TownScenery"/>), what moves
/// (<see cref="TownMoment"/>), and the games handing them over instead of drawing the town.
/// </summary>
public sealed class SceneryTests
{
    private static TownScenery SceneryOf(TownMap town, TownCrossing? zebra = null) =>
        TownScenery.Of(town, [.. town.Lots.Where(lot => lot.House is not null).Select(lot => lot.House!)], [.. town.Lots.Select(lot => lot.Tree)], zebra);

    private static TownSurface Ground(TownScenery scenery, TownSurfaceKind kind) => scenery.Ground.Single(surface => surface.Kind == kind);

    // Whether a point of the map lies on a triangle of a kind of ground.
    private static bool Covers(TownSurface surface, Vector2 point)
    {
        var points = surface.Points;
        var triangles = surface.Triangles;
        for (var k = 0; k < triangles.Count; k += 3)
        {
            var (a, b, c) = (points[triangles[k]], points[triangles[k + 1]], points[triangles[k + 2]]);
            if (point.X < MathF.Min(a.X, MathF.Min(b.X, c.X)) - 0.01f || point.X > MathF.Max(a.X, MathF.Max(b.X, c.X)) + 0.01f ||
                point.Y < MathF.Min(a.Y, MathF.Min(b.Y, c.Y)) - 0.01f || point.Y > MathF.Max(a.Y, MathF.Max(b.Y, c.Y)) + 0.01f)
            {
                continue;
            }

            static float Side(Vector2 p, Vector2 q, Vector2 r) => (q.X - p.X) * (r.Y - p.Y) - (q.Y - p.Y) * (r.X - p.X);
            var (u, v, w) = (Side(a, b, point), Side(b, c, point), Side(c, a, point));
            if ((u <= 0.01f && v <= 0.01f && w <= 0.01f) || (u >= -0.01f && v >= -0.01f && w >= -0.01f))
            {
                return true;
            }
        }

        return false;
    }

    private static IEnumerable<Vector2> Along(IReadOnlyList<Vector2> line, float step = 2f)
    {
        var length = TownPath.Length(line);
        for (var d = 0f; d < length; d += step)
        {
            yield return TownPath.Along(line, d).Position;
        }

        yield return line[^1];
    }

    [TestCase(1, TownLayout.Grid)]
    [TestCase(3, TownLayout.Grid)]
    [TestCase(1, TownLayout.Varied)]
    [TestCase(2, TownLayout.Varied)]
    [TestCase(5, TownLayout.Varied)]
    public void TheRoadLiesUnderEveryLaneAndEveryWayThroughACrossroads(int seed, TownLayout layout)
    {
        var town = new TownMap(seed, layout);
        var road = Ground(SceneryOf(town), TownSurfaceKind.Road);
        var off = new List<string>();
        foreach (var street in town.Streets)
        {
            foreach (var from in (ReadOnlySpan<TownJunction>)[street.From, street.To])
            {
                if (street.AllowedFrom(from) && Along(street.LaneFrom(from)).Any(point => !Covers(road, point)))
                {
                    off.Add($"the lane from {from} to {street.Other(from)}");
                }
            }
        }

        foreach (var junction in town.Junctions)
        {
            foreach (var from in junction.Arms)
            {
                foreach (var exit in junction.Arms.Where(exit => exit != from || junction.DeadEnd))
                {
                    if (Along(junction.PathOf(from, exit)).Any(point => !Covers(road, point)))
                    {
                        off.Add($"the way through {junction} from arm {from} to arm {exit}");
                    }
                }
            }
        }

        var motorway = town.Motorway;
        for (var s = 0f; s < motorway.Total; s += 7f)
        {
            foreach (var across in (ReadOnlySpan<float>)[-TownMotorway.RightLane, -TownMotorway.LeftLane, TownMotorway.LeftLane, TownMotorway.RightLane])
            {
                if (!Covers(road, motorway.PointAt(s, across).Position))
                {
                    off.Add($"the motorway at {s:0} m, {across:0.0} m across");
                }
            }
        }

        foreach (var ramp in (ReadOnlySpan<IReadOnlyList<Vector2>>)[motorway.ExitRamp, motorway.EntryRamp])
        {
            if (ramp.Any(point => !Covers(road, point)))
            {
                off.Add("a ramp of the motorway");
            }
        }

        Assert.That(off, Is.Empty);
    }

    [TestCase(2, TownLayout.Grid)]
    [TestCase(2, TownLayout.Varied)]
    public void EveryTriangleOfTheGroundFacesUp(int seed, TownLayout layout)
    {
        var town = new TownMap(seed, layout, rails: true);
        var scenery = SceneryOf(town, new TownCrossing(town));

        Assert.Multiple(() =>
        {
            Assert.That(scenery.Ground.Select(surface => surface.Kind), Is.EqualTo(Enum.GetValues<TownSurfaceKind>()), "one mesh for every kind, in their order");
            foreach (var surface in scenery.Ground)
            {
                var points = surface.Points;
                var triangles = surface.Triangles;
                Assert.That(triangles, Has.Count.GreaterThan(0).And.Count.EqualTo(triangles.Count / 3 * 3), $"{surface.Kind}: triangles");
                Assert.That(triangles, Has.All.InRange(0, points.Count - 1), $"{surface.Kind}: its points");
                var down = 0;
                for (var k = 0; k + 2 < triangles.Count; k += 3)
                {
                    var (a, b, c) = (points[triangles[k]], points[triangles[k + 1]], points[triangles[k + 2]]);

                    // Up in a frame of x east, y up, z south: the turn on the map is negative.
                    down += (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X) < 0f ? 0 : 1;
                }

                Assert.That(down, Is.Zero, $"{surface.Kind}: triangles facing down or without an area");
                Assert.That(points.All(point => scenery.Extent.Contains(point.X, point.Y)), Is.True, $"{surface.Kind}: on the ground");
            }
        });
    }

    [TestCase(TownLayout.Grid)]
    [TestCase(TownLayout.Varied)]
    public void ThePavementRunsBesideTheStreetsOfTheTownOnly(TownLayout layout)
    {
        var town = new TownMap(2, layout);
        var zebra = new TownCrossing(town);
        var scenery = SceneryOf(town, zebra);
        var (pavement, road, marking) = (Ground(scenery, TownSurfaceKind.Pavement), Ground(scenery, TownSurfaceKind.Road), Ground(scenery, TownSurfaceKind.Marking));
        var plain = town.Streets.First(street => !street.Highway && street.Stop == 0 && !street.From.Round && !street.To.Round);
        var open = town.Streets.First(street => street.Highway && !street.Link);
        Vector2 Beside(TownStreet street, float aside)
        {
            var pose = street.PoseAt(street.Length / 2f);
            return pose.Position + TownMap.RightOf(pose.Heading) * aside;
        }

        Assert.Multiple(() =>
        {
            Assert.That(Covers(road, Beside(plain, 2f)), Is.True, "a lane is asphalt");
            Assert.That(Covers(road, Beside(plain, TownMap.Road / 2f + 1.3f)), Is.False, "the road ends at the kerb");
            Assert.That(Covers(pavement, Beside(plain, TownMap.Road / 2f + 1.3f)), Is.True, "the pavement beside it");
            Assert.That(Covers(pavement, Beside(plain, TownMap.Road / 2f + TownMap.Pavement + 1f)), Is.False, "grass beyond the pavement");
            Assert.That(Covers(pavement, Beside(open, TownMap.Road / 2f + 1.3f)), Is.False, "no pavement outside the town");
            Assert.That(Covers(marking, zebra.Position + zebra.Across * 1f), Is.True, "the zebra is painted");
            Assert.That(Covers(Ground(scenery, TownSurfaceKind.Island), town.Ring.Position), Is.True, "the island of the roundabout");
            Assert.That(Covers(marking, town.Ring.Position), Is.False, "no paint under the island");
        });
    }

    [TestCase(1, TownLayout.Grid)]
    [TestCase(2, TownLayout.Varied)]
    [TestCase(4, TownLayout.Varied)]
    public void TheSignsStandWhereTheRulesOfTheTownAre(int seed, TownLayout layout)
    {
        var town = new TownMap(seed, layout);
        var scenery = SceneryOf(town);
        var road = Ground(scenery, TownSurfaceKind.Road);
        var arms = town.Junctions.SelectMany(junction => junction.Arms.Select(arm => (Junction: junction, Arm: arm))).ToList();
        int Signs(TownSignKind kind) => scenery.Signs.Count(sign => sign.Kind == kind);
        int Arms(TownControl control) => arms.Count(at => !at.Junction.Lights && at.Junction.ControlOf(at.Arm) == control);

        // Out of the town the main road's sign stands again after each of its crossroads.
        int Repeated() => town.Streets.Where(street => street.Highway && street != town.Hill)
            .Sum(street => new[] { street.From, street.To }.Count(end => end.ArmCount > 2 && end.ControlOf(end.ArmTo(street)) == TownControl.Main));

        Assert.Multiple(() =>
        {
            Assert.That(Signs(TownSignKind.Stop), Is.EqualTo(Arms(TownControl.Stop)).And.GreaterThan(0));
            Assert.That(Signs(TownSignKind.GiveWay), Is.EqualTo(Arms(TownControl.Yield)).And.GreaterThan(0));
            Assert.That(Signs(TownSignKind.PriorityRoad), Is.EqualTo(Arms(TownControl.Main) + Repeated()).And.GreaterThan(0));
            Assert.That(Signs(TownSignKind.NoLeftTurn), Is.EqualTo(arms.Count(at => !at.Junction.Lights && at.Junction.NoLeftTurn(at.Arm))));
            Assert.That(scenery.Signals, Has.Count.EqualTo(arms.Count(at => at.Junction.Lights)));
            Assert.That(Signs(TownSignKind.OneWay), Is.EqualTo(town.Streets.Count(street => street.OneWay != 0)));
            Assert.That(Signs(TownSignKind.NoEntry), Is.EqualTo(Signs(TownSignKind.OneWay) + 2), "and both sides of the exit ramp's end");
            Assert.That(Signs(TownSignKind.Motorway), Is.EqualTo(1));
            Assert.That(Signs(TownSignKind.MotorwayEnds), Is.EqualTo(1));
            Assert.That(Signs(TownSignKind.DeadEnd), Is.EqualTo(town.DeadEnds.Count));
            Assert.That(Signs(TownSignKind.BusStop), Is.EqualTo(town.Streets.Count(street => street.Stop != 0)).And.EqualTo(scenery.Shelters.Count));
            Assert.That(scenery.Signs.Where(sign => sign.Kind == TownSignKind.SpeedLimit).Select(sign => sign.Text), Is.SupersetOf(new[] { "30", "90" }));
            Assert.That(Signs(TownSignKind.Bends), Is.EqualTo(town.Hill is null ? 0 : 1));
            Assert.That(scenery.Signs.Select(sign => sign.Facing.Length()), Has.All.EqualTo(1f).Within(1e-3f));
            Assert.That(scenery.Signs.Where(sign => Covers(road, sign.Position)).Select(sign => $"{sign.Kind} at {sign.Position}"), Is.Empty, "no sign stands on the road");

            // A light looks at the drivers who arrive by its arm, from the right of their lane.
            foreach (var signal in scenery.Signals)
            {
                var junction = town.Junctions[signal.Junction];
                var inbound = junction.Inbound(signal.Arm);
                Assert.That(Vector2.Dot(signal.Facing, inbound), Is.EqualTo(-1f).Within(1e-3f));
                Assert.That(Vector2.Dot(signal.Position - junction.Position, TownMap.RightOf(inbound)), Is.GreaterThan(TownMap.Road / 2f));
            }
        });
    }

    [Test]
    public void TheRailsRunRoundTheMotorway()
    {
        var town = new TownMap(1);
        var rails = SceneryOf(town).Rails;

        Assert.Multiple(() =>
        {
            Assert.That(rails, Has.Count.GreaterThanOrEqualTo(3), "the median's, the inner one, and the pieces of the outer one");
            Assert.That(rails[0][0], Is.EqualTo(rails[0][^1]), "the median's rail goes round");
            Assert.That(rails.SelectMany(rail => rail).Select(point => town.Motorway.HitsRail(point, 0.3f)), Has.All.True);
        });
    }

    [TestCase(TownLayout.Grid)]
    [TestCase(TownLayout.Varied)]
    public void AHostThatShowsTheTownIsToldWhatIsInIt(TownLayout layout)
    {
        var context = new FakeSceneGameContext { DefaultButtonStates = new FakeButtonStates { Up = true } };
        var plain = new FakeGameContext { DefaultButtonStates = new FakeButtonStates { Up = true } };
        var game = new DrivingGameEngine(context, 2, 12, layout) { RealTime = false };
        var drawn = new DrivingGameEngine(plain, 2, 12, layout) { RealTime = false };

        for (var moment = 0; moment < 90; moment++)
        {
            game.GameMoment();
            drawn.GameMoment();
        }

        var scenery = context.Sceneries.Single();
        var last = context.Moments[^1];
        var me = last.Vehicles.Single(vehicle => vehicle.Driven);
        Assert.Multiple(() =>
        {
            Assert.That(context.Moments, Has.Count.EqualTo(90), "a moment of the town for every moment of the game");
            Assert.That(scenery, Is.SameAs(game.Scenery));
            Assert.That(scenery.Buildings, Has.Count.GreaterThan(20));
            Assert.That(scenery.Trees, Has.Count.GreaterThan(20));
            Assert.That(last.Time, Is.EqualTo(game.GameTime));
            Assert.That(last.Vehicles.Select(vehicle => vehicle.Id), Is.Unique);
            Assert.That(last.Vehicles, Has.Count.EqualTo(1 + game.Traffic.Cars.Count + game.Motorway.Cars.Count + game.Rails.Active.Sum(vehicle => vehicle.Cars)));
            Assert.That(last.Vehicles.Count(vehicle => vehicle.Kind == TownVehicleKind.Tram), Is.EqualTo(game.Rails.Active.Where(vehicle => vehicle.Kind == TownRailKind.Tram).Sum(tram => tram.Cars)).And.GreaterThan(0));
            Assert.That(last.Crossings, Has.Count.EqualTo(scenery.RailCrossings.Count).And.Count.GreaterThan(0));
            Assert.That((me.Id, me.Position, me.Heading, me.Speed), Is.EqualTo((TownMoment.DrivenId, game.Car.Position, game.Car.Heading, game.Car.Speed)));
            Assert.That(me.Speed, Is.GreaterThan(3f), "the car is driven as in any host");
            Assert.That((last.Eye.Position, last.Eye.Height), Is.EqualTo(TownCockpitView.SeatOf(game.Car)));
            foreach (var car in game.Traffic.Cars)
            {
                var told = last.Vehicles.Single(vehicle => vehicle.Id == TownMoment.TrafficIds + car.Id);
                Assert.That((told.Position, told.Kind, told.Paint, told.Braking, told.Siren), Is.EqualTo((car.Pose.Position, car.Kind, car.Paint, car.Braking, car.Siren)));
            }

            Assert.That(last.Lights, Has.Count.EqualTo(scenery.Signals.Count));
            Assert.That(last.Lights, Is.EqualTo(scenery.Signals.Select(signal => TownMap.LightOf(game.Town.Junctions[signal.Junction], signal.Arm, game.GameTime))));
            Assert.That(last.Lights, Has.Some.EqualTo(TownLight.Red).And.Some.Not.EqualTo(TownLight.Red));
            Assert.That(last.Beacons.Single().Point, Is.EqualTo(game.Tasks[0].Point), "the place of the task");

            // The town is not drawn on the canvas of such a host: only the status lines are.
            Assert.That(context.Drawn, Is.Not.Empty);
            Assert.That(context.Drawn, Has.Count.LessThan(plain.Drawn.Count / 10));
        });
    }

    [Test]
    public void TheWalkersOfTheZebraAreAmongThePeopleOfAMoment()
    {
        var context = new FakeSceneGameContext();
        var game = new DrivingGameEngine(context, 3, 0) { RealTime = false };

        var seen = 0;
        for (var moment = 0; moment < 600 && seen == 0; moment++)
        {
            game.GameMoment();
            seen = context.Moments[^1].Figures.Count;
        }

        var walker = context.Moments[^1].Figures[0];
        Assert.Multiple(() =>
        {
            Assert.That(walker.Walking, Is.True);
            Assert.That(walker.Heading.Length(), Is.EqualTo(1f).Within(1e-3f));
            Assert.That(Vector2.Distance(walker.Point, game.Town.School.Middle), Is.LessThan(TownMap.Road + 5f), "by the zebra of the school's street");
        });
    }

    [TestCase(TownLayout.Grid)]
    [TestCase(TownLayout.Varied)]
    public void TheRescueGameTellsItsUnitsAndStations(TownLayout layout)
    {
        var context = new FakeSceneGameContext();
        var game = new RescueGameEngine(context, 3, layout) { RealTime = false };

        for (var moment = 0; moment < 30; moment++)
        {
            game.GameMoment();
        }

        var scenery = context.Sceneries.Single();
        var last = context.Moments[^1];
        var units = last.Vehicles.Where(vehicle => vehicle.Id < TownMoment.TrafficIds).OrderBy(vehicle => vehicle.Id).ToList();
        Assert.Multiple(() =>
        {
            Assert.That(units.Select(unit => unit.Kind), Is.EqualTo(new[] { TownVehicleKind.FireEngine, TownVehicleKind.PoliceCar, TownVehicleKind.Ambulance }));
            Assert.That(units.Select(unit => unit.Position), Is.EqualTo(game.Shift.Units.Select(unit => unit.Vehicle.Position)));
            Assert.That(units.Single(unit => unit.Driven).Id, Is.EqualTo(game.Shift.Active));
            Assert.That(last.Vehicles.Select(vehicle => vehicle.Id), Is.Unique);
            Assert.That(last.Vehicles, Has.Count.EqualTo(3 + game.Shift.Traffic.Cars.Count));
            foreach (var (kind, name) in new[] { (RescueKind.Fire, "Fire station"), (RescueKind.Police, "Police station"), (RescueKind.Ambulance, "Hospital") })
            {
                var place = scenery.Places.Single(place => place.Name == name);
                Assert.That(scenery.Buildings[place.Building], Is.EqualTo(game.Shift.City.Stations[kind].Building));
            }
        });
    }

    [Test]
    public void AMomentTellsTheFireTheLadderAndTheWaterOfAScene()
    {
        var city = new RescueCity(2, TownLayout.Varied);
        var scenery = TownScenery.Of(city.Town, city.Buildings, city.Trees);
        var house = city.Buildings[7];
        var traffic = new TownTraffic(city.Town, 0, new TownRandom(1), Vector2.Zero, 0f);
        var engine = new TownVehicle(TownVehicleSpec.FireEngine, new TownPose(house.Middle + new Vector2(30f, 0f), Vector2.UnitY));
        var wreck = new TownSceneVehicle(new TownPose(new Vector2(40f, 50f), Vector2.UnitX), TownVehicleSpec.Car, TownVehicleKind.Car, Color.Gray);
        var scene = new TownScene(city.Town, city.Buildings, city.Trees, traffic, null, 12.5f)
        {
            Fires = [(house, 60f)],
            Ladders = [(engine.Position, 3f, house.Middle, 9f)],
            Jets = [(engine.Position, house.Middle, 3f)],
            Beacons = [(house.Middle, Color.Orange)],
            Vehicles = [wreck, wreck with { Id = 7 }],
            Figures = [new TownFigure(house.Middle, 6f, Color.Yellow, Waving: true)]
        };

        var moment = TownMoment.Of(scenery, scene, engine, new TownVehicleLook(TownVehicleKind.FireEngine, Color.Red) { Siren = true }, TownCamera.Inside, 1);

        Assert.Multiple(() =>
        {
            Assert.That(moment.Fires.Single(), Is.EqualTo(new TownFire(7, 60f)));
            Assert.That(moment.Ladders.Single(), Is.EqualTo(new TownLadder(engine.Position, 3f, house.Middle, 9f)));
            Assert.That(moment.Jets.Single(), Is.EqualTo(new TownJet(engine.Position, house.Middle, 3f)));
            Assert.That(moment.Beacons.Single(), Is.EqualTo(new TownBeacon(house.Middle, Color.Orange)));
            Assert.That(moment.Figures.Single().Waving, Is.True);
            Assert.That(moment.Vehicles.Select(vehicle => vehicle.Id), Is.EqualTo(new[] { 1, 100, 7 }), "the driven one, one numbered by its place, one by the game");
            Assert.That(moment.Vehicles[0], Has.Property(nameof(TownMomentVehicle.Siren)).True.And.Property(nameof(TownMomentVehicle.Driven)).True);
            Assert.That(moment.View, Is.EqualTo(TownCamera.Inside));
            Assert.That(moment.Eye.Height, Is.EqualTo(TownVehicleSpec.FireEngine.EyeHeight));
            Assert.That(moment.BlueLit, Is.EqualTo(TownMoment.Flashes(12.5f)));
        });
    }

    [Test]
    public void TheSceneryIsWrittenAsCompactJson()
    {
        var town = new TownMap(2, TownLayout.Varied, rails: true);
        var scenery = SceneryOf(town, new TownCrossing(town));

        using var json = JsonDocument.Parse(TownSceneJson.Write(scenery));
        var root = json.RootElement;
        var ground = root.GetProperty("ground").EnumerateArray().ToList();
        var building = root.GetProperty("buildings")[0];
        var sign = root.GetProperty("signs")[0];
        Assert.Multiple(() =>
        {
            Assert.That(ground.Select(surface => surface.GetProperty("kind").GetString()), Is.EqualTo(scenery.Ground.Select(surface => surface.Kind.ToString())));
            Assert.That(ground.Select(surface => surface.GetProperty("points").GetArrayLength()), Is.EqualTo(scenery.Ground.Select(surface => surface.Points.Count * 2)));
            Assert.That(ground.Select(surface => surface.GetProperty("triangles").GetArrayLength()), Is.EqualTo(scenery.Ground.Select(surface => surface.Triangles.Count)));
            Assert.That(root.GetProperty("buildings").GetArrayLength(), Is.EqualTo(scenery.Buildings.Count));
            Assert.That(building[0].GetSingle(), Is.EqualTo(scenery.Buildings[0].X).Within(0.005f));
            Assert.That(building[7].GetString(), Is.EqualTo(TownSceneJson.Colour(scenery.Buildings[0].Wall)).And.Match("^#[0-9a-f]{6}$"));
            Assert.That(root.GetProperty("trees").GetArrayLength(), Is.EqualTo(scenery.Trees.Count * 2));
            Assert.That(root.GetProperty("signs").GetArrayLength(), Is.EqualTo(scenery.Signs.Count));
            Assert.That(sign[0].GetString(), Is.EqualTo(scenery.Signs[0].Kind.ToString()));
            Assert.That(root.GetProperty("signals").GetArrayLength(), Is.EqualTo(scenery.Signals.Count));
            Assert.That(root.GetProperty("rails").GetArrayLength(), Is.EqualTo(scenery.Rails.Count));
            Assert.That(root.GetProperty("places").EnumerateArray().Select(place => place[0].GetString()), Does.Contain("Zebra crossing"));
            Assert.That(root.GetProperty("crossings").GetArrayLength(), Is.EqualTo(scenery.RailCrossings.Count).And.GreaterThan(0), "the rail crossings");
            Assert.That(root.GetProperty("crossings").EnumerateArray().Select(crossing => crossing.GetArrayLength()), Has.All.EqualTo(17), "the kind, then four places of each way onto it");
            Assert.That(root.GetProperty("crossings").EnumerateArray().Select(crossing => crossing[0].GetInt32()), Has.Some.EqualTo(1), "a level crossing of the railway");
        });
    }

    [Test]
    public void AMomentIsWrittenAsCompactJson()
    {
        var context = new FakeSceneGameContext { DefaultButtonStates = new FakeButtonStates { Up = true } };
        var game = new DrivingGameEngine(context, 2, 12, TownLayout.Varied) { RealTime = false };
        for (var moment = 0; moment < 60; moment++)
        {
            game.GameMoment();
        }

        var told = context.Moments[^1] with { Beacons = [new TownBeacon(new Vector2(1.234f, -5.678f), Color.FromArgb(128, 255, 0, 16))] };
        var text = TownSceneJson.Write(told);
        using var json = JsonDocument.Parse(text);
        var root = json.RootElement;
        var vehicles = root.GetProperty("vehicles").EnumerateArray().ToList();
        var me = vehicles.Single(vehicle => vehicle[0].GetInt32() == TownMoment.DrivenId);
        Assert.Multiple(() =>
        {
            Assert.That(text, Has.Length.LessThan(8000), "a moment of a town with a dozen cars and the motorway's traffic");
            Assert.That(root.GetProperty("time").GetSingle(), Is.EqualTo(told.Time).Within(0.001f));
            Assert.That(root.GetProperty("view").GetString(), Is.EqualTo(told.View.ToString()));
            Assert.That(vehicles, Has.Count.EqualTo(told.Vehicles.Count));
            Assert.That(me[1].GetString(), Is.EqualTo("Car"));
            Assert.That(me[3].GetSingle(), Is.EqualTo(game.Car.Position.X).Within(0.005f));
            Assert.That(me[13].GetInt32() & 32, Is.EqualTo(32), "the flag of the driven one");
            Assert.That(vehicles.Count(vehicle => (vehicle[13].GetInt32() & 32) != 0), Is.EqualTo(1));
            Assert.That(root.GetProperty("lights").GetArrayLength(), Is.EqualTo(told.Lights.Count));
            Assert.That(root.GetProperty("crossings").EnumerateArray().Select(crossing => crossing[0].GetString()), Is.EqualTo(told.Crossings.Select(crossing => crossing.Light.ToString())));
            Assert.That(root.GetProperty("beacons")[0].EnumerateArray().Select(item => item.ToString()), Is.EqualTo(new[] { "1.23", "-5.68", "#80ff0010" }));
        });
    }
}

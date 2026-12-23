using Mtf.Games.Rescue;
using Mtf.Games.Tests.Fakes;
using Mtf.Games.Town;
using System.Numerics;

namespace Mtf.Games.Tests.Rescue;

public sealed class RescueTests
{
    private const float Step = 1f / 60f;

    [TestCase(1)]
    [TestCase(9)]
    public void TheStationsStandOnThreeLotsWithTheirBaysInALane(int seed)
    {
        var city = new RescueCity(seed);

        Assert.Multiple(() =>
        {
            Assert.That(city.Stations, Has.Count.EqualTo(3));
            Assert.That(city.Stations.Values.Select(s => s.Building.Key).Distinct().Count(), Is.EqualTo(3));
            Assert.That(city.Houses.Select(h => h.Key), Has.None.AnyOf(city.Stations.Values.Select(s => s.Building.Key).ToArray()));
            foreach (var station in city.Stations.Values)
            {
                Assert.That(city.Town.IsOnRoad(station.Bay.Position), Is.True, $"{station.Kind} bay");
            }
        });
    }

    [TestCase(1)]
    [TestCase(2)]
    [TestCase(5)]
    public void InTheVariedTownTheStationsStandAlongPlainStreets(int seed)
    {
        var city = new RescueCity(seed, TownLayout.Varied);
        var town = city.Town;
        var stations = city.Stations.Values.ToList();

        Assert.That(stations, Has.Count.EqualTo(3));
        Assert.Multiple(() =>
        {
            foreach (var station in stations)
            {
                // The bay: in the lane in front of the building, heading along it, with room ahead.
                var place = town.PlaceOf(station.Bay.Position, station.Bay.Heading);
                Assert.That(place?.Street, Is.Not.Null, $"{station.Kind} bay");
                Assert.That(place!.Side, Is.EqualTo(-TownMap.Lane).Within(0.1f));
                Assert.That(place.Distance, Is.GreaterThan(40f));
                Assert.That(place.Street, Has.Property(nameof(TownStreet.School)).False.And.Property(nameof(TownStreet.OneWay)).Zero.And.Property(nameof(TownStreet.NoOvertaking)).False);

                // The building: off the roads and the pavements, clear of the houses, its front on the street.
                var building = station.Building;
                Assert.That(building.Corners().Append(building.Middle).Any(point => town.IsOnRoad(point) || town.IsOnPavement(point)), Is.False, $"{station.Kind} building");
                Assert.That(city.Houses.Any(house => house.Overlaps(building)), Is.False);
                Assert.That(city.Trees.Any(tree => building.DistanceTo(tree) < 1f), Is.False);
                Assert.That(town.IsOnRoad(RescueCity.FrontOf(building)), Is.True);
                Assert.That(Vector2.Distance(RescueCity.FrontOf(building), station.Bay.Position), Is.LessThan(1f));
            }

            Assert.That(Vector2.Distance(stations[0].Building.Middle, stations[1].Building.Middle), Is.GreaterThan(80f));
            Assert.That(Vector2.Distance(stations[1].Building.Middle, stations[2].Building.Middle), Is.GreaterThan(80f));
        });
    }

    [Test]
    public void InTheVariedTownTheMachineDrivesTheUnitsToTheirAlarms()
    {
        var shift = new RescueShift(2, layout: TownLayout.Varied);
        var ring = shift.City.Town.Ring.Position;
        var nearest = float.MaxValue;

        for (var k = 0; k < 60 * 310 && !shift.Over; k++)
        {
            // The ambulance is the player's: it stands, the machine drives the fire engine and the police car.
            shift.Step(Step, new RescueHands(0f, 0f, 1f, false), k == 0 ? 3 : 0);
            foreach (var thief in shift.Calls.Where(call => call.Kind == RescueCallKind.Thief && call.Open))
            {
                nearest = MathF.Min(nearest, Vector2.Distance(thief.Position, ring));
            }
        }

        Assert.Multiple(() =>
        {
            Assert.That(shift.Over, Is.True);
            Assert.That(shift.Saved, Is.GreaterThanOrEqualTo(2), $"score {shift.Score}, missed {shift.Missed}");
            Assert.That(shift.Patience, Is.GreaterThan(1.3f), "more time for the longer ways");
            Assert.That(shift.Traffic.Cars, Has.Count.GreaterThan(14), "more cars in the bigger town");
            Assert.That(nearest, Is.GreaterThan(TownMap.Island), "no thief runs over the island of the roundabout");
        });
    }

    [Test]
    public void InTheVariedTownTheWindowsLookOntoTheStreet()
    {
        RescueShift? shift = null;
        RescueCall? fire = null;
        for (var seed = 1; seed < 40 && fire is null; seed++)
        {
            shift = new RescueShift(seed, layout: TownLayout.Varied) { Auto = false };
            while (shift.Time < 120f && fire is null)
            {
                shift.Step(Step, default);
                fire = shift.Calls.FirstOrDefault(c => c.Open && c.Kind == RescueCallKind.Fire && c.Trapped.Count > 0);
            }
        }

        Assert.That(fire, Is.Not.Null);
        var house = fire!.Building!;
        var person = fire.Trapped[0];
        var engine = shift!.Units[(int)RescueKind.Fire];
        var front = RescueCity.FrontOf(house);

        // The window: just out of the wall that faces the street, the wall running along the street.
        Assert.Multiple(() =>
        {
            Assert.That(house.DistanceTo(person.Window), Is.EqualTo(0.4f).Within(0.05f));
            Assert.That(Vector2.Distance(person.Window, front), Is.LessThan(Vector2.Distance(house.Middle, front)));
            Assert.That(MathF.Abs(Vector2.Dot(person.Wall, Vector2.Normalize(house.Front!.Value - house.Middle))), Is.LessThan(0.01f));
            Assert.That(shift.City.Town.IsOnRoad(front), Is.True);
        });

        // The engine under the window, along the street: the ladder reaches, the person comes down.
        var target = RescuePilot.TargetOf(shift.City, shift.Calls, engine)!.Value;
        engine.Vehicle.Place(new TownPose(target, person.Wall));
        shift.Step(Step, default, pick: 1, switchTool: true);
        for (var k = 0; k < 60 * 20 && !person.Rescued; k++)
        {
            shift.Step(Step, new RescueHands(0f, 0f, 0f, true));
        }

        Assert.That(person.Rescued, Is.True);
    }

    [Test]
    public void AlarmsComeDuringTheShift()
    {
        var shift = new RescueShift(3);
        var kinds = new HashSet<RescueCallKind>();

        for (var k = 0; k < 60 * 80; k++)
        {
            shift.Step(Step, default);
            foreach (var call in shift.Calls)
            {
                kinds.Add(call.Kind);
            }
        }

        Assert.Multiple(() =>
        {
            Assert.That(kinds, Has.Count.GreaterThanOrEqualTo(2));
            Assert.That(shift.Calls.Count(c => c.Open), Is.LessThanOrEqualTo(RescueShift.MostCalls));
        });
    }

    [Test]
    public void TheMachineDrivesTheUnitsToTheirAlarms()
    {
        var shift = new RescueShift(2);

        for (var k = 0; k < 60 * 310 && !shift.Over; k++)
        {
            // The player's unit is driven by hand: it stands, and the active unit changes to keep the machine busy.
            shift.Step(Step, new RescueHands(0f, 0f, 1f, false), k == 0 ? 3 : 0);
        }

        Assert.Multiple(() =>
        {
            Assert.That(shift.Over, Is.True);
            Assert.That(shift.Saved, Is.GreaterThanOrEqualTo(2), $"score {shift.Score}, missed {shift.Missed}");
        });
    }

    [Test]
    public void TheHosePutsOutAFire()
    {
        var shift = new RescueShift(4);
        while (!shift.Calls.Any(c => c.Kind == RescueCallKind.Fire) && shift.Time < 200f)
        {
            shift.Step(Step, default);
        }

        var fire = shift.Calls.First(c => c.Kind == RescueCallKind.Fire);
        var engine = shift.Units[(int)RescueKind.Fire].Vehicle;
        engine.Place(new TownPose(RescueCity.FrontOf(fire.Building!), Vector2.UnitY));
        shift.Auto = false;
        for (var k = 0; k < 60 * 10 && fire.Open; k++)
        {
            shift.Step(Step, new RescueHands(0f, 0f, 0f, true), k == 0 ? 1 : 0);
        }

        // The fire is out; it is done unless someone still waits at a window for the ladder.
        Assert.Multiple(() =>
        {
            Assert.That(fire.Flame, Is.EqualTo(0f));
            Assert.That(fire.End, Is.EqualTo(fire.Trapped.Count == 0 ? RescueEnd.Done : RescueEnd.Open));
        });
    }

    [Test]
    public void TheLadderBringsAPersonDownFromAWindow()
    {
        RescueShift? shift = null;
        RescueCall? fire = null;
        for (var seed = 1; seed < 40 && fire is null; seed++)
        {
            shift = new RescueShift(seed) { Auto = false };
            while (shift.Time < 120f && fire is null)
            {
                shift.Step(Step, default);
                fire = shift.Calls.FirstOrDefault(c => c.Open && c.Kind == RescueCallKind.Fire && c.Trapped.Count > 0);
            }
        }

        Assert.That(fire, Is.Not.Null);
        var person = fire!.Trapped[0];
        var engine = shift!.Units[(int)RescueKind.Fire];
        var front = RescueCity.FrontOf(fire.Building!);
        engine.Vehicle.Place(new TownPose(new Vector2(front.X, person.Window.Y), Vector2.UnitY));
        shift.Step(Step, default, pick: 1, switchTool: true);
        var tool = engine.Tool;
        var raised = 0f;
        for (var k = 0; k < 60 * 20 && !person.Rescued; k++)
        {
            shift.Step(Step, new RescueHands(0f, 0f, 0f, true));
            raised = MathF.Max(raised, engine.Ladder);
        }

        Assert.Multiple(() =>
        {
            Assert.That(tool, Is.EqualTo(RescueTool.Ladder));
            Assert.That(raised, Is.EqualTo(1f));
            Assert.That(person.Rescued, Is.True);
            Assert.That(shift.Rescued, Is.GreaterThanOrEqualTo(1));
        });
    }

    [Test]
    public void TheWaterCannonCannotSwitchWhileTheLadderIsUp()
    {
        var shift = new RescueShift(1) { Auto = false };
        var engine = shift.Units[(int)RescueKind.Fire];

        shift.Step(Step, default, switchTool: true);
        var first = engine.Tool;
        shift.Step(Step, default, switchTool: true);

        Assert.Multiple(() =>
        {
            Assert.That(first, Is.EqualTo(RescueTool.Ladder));
            Assert.That(engine.Tool, Is.EqualTo(RescueTool.Water));
        });
    }

    [TestCase(160, 100, TownCamera.Inside)]
    [TestCase(1200, 900, TownCamera.Inside)]
    [TestCase(1200, 900, TownCamera.HeadingUp)]
    public void EveryViewDrawsTheShift(int width, int height, TownCamera camera)
    {
        var context = new FakeGameContext { ScreenWidth = width, ScreenHeight = height, MaxButtonStateReads = 10_000 };
        context.DefaultButtonStates = new FakeButtonStates { Up = true };
        var game = new RescueGameEngine(context, seed: 4) { View = camera };

        for (var moment = 0; moment < 400 && game.IsInGame; moment++)
        {
            context.Drawn.Clear();
            game.GameMoment();
        }

        game.View = TownCamera.NorthUp;
        Assert.Multiple(() =>
        {
            Assert.That(context.Drawn, Is.Not.Empty);
            Assert.That(game.Shift.Calls, Is.Not.Empty);
        });
    }

    [TestCase(160, 100)]
    [TestCase(1200, 900)]
    public void TheGameRunsAndDraws(int width, int height)
    {
        var context = new FakeGameContext { ScreenWidth = width, ScreenHeight = height, MaxButtonStateReads = 10_000 };
        context.DefaultButtonStates = new FakeButtonStates { Up = true };
        var game = new RescueGameEngine(context, seed: 6);

        for (var moment = 0; moment < 400 && game.IsInGame; moment++)
        {
            game.GameMoment();
        }

        Assert.Multiple(() =>
        {
            Assert.That(context.Drawn, Is.Not.Empty);
            Assert.That(game.Shift.Time, Is.GreaterThan(10f));
        });
    }
}

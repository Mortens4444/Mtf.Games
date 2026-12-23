using Mtf.Games.Driving;
using Mtf.Games.Tests.Fakes;
using Mtf.Games.Town;
using System.Numerics;

namespace Mtf.Games.Tests.Driving;

/// <summary>
/// What makes the driving game nearer to the real road: a car fast enough for the motorway, its signs and lanes, the
/// main road's right of way out to it, looking aside, the police car and the ambulance on a call, reckless drivers.
/// </summary>
public sealed class RealismTests
{
    private const float Step = 1f / 60f;

    [TestCase(TownCarModel.Hatchback)]
    [TestCase(TownCarModel.Van)]
    [TestCase(TownCarModel.Coupe)]
    public void ACarOfThePlayerIsFastEnoughForTheMotorway(TownCarModel model)
    {
        var town = new TownMap(1);
        var world = new TownWorld(town, [], []);
        var motorway = town.Motorway;
        var car = new TownVehicle(TownVehicleSpec.Of(model), motorway.PointAt(10f, TownMotorway.RightLane));

        // Down the straight of the ring (1.5 km), the gas held.
        var fastest = 0f;
        for (var k = 0; k < 60 * 70 && motorway.FrameOf(car.Position).S < TownMotorway.Straight - 20f; k++)
        {
            car.Drive(Step, 1f, 0f, 0f, false, world);
            fastest = MathF.Max(fastest, car.Speed);
        }

        Assert.Multiple(() =>
        {
            Assert.That(fastest * 3.6f, Is.GreaterThan(135f), "past the motorway's limit");
            Assert.That(fastest, Is.LessThanOrEqualTo(car.Spec.TopSpeed + 0.01f), "not past its top speed");
        });
    }

    [Test]
    public void TheMotorwayHasItsSignsAndTheLinkRoadKeepsTheRightOfWay()
    {
        var town = new TownMap(2, TownLayout.Varied);
        var signs = TownScenery.SignsOf(town);
        var corner = town.LinkEnd.StreetOf(town.LinkEnd.Arms.Single())!.Other(town.LinkEnd);

        Assert.Multiple(() =>
        {
            Assert.That(signs.Count(sign => sign.Kind == TownSignKind.Motorway), Is.EqualTo(1));
            Assert.That(signs.Count(sign => sign.Kind == TownSignKind.MotorwayEnds), Is.EqualTo(1));

            // The no entry signs look down the exit ramp at a driver coming up it from the link road.
            var ramp = town.Motorway.ExitRamp;
            var wrongWay = Vector2.Normalize(ramp[^10] - ramp[^1]);
            Assert.That(signs.Where(sign => sign.Kind == TownSignKind.NoEntry && Vector2.Distance(sign.Position, ramp[^1]) < 120f)
                .Select(sign => Vector2.Dot(sign.Facing, -wrongWay)), Has.Exactly(2).GreaterThan(0.5f));

            // The far corner of the country loop: the way to the link road has the right of way, the other arm gives way.
            Assert.That(corner.Arms.Select(corner.ControlOf).Count(control => control == TownControl.Main), Is.EqualTo(2));
            Assert.That(corner.ControlOf(corner.ArmTo(town.LinkEnd.StreetOf(town.LinkEnd.Arms.Single())!)), Is.EqualTo(TownControl.Main));
            Assert.That(corner.Arms.Select(corner.ControlOf).Count(control => control == TownControl.Yield), Is.EqualTo(1));
        });
    }

    [Test]
    public void TheCountryRoadGivesWayWhereItComesIntoTheTownOffTheMainRoad()
    {
        foreach (var seed in Enumerable.Range(1, 6))
        {
            var town = new TownMap(seed, TownLayout.Grid);
            foreach (var row in new[] { town.HighwayRows.North, town.HighwayRows.South })
            {
                var edge = town.JunctionAt(town.Span - 1, row)!;
                var east = edge.Arms.First(arm => edge.StreetOf(arm)!.Highway);
                var onMain = town.MainAlongX && row == town.MainLine;
                Assert.That(edge.ControlOf(east), Is.EqualTo(onMain ? TownControl.Main : TownControl.Yield), $"seed {seed}, row {row}");
            }
        }
    }

    [Test]
    public void TheDriverLooksAsideWithAAndD()
    {
        var keys = new FakeButtonStates();
        var context = new FakeGameContext { DefaultButtonStates = keys };
        var game = new DrivingGameEngine(context, 3, 4, TownLayout.Varied) { RealTime = false, View = TownCamera.Inside };

        keys.Keys.Add('D');
        for (var k = 0; k < 30; k++)
        {
            game.GameMoment();
        }

        var right = game.Glance;
        var eye = game.Moment.Eye.Heading;
        keys.Keys.Clear();
        for (var k = 0; k < 30; k++)
        {
            game.GameMoment();
        }

        Assert.Multiple(() =>
        {
            Assert.That(right, Is.EqualTo(DrivingGameEngine.GlanceAngle).Within(1e-3f), "turned to the right");
            Assert.That(Vector2.Dot(eye, TownMap.RightOf(game.Car.Heading)), Is.GreaterThan(0.9f), "the host's eye looks to the right too");
            Assert.That(game.Glance, Is.EqualTo(0f), "and ahead again when the key is let go");
        });
    }

    [Test]
    public void TheTrafficPullsOverForAPoliceCarOnACall()
    {
        var town = new TownMap(3, TownLayout.Varied);
        var traffic = new TownTraffic(town, 24, new TownRandom(9));
        var police = traffic.AddService(TownVehicleKind.PoliceCar, 0.1f);
        var held = 0;
        var sirens = 0;

        for (var k = 0; k < 60 * 40; k++)
        {
            traffic.Step(Step, [], []);
            sirens += police.Siren ? 1 : 0;
            held += traffic.Cars.Count(car => car.Hold && Vector2.Distance(car.Pose.Position, police.Pose.Position) < 50f);
        }

        Assert.Multiple(() =>
        {
            Assert.That(sirens, Is.GreaterThan(60 * 30), "its blue lights and siren are on for a while");
            Assert.That(held, Is.GreaterThan(0), "the cars near it pull over and stop");
            Assert.That(traffic.Cars.Where(car => !car.Service).Select(car => car.Siren), Has.All.False);
        });
    }

    [Test]
    public void HoldingUpAPoliceCarOnACallIsAFault()
    {
        // A police car on a call with a long way ahead in its lane.
        TownMap town = null!;
        TownTraffic traffic = null!;
        TownTrafficCar police = null!;
        for (var seed = 1; police is null || TownPath.Length(police.Lane) - police.Distance < 90f; seed++)
        {
            town = new TownMap(seed, TownLayout.Varied);
            traffic = new TownTraffic(town, 0, new TownRandom((uint)seed), buses: false);
            police = traffic.AddService(TownVehicleKind.PoliceCar, 0.01f);
        }

        // The player drives slowly along the middle of the lane right in front of it.
        var rules = new DrivingRules(town, true);
        var along = police.Distance + 14f;
        for (var k = 0; k < 60 * 7; k++)
        {
            along += 4f * Step;
            var me = TownPath.Along(police.Lane, along);
            var state = new DrivingState(me.Position, me.Heading, 4f, 0, 4.3f, 1.8f);
            traffic.Step(Step, [], [new TownObstacle(me.Position, me.Heading, 4.3f, 1.8f, false)]);
            rules.Watch(state, [.. traffic.Cars.Select(car => car.Contender())], k * Step, Step, null);
        }

        Assert.Multiple(() =>
        {
            Assert.That(police.Siren, Is.True);
            Assert.That(rules.Faults.Select(fault => fault.Kind), Does.Contain(DrivingFault.Siren));
        });
    }

    [Test]
    public void TheDrivingGameHasAPoliceCarAnAmbulanceAndRecklessDrivers()
    {
        var game = new DrivingGameEngine(new FakeGameContext(), 3, 20, TownLayout.Varied) { RealTime = false };

        Assert.Multiple(() =>
        {
            Assert.That(game.Traffic.Cars.Count(car => car.Kind == TownVehicleKind.PoliceCar), Is.EqualTo(1));
            Assert.That(game.Traffic.Cars.Count(car => car.Kind == TownVehicleKind.Ambulance), Is.EqualTo(1));
            Assert.That(game.Traffic.Cars.Count(car => car.Reckless), Is.InRange(2, 5));
            Assert.That(game.Traffic.Cars.Where(car => car.Service || car.Bus).Any(car => car.Reckless), Is.False);
        });
    }
}

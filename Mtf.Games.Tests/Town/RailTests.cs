using Mtf.Games.Driving;
using Mtf.Games.Tests.Fakes;
using Mtf.Games.Town;
using System.Numerics;

namespace Mtf.Games.Tests.Town;

/// <summary>The tram line and the railway of the driving game's town, their crossings and the rules there.</summary>
public sealed class RailTests
{
    private const float Step = 1f / 60f;

    [TestCase(1, TownLayout.Grid)]
    [TestCase(3, TownLayout.Varied)]
    [TestCase(7, TownLayout.Varied)]
    public void TheTramCrossesTheStreetsBetweenTheirCrossroadsAndNoHouseStandsOnItsTracks(int seed, TownLayout layout)
    {
        var town = new TownMap(seed, layout, rails: true);
        var tram = town.RailLines.Single(line => line.Kind == TownRailKind.Tram);
        var train = town.RailLines.Single(line => line.Kind == TownRailKind.Train);

        Assert.Multiple(() =>
        {
            Assert.That(tram.Crossings, Has.Count.GreaterThanOrEqualTo(3));
            Assert.That(tram.Crossings.Select(crossing => crossing.Street).Distinct().Count(), Is.EqualTo(tram.Crossings.Count));
            Assert.That(tram.Crossings.All(crossing => crossing.StreetAlong > 20f && crossing.StreetAlong < crossing.Street.Length - 20f), Is.True, "between the crossroads");
            Assert.That(tram.Crossings.Any(crossing => crossing.Street.School), Is.False, "not over the school's zebra");
            Assert.That(town.Junctions.Where(junction => !junction.Highway).Select(junction => tram.FrameOf(junction.Position).Across), Has.All.Matches<float>(across => MathF.Abs(across) > 20f));
            Assert.That(town.Lots.Where(lot => lot.House is not null).SelectMany(lot => lot.House!.Corners()).Any(corner => tram.OnBed(corner)), Is.False, "no house on the bed");
            Assert.That(town.Lots.Any(lot => tram.OnBed(lot.Tree, 2f)), Is.False, "no tree on the bed");
            Assert.That(train.Crossings, Has.Count.EqualTo(2), "the railway crosses both roads of the country loop");
            Assert.That(train.Crossings.All(crossing => crossing.Street.Highway), Is.True);
            Assert.That(town.RailCrossings.Select(crossing => crossing.Number), Is.EqualTo(Enumerable.Range(0, town.RailCrossings.Count)));
        });
    }

    [Test]
    public void ATownWithoutRailsIsTheSameTown()
    {
        var plain = new TownMap(3, TownLayout.Varied);
        var railed = new TownMap(3, TownLayout.Varied, rails: true);

        Assert.Multiple(() =>
        {
            Assert.That(plain.RailLines, Is.Empty);
            Assert.That(railed.Streets.Select(street => street.Middle), Is.EqualTo(plain.Streets.Select(street => street.Middle)));
            Assert.That(railed.Junctions.SelectMany(junction => junction.Arms.Select(junction.ControlOf)), Is.EqualTo(plain.Junctions.SelectMany(junction => junction.Arms.Select(junction.ControlOf))));
        });
    }

    [Test]
    public void TramsRunBothWaysOnTheirRightHandTrackAndTurnBackAtTheTermini()
    {
        var town = new TownMap(3, TownLayout.Varied, rails: true);
        var rails = new TownRailTraffic(town, new TownRandom(5));
        var trams = rails.Vehicles.Where(vehicle => vehicle.Kind == TownRailKind.Tram).ToList();
        var ways = trams.ToDictionary(tram => tram, tram => new HashSet<int> { tram.Way });

        for (var k = 0; k < 60 * 200; k++)
        {
            rails.Step(Step, []);
            foreach (var tram in trams)
            {
                ways[tram].Add(tram.Way);
                Assert.That(tram.Head, Is.InRange(-1f, tram.Line.Length + 1f));
            }
        }

        Assert.Multiple(() =>
        {
            Assert.That(trams.Count(tram => tram.Way > 0), Is.GreaterThan(0));
            Assert.That(trams.Count(tram => tram.Way < 0), Is.GreaterThan(0));
            Assert.That(ways.Values.All(seen => seen.Count == 2), Is.True, "every tram turned back at a terminus");
            foreach (var tram in trams.Where(tram => tram.Dwell <= 0f))
            {
                // Away from the crossovers it runs on the track on its right.
                var middle = tram.Head - tram.Way * tram.Length / 2f;
                if (middle > 80f && middle < tram.Line.Length - 80f)
                {
                    Assert.That(tram.Line.FrameOf(tram.PointAt(middle)).Across, Is.EqualTo(tram.Way * TownRailLine.TrackSpread).Within(0.01f));
                }
            }
        });
    }

    [Test]
    public void ATramStopsForACarOnItsTrack()
    {
        var town = new TownMap(3, TownLayout.Varied, rails: true);
        var rails = new TownRailTraffic(town, new TownRandom(5));
        var tram = rails.Vehicles.First(vehicle => vehicle.Kind == TownRailKind.Tram && vehicle.Way > 0);
        var line = tram.Line;
        var blocker = new TownObstacle(line.PointAt(tram.Head + 30f, TownRailLine.TrackSpread), line.Across, 4.5f, 1.8f, false);

        for (var k = 0; k < 60 * 10; k++)
        {
            rails.Step(Step, [blocker]);
        }

        var (along, _) = line.FrameOf(blocker.Position);
        Assert.Multiple(() =>
        {
            Assert.That(tram.Speed, Is.LessThan(0.1f));
            Assert.That(along - tram.Head, Is.InRange(2f, 8f), "stopped in front of the car");
        });
    }

    [Test]
    public void ALevelCrossingClosesBeforeTheTrainAndOpensAfterIt()
    {
        var town = new TownMap(3, TownLayout.Varied, rails: true);
        var rails = new TownRailTraffic(town, new TownRandom(5));
        var train = rails.Vehicles.Single(vehicle => vehicle.Kind == TownRailKind.Train);
        var crossing = train.Line.Crossings[0];
        var redBefore = float.NaN;
        var downWhenThere = -1f;
        var time = 0f;
        var passed = false;
        var openedAfter = false;

        for (var k = 0; k < 60 * 120 && !openedAfter; k++)
        {
            rails.Step(Step, []);
            time += Step;
            if (!train.Active)
            {
                continue;
            }

            var toFront = (crossing.Along - train.Head) * train.Way;
            var toTail = (crossing.Along - train.Tail) * train.Way;
            if (float.IsNaN(redBefore) && rails.LightOf(crossing) == TownCrossingLight.Red)
            {
                redBefore = toFront / train.Speed;
            }

            if (toFront < crossing.Half && toTail > 0f)
            {
                downWhenThere = downWhenThere < 0f ? rails.BarrierOf(crossing) : MathF.Min(downWhenThere, rails.BarrierOf(crossing));
                Assert.That(rails.Closed(crossing), Is.True);
            }

            passed |= toTail < -crossing.Half - 5f;
            openedAfter = passed && rails.LightOf(crossing) == TownCrossingLight.White && rails.BarrierOf(crossing) == 0f;
        }

        Assert.Multiple(() =>
        {
            Assert.That(redBefore, Is.GreaterThan(15f), "the lamps start well before the train");
            Assert.That(downWhenThere, Is.EqualTo(1f), "the barriers are down while it passes");
            Assert.That(openedAfter, Is.True, "and up again after it");
        });
    }

    [Test]
    public void DrivingOntoAClosedLevelCrossingAndInFrontOfATramAreFaults()
    {
        var town = new TownMap(3, TownLayout.Varied, rails: true);
        var rails = new TownRailTraffic(town, new TownRandom(5));
        var train = rails.Vehicles.Single(vehicle => vehicle.Kind == TownRailKind.Train);
        var level = train.Line.Crossings[0];
        while (rails.LightOf(level) != TownCrossingLight.Red)
        {
            rails.Step(Step, []);
        }

        var rules = new DrivingRules(town, true);
        Cross(rules, rails, level);
        Assert.That(rules.Faults.Select(fault => fault.Kind), Does.Contain(DrivingFault.Railway));

        // A tram a few seconds from a crossing of its line.
        TownRailCrossing? crossing = null;
        while (crossing is null)
        {
            rails.Step(Step, []);
            crossing = town.RailCrossings.FirstOrDefault(c => c.Line.Kind == TownRailKind.Tram && rails.TramComing(c, 3.5f) is { Seconds: > 2.5f });
        }

        var other = new DrivingRules(town, true);
        Cross(other, rails, crossing);
        Assert.That(other.Faults.Select(fault => fault.Kind), Does.Contain(DrivingFault.Tram));
    }

    // A car driving over a crossing along its street.
    private static void Cross(DrivingRules rules, TownRailTraffic rails, TownRailCrossing crossing)
    {
        var heading = crossing.Road;
        var start = crossing.Point - heading * 20f + TownMap.RightOf(heading) * TownMap.Lane;
        for (var k = 0; k < 60 * 3; k++)
        {
            rules.Watch(new DrivingState(start + heading * (k * 10f * Step), heading, 10f, 0, 4.3f, 1.8f), [], k * Step, Step, null, rails: rails);
        }
    }

    [Test]
    public void TheTrafficStopsBeforeAClosedLevelCrossing()
    {
        var town = new TownMap(3, TownLayout.Varied, rails: true);
        var rails = new TownRailTraffic(town, new TownRandom(5));
        var crossing = town.RailCrossings.First(c => c.Line.Kind == TownRailKind.Train);
        var heading = crossing.Road;
        var before = crossing.Point - heading * 30f;

        Assert.That(rails.StopAhead(before, heading), Is.Null, "open");
        var train = rails.Vehicles.Single(vehicle => vehicle.Kind == TownRailKind.Train);
        while (rails.LightOf(crossing) != TownCrossingLight.Red)
        {
            rails.Step(Step, []);
        }

        Assert.Multiple(() =>
        {
            Assert.That(train.Active, Is.True);
            Assert.That(rails.StopAhead(before, heading), Is.EqualTo(30f - crossing.StopLine).Within(0.1f));
            Assert.That(rails.StopAhead(before, -heading), Is.Null, "not for a car driving away from it");
        });
    }

    [Test]
    public void AHitByATrainRevokesTheLicence()
    {
        var rules = new DrivingRules(new TownMap(1), true);

        rules.HitByTrain(1f);

        Assert.That(rules.Failed, Is.True);
    }

    [Test]
    public void TheDrivingGameHasTramsAndTrainsInItsTown()
    {
        var game = new DrivingGameEngine(new FakeGameContext(), 3, 8, TownLayout.Varied) { RealTime = false };

        for (var k = 0; k < 60; k++)
        {
            game.GameMoment();
        }

        Assert.Multiple(() =>
        {
            Assert.That(game.Town.RailLines, Has.Count.EqualTo(2));
            Assert.That(game.Rails.Active.Count(vehicle => vehicle.Kind == TownRailKind.Tram), Is.EqualTo(4));
            Assert.That(game.Moment.Vehicles.Count(vehicle => vehicle.Kind == TownVehicleKind.Tram), Is.EqualTo(12));
            Assert.That(TownScenery.SignsOf(game.Town).Count(sign => sign.Kind == TownSignKind.LevelCrossing), Is.EqualTo(4));
            Assert.That(TownScenery.SignsOf(game.Town).Count(sign => sign.Kind == TownSignKind.TramWarning), Is.EqualTo(2 * game.Town.RailLines[0].Crossings.Count));
        });
    }
}

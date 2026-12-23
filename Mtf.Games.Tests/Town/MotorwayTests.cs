using Mtf.Games.Driving;
using Mtf.Games.Town;
using System.Numerics;

namespace Mtf.Games.Tests.Town;

public sealed class MotorwayTests
{
    private const float Step = 1f / 60f;

    [Test]
    public void TheMainRoadRunsOutOfTheTownToTheLinkRoad()
    {
        var town = new TownMap(2);
        var highway = town.Streets.Where(street => street.Highway).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(highway.All(street => street.Limit == TownMap.HighwayLimit), Is.True);
            Assert.That(town.LinkEnd.ArmCount, Is.EqualTo(1));
            Assert.That(town.IsOnRoad(highway[3].Middle), Is.True);
            Assert.That(town.IsOnPavement(highway[3].Middle + new Vector2(0f, TownMap.Road / 2f + 1f)), Is.False);
        });
    }

    [TestCase(10f, 5f)]
    [TestCase(1700f, 6f)]
    [TestCase(3500f, -6f)]
    [TestCase(5000f, 2f)]
    public void APlaceOfTheRingComesBackFromItsFrame(float s, float d)
    {
        var motorway = new TownMap(1).Motorway;

        var point = motorway.PointAt(s, d).Position;
        var (back, across) = motorway.FrameOf(point);

        Assert.Multiple(() =>
        {
            Assert.That(back, Is.EqualTo(s).Within(0.05f));
            Assert.That(across, Is.EqualTo(d).Within(0.05f));
        });
    }

    [Test]
    public void TheRampsJoinTheLinkRoadAndTheRing()
    {
        var town = new TownMap(1);
        var motorway = town.Motorway;
        var exit = motorway.PlaceOf(motorway.ExitRamp[40], Vector2.Normalize(motorway.ExitRamp[41] - motorway.ExitRamp[39]));
        var lane = motorway.PlaceOf(motorway.PointAt(100f, TownMotorway.RightLane).Position, motorway.PointAt(100f, 0f).Heading);
        var against = motorway.PlaceOf(motorway.PointAt(100f, -TownMotorway.RightLane).Position, motorway.PointAt(100f, 0f).Heading);

        Assert.Multiple(() =>
        {
            Assert.That(Vector2.Distance(motorway.ExitRamp[^1], town.LinkEnd.Position), Is.LessThan(3f));
            Assert.That(Vector2.Distance(motorway.EntryRamp[0], town.LinkEnd.Position), Is.LessThan(3f));
            Assert.That(exit?.Part, Is.EqualTo(TownMotorwayPart.Exit));
            Assert.That(lane?.Lane, Is.EqualTo(TownMotorwayLane.Right));
            Assert.That(lane?.Along, Is.EqualTo(1f).Within(0.01f));
            Assert.That(against?.Lane, Is.EqualTo(TownMotorwayLane.Inner));
            Assert.That(against?.Along, Is.EqualTo(-1f).Within(0.01f));
            Assert.That(town.IsOnRoad(motorway.PointAt(2000f, TownMotorway.LeftLane).Position), Is.True);
        });
    }

    [Test]
    public void TheMotorwayTrafficFlowsWithoutRunningIntoEachOther()
    {
        var motorway = new TownMap(4).Motorway;
        var traffic = new TownMotorwayTraffic(motorway, new TownRandom(9));
        var start = traffic.Cars.Select(car => car.S).ToList();

        for (var k = 0; k < 60 * 60; k++)
        {
            traffic.Step(Step);
        }

        var overlaps = 0;
        foreach (var a in traffic.Cars)
        {
            foreach (var b in traffic.Cars.Where(b => b.Id > a.Id && b.Way == a.Way && MathF.Abs(b.D - a.D) < 1.5f))
            {
                var gap = MathF.Min(motorway.Ahead(a.S, b.S), motorway.Ahead(b.S, a.S));
                if (gap < (a.Length + b.Length) / 2f)
                {
                    overlaps++;
                }
            }
        }

        Assert.Multiple(() =>
        {
            Assert.That(traffic.Cars.Average(car => car.Speed), Is.GreaterThan(20f));
            Assert.That(overlaps, Is.Zero);
            Assert.That(traffic.Cars.Select((car, i) => motorway.Ahead(start[i], car.S)).All(moved => moved > 0f), Is.True);
        });
    }

    [Test]
    public void DrivingAgainstTheCarriagewayIsAGhostDriversFault()
    {
        var town = new TownMap(1);
        var rules = new DrivingRules(town, false);
        var place = town.Motorway.PointAt(800f, TownMotorway.RightLane);

        for (var k = 0; k < 10; k++)
        {
            rules.Watch(new DrivingState(place.Position - place.Heading * (k * 0.5f), -place.Heading, 20f, 0, 4.3f, 1.8f), [], k * Step, Step, null);
        }

        Assert.That(rules.Faults.Select(fault => fault.Kind), Does.Contain(DrivingFault.Ghost));
    }

    [Test]
    public void TheHardShoulderIsNoLane()
    {
        var town = new TownMap(1);
        var rules = new DrivingRules(town, false);

        for (var k = 0; k < 90; k++)
        {
            var place = town.Motorway.PointAt(800f + k * 0.4f, TownMotorway.Edge + 1.2f);
            rules.Watch(new DrivingState(place.Position, place.Heading, 25f, 0, 4.3f, 1.8f), [], k * Step, Step, null);
        }

        Assert.That(rules.Faults.Select(fault => fault.Kind), Does.Contain(DrivingFault.Shoulder));
    }
}

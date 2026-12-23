using Mtf.Games.Driving;
using Mtf.Games.Town;

namespace Mtf.Games.Tests.Town;

public sealed class BusTests
{
    private const float Step = 1f / 60f;

    [Test]
    public void TwoBusesCircleTheEdgeAndStopAtTheirBays()
    {
        var town = new TownMap(3);
        var traffic = new TownTraffic(town, 20, new TownRandom(3 * 31 + 7));
        var buses = traffic.Cars.Where(car => car.Bus).ToList();
        var stood = false;
        var departed = false;
        var signalled = false;

        for (var k = 0; k < 60 * 120; k++)
        {
            traffic.Step(Step, [], []);
            stood |= buses.Any(bus => bus.Dwell > 1f);
            departed |= buses.Any(bus => bus.Depart);
            signalled |= buses.Any(bus => bus.Leaving && bus.Indicator == -1);
        }

        Assert.Multiple(() =>
        {
            Assert.That(buses, Has.Count.EqualTo(2));
            Assert.That(buses.All(bus => bus.Street.Perimeter), Is.True);
            Assert.That(stood, Is.True);
            Assert.That(signalled, Is.True);
            Assert.That(departed, Is.True);
        });
    }

    [Test]
    public void BusBaysArePavedRoad()
    {
        var town = new TownMap(1);
        var street = town.Streets.First(s => s.Stop != 0);

        Assert.Multiple(() =>
        {
            Assert.That(town.IsOnBusBay(TownMap.BayOf(street).Position), Is.True);
            Assert.That(town.IsOnRoad(TownMap.BayOf(street).Position), Is.True);
            Assert.That(town.IsOnBusBay(street.Middle), Is.False);
        });
    }

    [Test]
    public void PassingABusThatSignalsToPullOutIsAFault()
    {
        var town = new TownMap(3);
        var traffic = new TownTraffic(town, 2, new TownRandom(1));
        var bus = traffic.Cars.First(car => car.Bus);
        for (var k = 0; k < 60 * 60 && !bus.Leaving; k++)
        {
            traffic.Step(Step, [], []);
        }

        Assert.That(bus.Leaving, Is.True);
        var lane = TownPath.Along(bus.Lane, bus.Distance);
        var rules = new DrivingRules(town, false);
        var behind = lane.Position - lane.Heading * 25f;
        rules.Watch(new DrivingState(behind, lane.Heading, 5f, 0, 4.3f, 1.8f), [], 0f, Step, null, [bus]);
        var waited = rules.BusAhead;
        var beside = lane.Position - lane.Heading * 2f;
        rules.Watch(new DrivingState(beside, lane.Heading, 5f, 0, 4.3f, 1.8f), [], Step, Step, null, [bus]);

        Assert.Multiple(() =>
        {
            Assert.That(waited, Is.True, "the bus ahead was signalling");
            Assert.That(rules.Faults.Select(fault => fault.Kind), Does.Contain(DrivingFault.Bus));
        });
    }
}

using Mtf.Games.Town;
using System.Numerics;

namespace Mtf.Games.Tests.Town;

public sealed class TownTests
{
    [Test]
    public void TheSameSeedGivesTheSameTown()
    {
        var a = new TownMap(7);
        var b = new TownMap(7);

        Assert.Multiple(() =>
        {
            Assert.That(a.MainAlongX, Is.EqualTo(b.MainAlongX));
            Assert.That(a.MainLine, Is.EqualTo(b.MainLine));
            Assert.That(a.Ring.ToString(), Is.EqualTo(b.Ring.ToString()));
            Assert.That(a.Lit?.ToString(), Is.EqualTo(b.Lit?.ToString()));
            Assert.That(a.School.Middle, Is.EqualTo(b.School.Middle));
            Assert.That(a.Lots.Select(lot => lot.House?.Width), Is.EqualTo(b.Lots.Select(lot => lot.House?.Width)));
        });
    }

    [TestCase(1)]
    [TestCase(2)]
    [TestCase(3)]
    [TestCase(42)]
    public void EveryTownHasItsPlaces(int seed)
    {
        var town = new TownMap(seed);

        Assert.Multiple(() =>
        {
            Assert.That(town.Junctions.Count(j => !j.Highway), Is.EqualTo(TownMap.Grid * TownMap.Grid));
            Assert.That(town.Streets.Count(s => !s.Highway), Is.EqualTo(2 * TownMap.Grid * (TownMap.Grid - 1)));
            Assert.That(town.Streets.Count(s => s.Highway), Is.EqualTo(2 * TownMap.Out + 2));
            Assert.That(town.Streets.Count(s => s.Link), Is.EqualTo(1));
            Assert.That(town.Junctions.Count(j => j.Lights), Is.EqualTo(1));
            Assert.That(town.Junctions.Count(j => j.Round), Is.EqualTo(1));
            Assert.That(town.Streets.Count(s => s.School), Is.EqualTo(1));
            Assert.That(town.Streets.Count(s => s.OneWay != 0), Is.EqualTo(1));
            Assert.That(town.Streets.Count(s => s.NoOvertaking), Is.EqualTo(1));
            Assert.That(town.Junctions.Count(j => j.Arms.Any(j.NoLeftTurn)), Is.EqualTo(1));
            Assert.That(town.Lots, Has.Count.EqualTo(25 * 4 - 1));
            Assert.That(town.Junctions.Any(j => j.Arms.Any(arm => j.ControlOf(arm) == TownControl.Main)), Is.True);
        });
    }

    [Test]
    public void ALaneRunsOnTheRightOfItsStreet()
    {
        var town = new TownMap(1);
        var from = town.JunctionAt(0, 0)!;
        var to = town.JunctionAt(1, 0)!;

        var lane = TownMap.LaneOf(from, to, 1);

        // Eastward: the right hand side is the south, +z.
        Assert.Multiple(() =>
        {
            Assert.That(lane[0].Y, Is.EqualTo(TownMap.Lane).Within(1e-4));
            Assert.That(lane[0].X, Is.EqualTo(TownMap.Box).Within(1e-4));
            Assert.That(lane[1].X, Is.EqualTo(TownMap.Block - TownMap.Box).Within(1e-4));
        });
    }

    [Test]
    public void PlaceOfFindsTheCrossroadsAhead()
    {
        var town = new TownMap(1);
        var junction = town.JunctionAt(2, 2)!;
        var heading = TownMap.GridInbound(0);
        var position = junction.Position + new Vector2(TownMap.Lane, 30f);

        var place = town.PlaceOf(position, heading);

        Assert.That(place, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(place!.Junction, Is.SameAs(junction.Round ? place.Junction : junction));
            Assert.That(place.Arm, Is.EqualTo(0));
            Assert.That(place.Side, Is.EqualTo(-TownMap.Lane).Within(1e-4));
        });
    }

    // A crossroads of four arms of the grid: 0 south, 1 east, 2 north, 3 west.
    private static TownJunction Cross() => new TownMap(1).Junctions.First(j => j.ArmCount == 4 && !j.Round && !j.Highway);

    [Test]
    public void TheRuleOfTheRightHand()
    {
        var junction = Cross();
        var controls = new[] { TownControl.None, TownControl.None, TownControl.None, TownControl.None };
        var fromSouth = new TownMove(0, 2);
        var fromEast = new TownMove(1, 3);

        Assert.Multiple(() =>
        {
            Assert.That(TownPriority.Clash(junction, fromSouth, fromEast), Is.True);
            Assert.That(TownPriority.GivesWay(junction, fromSouth, fromEast, controls), Is.True);
            Assert.That(TownPriority.GivesWay(junction, fromEast, fromSouth, controls), Is.False);
        });
    }

    [Test]
    public void TheMainRoadGoesFirstAndALeftTurnLetsTheOncomingCarPass()
    {
        var junction = Cross();
        var controls = new[] { TownControl.Yield, TownControl.Main, TownControl.Yield, TownControl.Main };
        var side = new TownMove(0, 2);
        var main = new TownMove(3, 1);
        var left = new TownMove(1, junction.ExitOf(1, TownTurn.Left));
        var oncoming = new TownMove(3, 1);

        Assert.Multiple(() =>
        {
            Assert.That(left.Exit, Is.EqualTo(0));
            Assert.That(TownPriority.GivesWay(junction, side, main, controls), Is.True);
            Assert.That(TownPriority.GivesWay(junction, main, side, controls), Is.False);
            Assert.That(TownPriority.GivesWay(junction, left, oncoming, controls), Is.True);
        });
    }

    [Test]
    public void FourCarsFromTheRightOfEachOtherAreADeadlock()
    {
        var junction = Cross();
        var controls = new[] { TownControl.None, TownControl.None, TownControl.None, TownControl.None };
        var cars = Enumerable.Range(0, 4).Select(arm => new TownMove(arm, (arm + 2) % 4)).ToList();

        Assert.That(TownPriority.Order(junction, cars, controls), Is.Null);
    }

    [Test]
    public void TheRoundaboutIsDrivenAnticlockwise()
    {
        var town = new TownMap(1);
        var path = TownMap.CrossingOf(town.Ring, 0, TownTurn.Right);
        var middle = path[path.Length / 2];

        // From the south arm a right turn leaves by the east arm, round the south-east quarter.
        Assert.Multiple(() =>
        {
            Assert.That(middle.X, Is.GreaterThan(town.Ring.X));
            Assert.That(middle.Y, Is.GreaterThan(town.Ring.Z));
            Assert.That(path[^1].X, Is.GreaterThan(town.Ring.X + TownMap.RingRadius));
        });
    }

    [Test]
    public void TheTrafficKeepsMoving()
    {
        var town = new TownMap(3);
        var traffic = new TownTraffic(town, 20, new TownRandom(3 * 31 + 7));
        var start = traffic.Cars.Select(car => car.Junction).ToList();
        var moved = new HashSet<int>();

        for (var step = 0; step < 60 * 120; step++)
        {
            traffic.Step(1f / 60f, [], []);
            for (var i = 0; i < traffic.Cars.Count; i++)
            {
                if (traffic.Cars[i].Junction != start[i])
                {
                    moved.Add(i);
                }
            }
        }

        Assert.That(moved, Has.Count.GreaterThanOrEqualTo(traffic.Cars.Count * 8 / 10));
    }

    [Test]
    public void AVehicleStopsAtAHouse()
    {
        var town = new TownMap(1);
        var house = town.Lots.First(lot => lot.House is not null).House!;
        var world = new TownWorld(town, [house], []);
        var car = new TownVehicle(TownVehicleSpec.Car, new TownPose(new Vector2(house.X - house.Width / 2f - 6f, house.Z), Vector2.UnitX));

        for (var step = 0; step < 300; step++)
        {
            car.Drive(1f / 60f, 1f, 0f, 0f, false, world);
        }

        Assert.That(car.Position.X, Is.LessThan(house.X - house.Width / 2f));
    }

    [Test]
    public void TheBrakePressedAtAStandstillBacksTheCar()
    {
        var town = new TownMap(1);
        var world = new TownWorld(town, [], []);
        var car = new TownVehicle(TownVehicleSpec.Car, new TownPose(new Vector2(TownMap.Block / 2f, TownMap.Lane), Vector2.UnitX));

        car.Drive(1f / 60f, 0f, 1f, 0f, true, world);
        for (var step = 0; step < 60; step++)
        {
            car.Drive(1f / 60f, 0f, 1f, 0f, false, world);
        }

        Assert.Multiple(() =>
        {
            Assert.That(car.Reversing, Is.True);
            Assert.That(car.Speed, Is.LessThan(0f));
        });
    }
}

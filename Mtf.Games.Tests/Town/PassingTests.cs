using Mtf.Games.Town;
using System.Numerics;

namespace Mtf.Games.Tests.Town;

/// <summary>The traffic going round a vehicle standing in its lane (KRESZ: kikerülés), or waiting behind it.</summary>
public sealed class PassingTests
{
    private const float Step = 1f / 60f;

    private static readonly TownMap[] Towns = [.. Enumerable.Range(1, 7).Select(seed => new TownMap(seed))];

    // One car of the traffic near the start of a long lane (a plain one, or the one with the solid centre line), and a
    // place 18 m ahead of it in its lane.
    private static (TownTraffic Traffic, TownTrafficCar Car, TownPose Ahead) OneCar(bool solidLine = false)
    {
        for (var seed = 1; seed < 20_000; seed++)
        {
            var traffic = new TownTraffic(Towns[seed % Towns.Length], 1, new TownRandom((uint)seed), buses: false);
            var car = traffic.Cars[0];
            var street = car.Street;
            if (street.NoOvertaking != solidLine || street.School || street.Highway || car.Junction.Round || car.Distance > 20f || TownPath.Length(car.Lane) < 70f)
            {
                continue;
            }

            return (traffic, car, TownPath.Along(car.Lane, car.Distance + 18f));
        }

        throw new InvalidOperationException("No car on a plain lane.");
    }

    [TestCase(false, false)]
    [TestCase(true, false)]
    [TestCase(true, true)]
    public void ACarGoesRoundAVehicleStandingInItsLane(bool hazard, bool solidLine)
    {
        var (traffic, car, ahead) = OneCar(solidLine);
        var standing = new TownObstacle(ahead.Position, ahead.Heading, 4.5f, 1.8f, false, 10f, hazard);
        var lane = car.Lane;
        var widest = 0f;
        var left = false;
        var past = false;

        for (var k = 0; k < 60 * 20; k++)
        {
            traffic.Step(Step, [], [standing]);
            widest = MathF.Max(widest, car.Swerve);
            left |= car.Indicator < 0 && car.Passing is not null;
            past |= ReferenceEquals(car.Lane, lane) && car.Passing is null && Vector2.Dot(car.Pose.Position - ahead.Position, ahead.Heading) > 4f;
        }

        Assert.Multiple(() =>
        {
            Assert.That(widest, Is.GreaterThan(3.5f));
            Assert.That(left, Is.True);
            Assert.That(past, Is.True);
        });
    }

    [Test]
    public void ACarWaitsBehindAVehicleThatHasJustStoppedAndSoundsItsHorn()
    {
        var (traffic, car, ahead) = OneCar();
        var standing = new TownObstacle(ahead.Position, ahead.Heading, 4.5f, 1.8f, false, 2f);
        var honked = 0;
        var flashed = false;

        for (var k = 0; k < 60 * 15; k++)
        {
            traffic.Step(Step, [], [standing]);
            honked += car.Honks ? 1 : 0;
            flashed |= car.Flash;
        }

        Assert.Multiple(() =>
        {
            Assert.That(car.Passing, Is.Null);
            Assert.That(Vector2.Dot(car.Pose.Position - ahead.Position, ahead.Heading), Is.LessThan(-4f));
            Assert.That(flashed, Is.True);
            Assert.That(honked, Is.GreaterThanOrEqualTo(1));
        });
    }

    [Test]
    public void ACarDoesNotCrossASolidLineToGoRoundACarWithoutHazardLights()
    {
        var (traffic, car, ahead) = OneCar(solidLine: true);
        var standing = new TownObstacle(ahead.Position, ahead.Heading, 4.5f, 1.8f, false, 10f);

        for (var k = 0; k < 60 * 10; k++)
        {
            traffic.Step(Step, [], [standing]);
            Assert.That(car.Passing, Is.Null);
        }
    }

    [Test]
    public void ACarDoesNotGoRoundWithOncomingTraffic()
    {
        var (traffic, car, ahead) = OneCar();
        var standing = new TownObstacle(ahead.Position, ahead.Heading, 4.5f, 1.8f, false, 10f, true);
        var oncoming = new TownObstacle(ahead.Position + ahead.Heading * 30f - TownMap.RightOf(ahead.Heading) * (2f * TownMap.Lane), -ahead.Heading, 4.5f, 1.8f, true);

        for (var k = 0; k < 60 * 10; k++)
        {
            traffic.Step(Step, [], [standing, oncoming]);
            Assert.That(car.Passing, Is.Null);
        }
    }
}

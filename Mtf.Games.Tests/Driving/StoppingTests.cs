using Mtf.Games.Driving;
using Mtf.Games.Tests.Fakes;
using Mtf.Games.Town;
using System.Numerics;

namespace Mtf.Games.Tests.Driving;

/// <summary>Stopping by KRESZ: in the lane only for the traffic, at the edge where it is allowed, and the zebra.</summary>
public sealed class StoppingTests
{
    private const float Step = 1f / 60f;
    private const float Length = 4.3f;
    private const float Width = 1.8f;

    // A street of a town with nothing special on it: no stop, no school, no solid line, two-way.
    private static (TownMap Town, IReadOnlyList<Vector2> Lane) PlainStreet()
    {
        var town = new TownMap(1);
        var street = town.Streets.First(s => !s.Highway && !s.Link && !s.NoOvertaking && !s.School && s.OneWay == 0 && s.Stop == 0 &&
            !s.From.Round && !s.To.Round && !s.From.Highway && !s.To.Highway);
        return (town, TownMap.LaneOf(street.From, street.To, street.Arm));
    }

    // The car drives up to a place, then stands there for some seconds.
    private static DrivingRules StandAt(TownMap town, TownPose pose, float seconds, int signal = 0)
    {
        var rules = new DrivingRules(town, true);
        rules.Watch(new DrivingState(pose.Position, pose.Heading, 5f, signal, Length, Width), [], 0f, Step, null);
        for (var k = 1; k <= seconds * 60f; k++)
        {
            rules.Watch(new DrivingState(pose.Position, pose.Heading, 0f, signal, Length, Width), [], k * Step, Step, null);
        }

        return rules;
    }

    [Test]
    public void StandingInTheLaneForNoReasonHoldsUpTheTraffic()
    {
        var (town, lane) = PlainStreet();
        var rules = StandAt(town, TownPath.Along(lane, TownPath.Length(lane) / 2f), 6f);

        Assert.That(rules.Faults.Select(fault => fault.Kind), Is.EqualTo(new[] { DrivingFault.Obstruct }));
    }

    [Test]
    public void WaitingBeforeTheCrossroadsIsNoFault()
    {
        var (town, lane) = PlainStreet();
        var rules = StandAt(town, TownPath.Along(lane, TownPath.Length(lane) - 10f), 8f);

        Assert.That(rules.Faults, Is.Empty);
    }

    [Test]
    public void StoppingAtTheRightEdgeIsAllowed()
    {
        var (town, lane) = PlainStreet();
        var pose = TownPath.Along(lane, TownPath.Length(lane) / 2f);
        var rules = StandAt(town, pose with { Position = pose.Position + TownMap.RightOf(pose.Heading) * 1f }, 8f);

        Assert.Multiple(() =>
        {
            Assert.That(rules.Faults, Is.Empty);
            Assert.That(rules.StopHint, Does.StartWith("Stopped at the right edge"));
        });
    }

    [Test]
    public void StoppingAtTheEdgeNearACrossroadsIsForbidden()
    {
        var (town, lane) = PlainStreet();
        var pose = TownPath.Along(lane, TownPath.Length(lane) - 4f);
        var rules = StandAt(town, pose with { Position = pose.Position + TownMap.RightOf(pose.Heading) * 1f }, 4f);

        Assert.That(rules.Faults.Select(fault => fault.Kind), Is.EqualTo(new[] { DrivingFault.NoStopping }));
        Assert.That(rules.Faults[0].Text, Does.Contain("within 5 m of a crossroads"));
    }

    [TestCase(0, true)]
    [TestCase(-1, false)]
    public void PullingOutFromTheEdgeIsSignalledLeft(int signal, bool fault)
    {
        var (town, lane) = PlainStreet();
        var pose = TownPath.Along(lane, TownPath.Length(lane) / 2f);
        var right = TownMap.RightOf(pose.Heading);
        var rules = StandAt(town, pose with { Position = pose.Position + right * 1f }, 3f, signal);
        var cancelled = false;

        for (var k = 0; k < 60; k++)
        {
            var position = pose.Position + right * (1f - k / 50f) + pose.Heading * (k * 0.05f);
            rules.Watch(new DrivingState(position, pose.Heading, 3f, signal, Length, Width), [], 4f + k * Step, Step, null);
            cancelled |= rules.CancelSignal;
        }

        Assert.Multiple(() =>
        {
            Assert.That(rules.Faults.Any(f => f.Kind == DrivingFault.PullOut), Is.EqualTo(fault));
            Assert.That(cancelled, Is.EqualTo(!fault));
        });
    }

    [Test]
    public void AWalkerPastTheLaneLetsTheCarGo()
    {
        var town = new TownMap(1);
        var zebra = new TownCrossing(town);
        var random = new TownRandom(5);
        TownWalker? walker = null;
        for (var k = 0; k < 60 * 120 && walker is null; k++)
        {
            zebra.Step(Step, random);
            if (zebra.Walkers.Count == 1 && zebra.Walkers[0] is { } only && only.Way * only.Across is > 1.5f and < 3.5f)
            {
                walker = only;
            }
        }

        Assert.That(walker, Is.Not.Null);
        Vector2 Car(float across) => zebra.Position - zebra.Along * 12f + zebra.Across * across;

        Assert.Multiple(() =>
        {
            // In the half it came from the car may go; in the half it walks into it gives way.
            Assert.That(zebra.Blocked, Is.True);
            Assert.That(zebra.BlockedFor(Car(-walker!.Way * TownMap.Lane), Width), Is.False);
            Assert.That(zebra.BlockedFor(Car(walker.Way * TownMap.Lane), Width), Is.True);
        });
    }

    [Test]
    public void HTurnsTheHazardLightsOnAndOff()
    {
        var context = new FakeGameContext { ScreenWidth = 640, ScreenHeight = 480, MaxButtonStateReads = 10_000 };
        var game = new DrivingGameEngine(context, seed: 2, trafficCars: 0);
        var seen = new List<bool>();

        for (var press = 0; press < 2; press++)
        {
            context.ButtonStateQueue.Enqueue(new KeyStates('H'));
            context.ButtonStateQueue.Enqueue(new KeyStates('H'));
            game.GameMoment();
            context.ButtonStateQueue.Enqueue(new KeyStates(' '));
            context.ButtonStateQueue.Enqueue(new KeyStates(' '));
            game.GameMoment();
            seen.Add(game.Hazard);
        }

        Assert.That(seen, Is.EqualTo(new[] { true, false }));
    }

    private sealed class KeyStates(char key) : Mtf.Games.Interfaces.IButtonStates, Mtf.Games.Interfaces.IKeyButtonStates
    {
        public bool IsUpButtonPressed() => false;

        public bool IsCenterButtonPressed() => false;

        public bool IsDownButtonPressed() => false;

        public bool IsRightButtonPressed() => false;

        public bool IsLeftButtonPressed() => false;

        public bool IsBackButtonPressed() => false;

        public bool IsAnyButtonPressed() => key != ' ';

        public bool IsKeyPressed(char letter) => char.ToUpperInvariant(letter) == key;
    }
}

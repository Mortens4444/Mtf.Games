using Mtf.Games.Driving;
using Mtf.Games.Tests.Fakes;
using Mtf.Games.Town;
using System.Numerics;

namespace Mtf.Games.Tests.Driving;

public sealed class DrivingTests
{
    private const float Step = 1f / 60f;

    [Test]
    public void SpeedingOnAStreetIsAFault()
    {
        var town = new TownMap(1);
        var rules = new DrivingRules(town, true);
        var lane = TownMap.LaneOf(town.JunctionAt(0, 1)!, town.JunctionAt(0, 2)!, 0);
        var heading = Vector2.Normalize(lane[1] - lane[0]);

        for (var k = 0; k < 120; k++)
        {
            var position = lane[0] + heading * (5f + k * 0.25f);
            rules.Watch(new DrivingState(position, heading, 25f, 0, 4.3f, 1.8f), [], k * Step, Step, null);
        }

        Assert.That(rules.Faults.Select(fault => fault.Kind), Does.Contain(DrivingFault.Speed));
    }

    [Test]
    public void DrivingOverARedLineIsAFault()
    {
        var town = Enumerable.Range(1, 20).Select(seed => new TownMap(seed)).First(t => t.Lit is not null);
        var lit = town.Lit!;
        var rules = new DrivingRules(town, false);

        // The time the arm 0 is red: its axis is not the green one.
        var time = 0f;
        while (TownMap.LightOf(lit, 0, time) != TownLight.Red)
        {
            time += 1f;
        }

        var heading = TownMap.GridInbound(0);
        for (var k = 0; k < 60; k++)
        {
            var position = lit.Position + new Vector2(TownMap.Lane, TownMap.Box + 6f - k * 0.2f);
            rules.Watch(new DrivingState(position, heading, 5f, 0, 4.3f, 1.8f), [], time + k * Step, Step, null);
        }

        Assert.That(rules.Faults.Select(fault => fault.Kind), Does.Contain(DrivingFault.Red));
    }

    [Test]
    public void EnoughPenaltyPointsRevokeTheLicence()
    {
        var town = new TownMap(1);
        var rules = new DrivingRules(town, true);

        for (var k = 0; k < 4; k++)
        {
            rules.Crashed(k * 3f);
        }

        Assert.Multiple(() =>
        {
            Assert.That(rules.Points, Is.EqualTo(DrivingRules.MaxPoints + 2));
            Assert.That(rules.Failed, Is.True);
        });
    }

    [Test]
    public void TheTasksEndInTheCarPark()
    {
        var town = new TownMap(5);
        var tasks = DrivingTask.Of(town, new TownCrossing(town));

        Assert.Multiple(() =>
        {
            Assert.That(tasks, Has.Count.GreaterThanOrEqualTo(6));
            Assert.That(tasks[^1].Park, Is.True);
        });
    }

    [Test]
    public void VChangesTheViewAndEveryViewDraws()
    {
        var context = new FakeGameContext { ScreenWidth = 640, ScreenHeight = 480, MaxButtonStateReads = 10_000 };
        var game = new DrivingGameEngine(context, seed: 2) { View = TownCamera.NorthUp };
        var seen = new List<TownCamera>();

        for (var press = 0; press < 4; press++)
        {
            context.ButtonStateQueue.Enqueue(new KeyStates('V'));
            context.ButtonStateQueue.Enqueue(new KeyStates('V'));
            game.GameMoment();
            context.Drawn.Clear();
            for (var moment = 0; moment < 20; moment++)
            {
                context.ButtonStateQueue.Enqueue(new KeyStates(' ', up: true));
                context.ButtonStateQueue.Enqueue(new KeyStates(' ', up: true));
                game.GameMoment();
            }

            seen.Add(game.View);
            Assert.That(context.Drawn, Is.Not.Empty);
        }

        Assert.That(seen, Is.EqualTo(new[] { TownCamera.HeadingUp, TownCamera.Overview, TownCamera.Inside, TownCamera.NorthUp }));
    }

    [TestCase(160, 100)]
    [TestCase(1200, 900)]
    public void TheGameRunsAndDraws(int width, int height)
    {
        var context = new FakeGameContext { ScreenWidth = width, ScreenHeight = height, MaxButtonStateReads = 10_000 };
        context.DefaultButtonStates = new FakeButtonStates { Up = true };
        var game = new DrivingGameEngine(context, seed: 4);
        var start = game.Car.Position;

        for (var moment = 0; moment < 200 && game.IsInGame; moment++)
        {
            game.GameMoment();
        }

        Assert.Multiple(() =>
        {
            Assert.That(Vector2.Distance(game.Car.Position, start), Is.GreaterThan(10f));
            Assert.That(context.Drawn, Is.Not.Empty);
            Assert.That(game.GameTime, Is.GreaterThan(1f));
        });
    }

    // The buttons of a moment with one letter key down, and up held or not.
    private sealed class KeyStates(char key, bool up = false) : Mtf.Games.Interfaces.IButtonStates, Mtf.Games.Interfaces.IKeyButtonStates
    {
        public bool IsUpButtonPressed() => up;

        public bool IsCenterButtonPressed() => false;

        public bool IsDownButtonPressed() => false;

        public bool IsRightButtonPressed() => false;

        public bool IsLeftButtonPressed() => false;

        public bool IsBackButtonPressed() => false;

        public bool IsAnyButtonPressed() => up || key != ' ';

        public bool IsKeyPressed(char letter) => char.ToUpperInvariant(letter) == key;
    }
}

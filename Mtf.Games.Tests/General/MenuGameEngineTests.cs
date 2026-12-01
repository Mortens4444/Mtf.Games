using Mtf.Drawing.Interfaces;
using Mtf.Drawing.Render;
using Mtf.Games.Airwolf;
using Mtf.Games.Arkanoid;
using Mtf.Games.General;
using Mtf.Games.Interfaces;
using Mtf.Games.Tests.Fakes;
using System.Drawing;

namespace Mtf.Games.Tests.General;

[TestFixture]
public class MenuGameEngineTests
{
    private static readonly FakeButtonStates None = new();
    private static readonly FakeButtonStates Up = new() { Up = true };
    private static readonly FakeButtonStates Down = new() { Down = true };
    private static readonly FakeButtonStates Center = new() { Center = true };
    private static readonly FakeButtonStates Secondary = new() { Secondary = true };
    private static readonly FakeButtonStates Back = new() { Back = true };

    private static readonly string[] Credits = ["First credit", "Second credit"];

    private static FakeGameContext CreateContext()
    {
        return new FakeGameContext
        {
            ScreenWidth = 178,
            ScreenHeight = 128,
            MaxButtonStateReads = int.MaxValue
        };
    }

    // For the tests that run the game loop: a loop that does not end fails the test instead of hanging it.
    private static FakeGameContext CreateGuardedContext()
    {
        return new FakeGameContext
        {
            ScreenWidth = 178,
            ScreenHeight = 128,
            MaxButtonStateReads = 1000
        };
    }

    private static bool IsInside(IPrimitive primitive, int width, int height)
    {
        static bool IsPointInside(PointF point, int width, int height) =>
            point.X >= 0 && point.Y >= 0 && point.X <= width - 1 && point.Y <= height - 1;

        return primitive switch
        {
            RectanglePrimitive rectangle => rectangle.Rect.X >= 0 && rectangle.Rect.Y >= 0 &&
                rectangle.Rect.Width >= 1 && rectangle.Rect.Height >= 1 &&
                rectangle.Rect.X + rectangle.Rect.Width <= width &&
                rectangle.Rect.Y + rectangle.Rect.Height <= height,
            CirclePrimitive circle => circle.Radius >= 1 && IsPointInside(circle.Center, width, height),
            LinePrimitive line => IsPointInside(line.Line.A, width, height) && IsPointInside(line.Line.B, width, height),
            TextPrimitive text => IsPointInside(text.Layout.Position, width, height),
            _ => false
        };
    }

    private static MenuGameEngine CreateMenu(FakeGameContext context, Func<IGameContext, GameEngineBase> createGame)
    {
        return new MenuGameEngine(context, "TITLE", createGame, Credits);
    }

    // Plays one game moment with the given buttons and returns the texts that were drawn in it.
    private static List<string> Moment(MenuGameEngine engine, FakeGameContext context, FakeButtonStates buttons)
    {
        context.DefaultButtonStates = buttons;
        context.Drawn.Clear();
        engine.GameMoment();
        return [.. context.Drawn.OfType<TextPrimitive>().Select(text => text.Layout.Text)];
    }

    private static AirwolfGameEngine CreateAirwolf(IGameContext context)
    {
        return new AirwolfGameEngine(context, new Random(7));
    }

    [Test]
    public void Menu_ShowsTheTitleAndTheItems()
    {
        var context = CreateContext();
        var engine = CreateMenu(context, CreateAirwolf);

        var texts = Moment(engine, context, None);

        Assert.Multiple(() =>
        {
            Assert.That(texts, Does.Contain("TITLE"));
            Assert.That(texts, Does.Contain("New Game"));
            Assert.That(texts, Does.Contain("Credits"));
            Assert.That(texts, Does.Contain("Exit"));
            Assert.That(texts, Does.Not.Contain("Continue"));
            Assert.That(engine.IsInGame, Is.True);
        });
    }

    [Test]
    public void NewGame_StartsAFreshGameEveryTime()
    {
        var context = CreateContext();
        var created = 0;
        var engine = CreateMenu(context, game =>
        {
            created++;
            return CreateAirwolf(game);
        });

        Moment(engine, context, Center);
        var playing = Moment(engine, context, None);
        Moment(engine, context, Back);
        Moment(engine, context, None);
        Moment(engine, context, Down);
        Moment(engine, context, None);
        Moment(engine, context, Center);

        Assert.Multiple(() =>
        {
            Assert.That(playing.Any(text => text.StartsWith("S:", StringComparison.Ordinal)), Is.True);
            Assert.That(created, Is.EqualTo(2));
        });
    }

    [Test]
    public void BackDuringTheGame_OpensTheMenuWithContinue()
    {
        var context = CreateContext();
        var created = 0;
        var engine = CreateMenu(context, game =>
        {
            created++;
            return CreateAirwolf(game);
        });
        Moment(engine, context, Center);
        Moment(engine, context, None);

        var menu = Moment(engine, context, Back);
        Moment(engine, context, None);
        var resumed = Moment(engine, context, Center);
        var playing = Moment(engine, context, None);

        Assert.Multiple(() =>
        {
            Assert.That(menu, Does.Contain("Continue"));
            Assert.That(resumed, Does.Not.Contain("Continue"));
            Assert.That(playing.Any(text => text.StartsWith("S:", StringComparison.Ordinal)), Is.True);
            Assert.That(created, Is.EqualTo(1));
        });
    }

    [Test]
    public void ChoosingAGame_PlaysItInTheSameMoment_SoNoEmptyFrameIsShown()
    {
        var context = CreateContext();
        var engine = CreateMenu(context, CreateAirwolf);

        var newGame = Moment(engine, context, Center);
        var newGamePrimitives = context.Drawn.Count;
        Moment(engine, context, None);
        Moment(engine, context, Back);
        Moment(engine, context, None);
        var continuedWithCenter = Moment(engine, context, Center);
        Moment(engine, context, None);
        Moment(engine, context, Back);
        Moment(engine, context, None);

        // The back button chooses Continue in the menu, and must not open the menu again in the same moment.
        var continuedWithBack = Moment(engine, context, Back);

        static bool ShowsTheGame(List<string> texts) =>
            texts.Any(text => text.StartsWith("S:", StringComparison.Ordinal)) && !texts.Contains("Continue") && !texts.Contains("New Game");

        Assert.Multiple(() =>
        {
            Assert.That(newGamePrimitives, Is.GreaterThan(0));
            Assert.That(ShowsTheGame(newGame), Is.True);
            Assert.That(ShowsTheGame(continuedWithCenter), Is.True);
            Assert.That(ShowsTheGame(continuedWithBack), Is.True);
        });
    }

    [Test]
    public void Continue_DoesNotHandTheKeyThatChoseItToTheGame()
    {
        var context = CreateContext();
        AirwolfGameEngine? airwolf = null;
        var engine = CreateMenu(context, game => airwolf = CreateAirwolf(game));
        Moment(engine, context, Center);
        for (var moment = 0; moment < 40; moment++)
        {
            Moment(engine, context, None);
        }

        Moment(engine, context, Back);
        Moment(engine, context, None);

        // Enter is the second select key of the menu, and the bomb button of Airwolf.
        Moment(engine, context, Secondary);
        Moment(engine, context, Secondary);
        var bombs = Reflection.GetField<List<Bomb>>(airwolf!, "bombs");
        var bombsWhileTheKeyIsHeld = bombs.Count;
        Moment(engine, context, None);
        Moment(engine, context, Secondary);

        Assert.Multiple(() =>
        {
            Assert.That(bombsWhileTheKeyIsHeld, Is.Zero);
            Assert.That(bombs, Has.Count.EqualTo(1));
        });
    }

    [Test]
    public void NewGame_DoesNotHandTheKeyThatChoseItToTheGame()
    {
        var context = CreateContext();
        ArkanoidGameEngine? arkanoid = null;
        var engine = CreateMenu(context, game => arkanoid = new ArkanoidGameEngine(game, new Random(7)));

        // Space chooses New Game, and it is still down in the first moments of the game: it must not launch the ball.
        Moment(engine, context, Center);
        Moment(engine, context, Center);
        var stuckWhileTheKeyIsHeld = Reflection.GetField<bool>(arkanoid!, "ballStuck");
        Moment(engine, context, None);
        Moment(engine, context, Center);
        var stuckAfterANewPress = Reflection.GetField<bool>(arkanoid!, "ballStuck");

        Assert.Multiple(() =>
        {
            Assert.That(stuckWhileTheKeyIsHeld, Is.True);
            Assert.That(stuckAfterANewPress, Is.False);
        });
    }

    [Test]
    public void Credits_ShowTheLinesAndBackReturnsToTheMenu()
    {
        var context = CreateContext();
        var engine = CreateMenu(context, CreateAirwolf);

        Moment(engine, context, Down);
        Moment(engine, context, None);
        var credits = Moment(engine, context, Center);
        Moment(engine, context, None);
        var menu = Moment(engine, context, Back);

        Assert.Multiple(() =>
        {
            Assert.That(credits, Does.Contain("Credits"));
            Assert.That(credits, Is.SupersetOf(Credits));
            Assert.That(menu, Does.Contain("New Game"));
            Assert.That(menu, Does.Not.Contain("First credit"));
        });
    }

    [Test]
    public void Selection_WrapsAroundFromTheFirstItemToExit()
    {
        var context = CreateGuardedContext();
        var engine = CreateMenu(context, CreateAirwolf);

        // Up from the first item goes to Exit, which leaves the program: the loop has nothing to run.
        Moment(engine, context, Up);
        Moment(engine, context, None);
        Moment(engine, context, Center);
        context.Calls.Clear();
        engine.GameLoop(0, 0);

        Assert.That(context.Calls, Does.Not.Contain("Clear"));
    }

    [TestCase("exit item")]
    [TestCase("back button")]
    public void Exit_EndsTheGameLoopAndClosesTheHost(string how)
    {
        var context = CreateGuardedContext();
        var engine = CreateMenu(context, CreateAirwolf);
        var moments = 0;
        if (how == "exit item")
        {
            context.ButtonStateQueue.Enqueue(Down);
            context.ButtonStateQueue.Enqueue(None);
            context.ButtonStateQueue.Enqueue(Down);
            context.ButtonStateQueue.Enqueue(None);
            context.ButtonStateQueue.Enqueue(Center);
            moments = 5;
        }
        else
        {
            context.ButtonStateQueue.Enqueue(None);
            context.ButtonStateQueue.Enqueue(Back);
            moments = 2;
        }

        engine.GameLoop(0, 0);

        // The loop ends right after the moment that chose Exit.
        Assert.Multiple(() =>
        {
            Assert.That(context.Calls.Count(call => call == "Update"), Is.EqualTo(moments));
            Assert.That(context.Calls[^1], Is.EqualTo("Finish"));
        });
    }

    [Test]
    public void FinishedGame_ShowsTheResultAndReturnsToTheMenuWithoutContinue()
    {
        var context = CreateContext();
        var engine = CreateMenu(context, game => new EndingGame(game));

        Moment(engine, context, Center);
        var result = Moment(engine, context, None);
        var callsAtTheEnd = context.Calls.ToList();
        for (var moment = 0; moment < 10; moment++)
        {
            result = Moment(engine, context, None);
        }

        var menu = Moment(engine, context, Center);

        Assert.Multiple(() =>
        {
            Assert.That(result, Does.Contain(GameEngineBase.GameOver));
            Assert.That(callsAtTheEnd, Does.Contain("PlayGameOver"));
            Assert.That(menu, Does.Contain("New Game"));
            Assert.That(menu, Does.Not.Contain("Continue"));
            Assert.That(menu, Does.Not.Contain(GameEngineBase.GameOver));
        });
    }

    [Test]
    public void FinishedGame_IsNotSkippedByAButtonThatIsStillDown()
    {
        var context = CreateContext();
        var engine = CreateMenu(context, game => new EndingGame(game));

        Moment(engine, context, Center);
        var early = Moment(engine, context, Center);

        // Longer than the first moments of the result, which ignore a fresh press anyway.
        List<string> stillHeld = [];
        for (var moment = 0; moment < 12; moment++)
        {
            stillHeld = Moment(engine, context, Center);
        }

        Assert.Multiple(() =>
        {
            Assert.That(early, Does.Contain(GameEngineBase.GameOver));
            Assert.That(stillHeld, Does.Contain(GameEngineBase.GameOver));
        });
    }

    [Test]
    public void FinishedGame_IgnoresAFreshPressInTheFirstMomentsOfTheResult_ButNotALaterOne()
    {
        var context = CreateContext();
        var engine = CreateMenu(context, game => new EndingGame(game));

        Moment(engine, context, Center);
        Moment(engine, context, None);
        var early = Moment(engine, context, Center);
        for (var moment = 0; moment < 10; moment++)
        {
            Moment(engine, context, None);
        }

        var late = Moment(engine, context, Center);

        Assert.Multiple(() =>
        {
            Assert.That(early, Does.Contain(GameEngineBase.GameOver));
            Assert.That(late, Does.Contain("New Game"));
        });
    }

    [Test]
    public void FinishedGame_LeavesTheResultByItself()
    {
        var context = CreateContext();
        var engine = CreateMenu(context, game => new EndingGame(game));

        Moment(engine, context, Center);
        List<string> texts = [];
        for (var moment = 0; moment <= MenuGameEngine.ResultLength; moment++)
        {
            texts = Moment(engine, context, None);
        }

        Assert.That(texts, Does.Contain("New Game"));
    }

    [TestCase(178, 128)]
    [TestCase(80, 25)]
    [TestCase(1920, 1080)]
    public void EverythingIsDrawnInsideTheScreen_OnABigAndOnATinyScreen(int width, int height)
    {
        var context = new FakeGameContext { ScreenWidth = width, ScreenHeight = height, MaxButtonStateReads = int.MaxValue };
        var engine = CreateMenu(context, CreateAirwolf);
        var offenders = new List<string>();

        void PlayAndCheck(string what, FakeButtonStates buttons, int moments = 1)
        {
            for (var moment = 0; moment < moments; moment++)
            {
                Moment(engine, context, buttons);
                offenders.AddRange(context.Drawn
                    .Where(primitive => !IsInside(primitive, width, height))
                    .Select(primitive => $"{what}: {primitive.GetType().Name}"));
            }
        }

        PlayAndCheck("menu", None);
        PlayAndCheck("menu", Down);
        PlayAndCheck("menu", None);
        PlayAndCheck("credits", Center);
        PlayAndCheck("credits", None);
        PlayAndCheck("back to the menu", Back);
        PlayAndCheck("menu", None);
        PlayAndCheck("menu", Up);
        PlayAndCheck("menu", None);
        PlayAndCheck("new game", Center);
        PlayAndCheck("game", None, 30);
        PlayAndCheck("menu with continue", Back);

        Assert.That(offenders, Is.Empty);
    }

    [TestCase(178, 128)]
    [TestCase(400, 300)]
    [TestCase(1920, 1080)]
    public void Menu_KeepsItsLinesApart_AndEveryLineIsVisible(int width, int height)
    {
        var context = new FakeGameContext { ScreenWidth = width, ScreenHeight = height, MaxButtonStateReads = int.MaxValue };
        var engine = new MenuGameEngine(context, "TITLE", CreateAirwolf, ["One", "Two", "Three", "Four"]);

        var withoutContinue = LinesOf(context, () => Moment(engine, context, None));
        Moment(engine, context, Center);
        Moment(engine, context, Back);
        var withContinue = LinesOf(context, () => Moment(engine, context, None));

        // Continue, New Game, then Credits.
        Moment(engine, context, Down);
        Moment(engine, context, None);
        Moment(engine, context, Down);
        Moment(engine, context, None);
        Moment(engine, context, Center);
        var credits = LinesOf(context, () => Moment(engine, context, None));

        Assert.Multiple(() =>
        {
            AssertTheLinesAreApart(withoutContinue, ["TITLE", "New Game", "Credits", "Exit"], height);
            AssertTheLinesAreApart(withContinue, ["TITLE", "Continue", "New Game", "Credits", "Exit"], height);
            AssertTheLinesAreApart(credits, ["Credits", "One", "Two", "Three", "Four"], height);
        });
    }

    // The texts of a frame from the top to the bottom. A text drawn twice (a title with a shadow) counts once, by its upper copy.
    private static List<TextPrimitive> LinesOf(FakeGameContext context, Action playTheMoment)
    {
        playTheMoment();
        return [.. context.Drawn.OfType<TextPrimitive>()
            .GroupBy(text => text.Layout.Text)
            .Select(group => group.OrderBy(text => text.Layout.Position.Y).First())
            .OrderBy(text => text.Layout.Position.Y)];
    }

    private static void AssertTheLinesAreApart(List<TextPrimitive> lines, string[] expected, int height)
    {
        var texts = lines.Select(line => line.Layout.Text).ToList();
        Assert.That(texts, Is.SupersetOf(expected));

        var shown = lines.Where(line => expected.Contains(line.Layout.Text)).ToList();
        for (var i = 0; i < shown.Count; i++)
        {
            var layout = shown[i].Layout;
            Assert.That(layout.Position.Y + layout.FontSize, Is.LessThanOrEqualTo(height), $"'{layout.Text}' does not fit on the screen.");
            if (i > 0)
            {
                Assert.That(layout.Position.Y, Is.GreaterThanOrEqualTo(shown[i - 1].Layout.Position.Y + shown[i - 1].Layout.FontSize), $"'{layout.Text}' overlaps '{shown[i - 1].Layout.Text}'.");
            }
        }

        // The hint, when it is shown, is below the lines.
        var hint = lines.FirstOrDefault(line => line.Layout.Text.StartsWith("Up / Down", StringComparison.Ordinal) || line.Layout.Text.StartsWith("Space: back", StringComparison.Ordinal));
        if (hint != null && shown.Count > 0)
        {
            Assert.That(hint.Layout.Position.Y, Is.GreaterThanOrEqualTo(shown[^1].Layout.Position.Y + shown[^1].Layout.FontSize), "The hint overlaps the last line.");
        }
    }

    private sealed class EndingGame(IGameContext context) : GameEngineBase(context)
    {
        protected override void StartNewGame()
        {
            inGame = true;
        }

        public override IButtonStates? GameMoment()
        {
            Lost();
            return null;
        }
    }
}

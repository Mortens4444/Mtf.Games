using Mtf.Drawing;
using Mtf.Drawing.Interfaces;
using Mtf.Drawing.Render;
using Mtf.Games.BuildingSite;
using Mtf.Games.General;
using Mtf.Games.Interfaces;
using Mtf.Games.Tests.Fakes;
using System.Drawing;

namespace Mtf.Games.Tests.BuildingSite;

[TestFixture]
public class BuildingSiteGameEngineTests
{
    private static readonly KeyButtonStates[] Inputs =
    [
        new(),
        new() { Up = true },
        new() { Up = true, Right = true },
        new() { Up = true, Center = true },
        new() { Down = true, Left = true },
        new() { Secondary = true },
        new(),
        new('3'),
        new() { Up = true, Left = true },
        new('4'),
        new() { Center = true }
    ];

    [TestCase(200, 100, true)]
    [TestCase(120, 58, true)]
    [TestCase(1200, 900, false)]
    [TestCase(900, 1200, false)]
    [TestCase(60, 40, false)]
    public void GameMoment_DrawsTheSiteOnSmallAndLargeScreens(int width, int height, bool terminal)
    {
        IGameContext context = terminal
            ? new TerminalContext(width, height)
            : new FakeGameContext { ScreenWidth = width, ScreenHeight = height, MaxButtonStateReads = int.MaxValue };
        var drawn = context is TerminalContext screen ? screen.Drawn : ((FakeGameContext)context).Drawn;
        var queue = context is TerminalContext keyboard ? keyboard.Queue : ((FakeGameContext)context).ButtonStateQueue;
        var engine = new BuildingSiteGameEngine(context, plotNumber: 5);

        for (var moment = 0; moment < 400; moment++)
        {
            // Only the drawing of the last moment is kept: the others would fill the memory.
            drawn.Clear();
            queue.Enqueue(Inputs[moment / 10 % Inputs.Length]);
            Assert.DoesNotThrow(() => engine.GameMoment());
        }

        Assert.That(engine.IsInGame, Is.True);
        Assert.That(engine.Site.Time, Is.GreaterThan(6));
        // A tiny screen without a measured font has room for the HUD only.
        Assert.That(drawn, Has.Count.GreaterThan(width > 100 ? 100 : 0));
        AssertOnScreen(drawn, width, height);
    }

    [Test]
    public void GameMoment_TheTerminalShowsTheJobsBesideThePlot()
    {
        var terminal = new TerminalContext(200, 100);
        var engine = new BuildingSiteGameEngine(terminal, plotNumber: 1);

        engine.GameMoment();

        var texts = terminal.Drawn.OfType<TextPrimitive>().Select(text => text.Layout.Text).ToList();
        Assert.That(texts, Does.Contain("Excavator · 0:00"));
        Assert.That(texts, Does.Contain("Space: dig · 2: road roller · 3: truck."));
        Assert.That(texts, Does.Contain("Dig the foundation pit 0%"));
        Assert.That(texts, Does.Contain("The house 0%"));
    }

    [Test]
    public void NumberKey_PicksItsMachine()
    {
        var context = new FakeGameContext { MaxButtonStateReads = int.MaxValue };
        var engine = new BuildingSiteGameEngine(context, plotNumber: 1);

        // The key acts once it was up after the start, in the moment after the one it went down in.
        context.ButtonStateQueue.Enqueue(new KeyButtonStates());
        context.ButtonStateQueue.Enqueue(new KeyButtonStates('3'));
        context.ButtonStateQueue.Enqueue(new KeyButtonStates('3'));
        for (var i = 0; i < 3; i++)
        {
            engine.GameMoment();
        }

        Assert.That(engine.Site.ActiveMachine.Kind, Is.EqualTo(MachineKind.Truck));
    }

    [Test]
    public void SecondaryButton_TakesTheNextMachine_AndCenterDigs()
    {
        var context = new FakeGameContext { MaxButtonStateReads = int.MaxValue };
        var engine = new BuildingSiteGameEngine(context, plotNumber: 1);

        context.ButtonStateQueue.Enqueue(new KeyButtonStates { Center = true });
        engine.GameMoment();
        var phase = engine.Site.MachineOf(MachineKind.Excavator).Phase;
        context.ButtonStateQueue.Enqueue(new KeyButtonStates());
        context.ButtonStateQueue.Enqueue(new KeyButtonStates { Secondary = true });
        engine.GameMoment();
        engine.GameMoment();

        Assert.That(phase, Is.EqualTo(MachinePhase.Scoop));
        Assert.That(engine.Site.ActiveMachine.Kind, Is.EqualTo(MachineKind.Roller));
    }

    [Test]
    public void GameMoment_RunsTwoStepsOfASixtiethOfASecond()
    {
        var context = new FakeGameContext { MaxButtonStateReads = int.MaxValue };
        var engine = new BuildingSiteGameEngine(context, plotNumber: 1);

        for (var i = 0; i < 30; i++)
        {
            engine.GameMoment();
        }

        Assert.That(engine.Site.Time, Is.EqualTo(1.0).Within(1e-9));
    }

    [Test]
    public void PauseKey_StopsTheClock()
    {
        var context = new FakeGameContext { MaxButtonStateReads = int.MaxValue };
        var engine = new BuildingSiteGameEngine(context, plotNumber: 1);

        context.ButtonStateQueue.Enqueue(new KeyButtonStates());
        context.ButtonStateQueue.Enqueue(new KeyButtonStates('P'));
        engine.GameMoment();
        engine.GameMoment();
        engine.GameMoment();
        var paused = engine.Site.Time;
        for (var i = 0; i < 10; i++)
        {
            engine.GameMoment();
        }

        Assert.That(engine.IsPaused, Is.True);
        Assert.That(engine.Site.Time, Is.EqualTo(paused));
    }

    [Test]
    public void TheBuiltHouse_WinsTheGame_WithTheTimeAsItsScore()
    {
        var context = new FakeGameContext { MaxButtonStateReads = int.MaxValue };
        var engine = new BuildingSiteGameEngine(context, plotNumber: 2);
        var won = false;
        engine.OnWon += () => won = true;

        ConstructionSiteTests.Operator.Play(engine.Site);
        for (var i = 0; i < 200 && engine.IsInGame; i++)
        {
            engine.GameMoment();
        }

        Assert.That(engine.Site.IsDone, Is.True);
        Assert.That(won, Is.True);
        Assert.That(engine.IsInGame, Is.False);
        Assert.That(engine.Score, Is.EqualTo((int)Math.Floor(engine.Site.Time)));
        Assert.That(engine.ResultText, Does.Match(@"^House built in \d+:\d\d$"));
    }

    [Test]
    public void TheMenu_PlaysTheGame()
    {
        var context = new FakeGameContext { ScreenWidth = 320, ScreenHeight = 200, MaxButtonStateReads = int.MaxValue };
        var menu = new MenuGameEngine(context, "BUILDING SITE", game => new BuildingSiteGameEngine(game));

        context.ButtonStateQueue.Enqueue(new KeyButtonStates { Center = true });
        for (var i = 0; i < 60; i++)
        {
            menu.GameMoment();
        }

        Assert.That(menu.CanContinue, Is.True);
    }

    [Test]
    public void PlotNumber_GivesTheSamePlotAsTheRules()
    {
        var engine = new BuildingSiteGameEngine(new FakeGameContext(), plotNumber: 42);
        var chosen = new BuildingSiteGameEngine(new FakeGameContext(), randomSource: new Random(3));

        Assert.That(engine.PlotNumber, Is.EqualTo(42));
        Assert.That(engine.Site.Pit, Is.EqualTo(new ConstructionSite(42).Pit));
        Assert.That(chosen.PlotNumber, Is.InRange(1, BuildingSiteGameEngine.MaxPlotNumber));
    }

    private static void AssertOnScreen(IEnumerable<IPrimitive> drawn, int width, int height)
    {
        foreach (var primitive in drawn)
        {
            switch (primitive)
            {
                case RectanglePrimitive rectangle:
                    Assert.That(rectangle.Rect.X >= 0 && rectangle.Rect.Y >= 0
                        && rectangle.Rect.X + rectangle.Rect.Width <= width && rectangle.Rect.Y + rectangle.Rect.Height <= height, Is.True,
                        $"a rectangle off the {width}x{height} screen");
                    break;
                case LinePrimitive line:
                    Assert.That(line.Line.A.X >= 0 && line.Line.B.X >= 0 && line.Line.A.Y >= 0 && line.Line.B.Y >= 0
                        && line.Line.A.X < width && line.Line.B.X < width && line.Line.A.Y < height && line.Line.B.Y < height, Is.True,
                        "line off the screen");
                    break;
            }
        }
    }

    /// <summary>
    /// The buttons of a keyboard with its letter and digit keys.
    /// </summary>
    private sealed class KeyButtonStates(params char[] keys) : IButtonStates, ISecondaryButtonStates, IKeyButtonStates
    {
        public bool Up { get; init; }
        public bool Down { get; init; }
        public bool Left { get; init; }
        public bool Right { get; init; }
        public bool Center { get; init; }
        public bool Secondary { get; init; }

        public bool IsUpButtonPressed() => Up;
        public bool IsCenterButtonPressed() => Center;
        public bool IsDownButtonPressed() => Down;
        public bool IsRightButtonPressed() => Right;
        public bool IsLeftButtonPressed() => Left;
        public bool IsBackButtonPressed() => false;
        public bool IsSecondaryButtonPressed() => Secondary;
        public bool IsAnyButtonPressed() => Up || Down || Left || Right || Center || Secondary || keys.Length > 0;
        public bool IsKeyPressed(char key) => keys.Contains(Char.ToUpperInvariant(key));
    }

    /// <summary>
    /// A screen measured as a terminal measures it: a character is one pixel wide, and a line of text takes four pixel rows.
    /// </summary>
    private sealed class TerminalContext(int width, int height) : IGameContext, ITextMeasureContext
    {
        public List<IPrimitive> Drawn { get; } = [];
        public Queue<IButtonStates> Queue { get; } = new();
        public int ScreenWidth => width;
        public int ScreenHeight => height;
        public int HorizontalCenter => width / 2;
        public int VerticalCenter => height / 2;

        public void Clear() => Drawn.Clear();
        public void Update() { }
        public void Draw(IPrimitive primitive, Color color) => Drawn.Add(primitive);
        public void ShowOnMiddleOfScreen(string text, FontType fontType, int v2) { }
        public IButtonStates GetButtonStates() => Queue.Count > 0 ? Queue.Dequeue() : new KeyButtonStates();
        public SizeF MeasureText(string text, FontType fontType) => new(text.Length, 4f);
        public void PlayGameOver() { }
        public void PlayYouWon() { }
        public void Start(string destinationAppName) { }
        public void StopApplication() { }
        public void Finish() { }
        public void StartGame() { }
    }
}

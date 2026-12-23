using Mtf.Games.Driving;
using Mtf.Games.General;
using Mtf.Games.Rescue;
using DrawingColor = System.Drawing.Color;

namespace Driving.Maui.Game;

/// <summary>The town games of the app.</summary>
public enum TownGame
{
    Driving,
    Rescue
}

/// <summary>
/// The page of a game: the web view that shows the town and the picture over it. The game starts when the page in it
/// is ready (it has told its size and whether it shows touch buttons), and runs on a thread of its own as in the other
/// hosts; the menu's Exit leaves the page.
/// </summary>
public sealed class GamePage : ContentPage
{
    private static readonly string[] DrivingCredits =
    [
        "Driving by the Highway Code, a Mtf.Games sample",
        "",
        "Up: gas    Down: brake, pressed again at a standstill: reverse",
        "Left / Right: steer    Q / E: indicators",
        "V: view (north up, behind the car, overview, driver's seat)",
        "Enter: back onto the road    Space: pause    Esc: menu"
    ];

    private static readonly string[] RescueCredits =
    [
        "Rescue, a Mtf.Games sample",
        "",
        "Arrows: drive (down pressed again at a standstill: reverse)",
        "Space: work, hold it for the water cannon or the ladder",
        "T: the fire engine's tool, water cannon or ladder",
        "V: view (north up, behind the unit, overview, driver's seat)",
        "Enter: next unit    1, 2, 3: fire engine, police car, ambulance",
        "Fire: stop beside the house and hold Space",
        "People at the windows: T for the ladder, stop under the window, hold Space",
        "Accident: stop by the injured, Space, then to the hospital",
        "Thief: drive into them    Esc: menu"
    ];

    private static readonly MenuAppearance DrivingLook = new(
        BackdropTop: DrawingColor.FromArgb(30, 44, 58),
        BackdropBottom: DrawingColor.FromArgb(62, 88, 70),
        Title: DrawingColor.FromArgb(255, 214, 64),
        TitleShadow: DrawingColor.FromArgb(12, 18, 24),
        Item: DrawingColor.FromArgb(232, 238, 242),
        Selected: DrawingColor.FromArgb(198, 40, 40),
        SelectedText: DrawingColor.White,
        Hint: DrawingColor.FromArgb(169, 212, 255),
        SelectionAccent: DrawingColor.FromArgb(255, 214, 64));

    private static readonly MenuAppearance RescueLook = new(
        BackdropTop: DrawingColor.FromArgb(20, 24, 44),
        BackdropBottom: DrawingColor.FromArgb(70, 30, 34),
        Title: DrawingColor.FromArgb(255, 106, 42),
        TitleShadow: DrawingColor.FromArgb(10, 10, 20),
        Item: DrawingColor.FromArgb(236, 238, 244),
        Selected: DrawingColor.FromArgb(31, 78, 156),
        SelectedText: DrawingColor.White,
        Hint: DrawingColor.FromArgb(169, 212, 255),
        SelectionAccent: DrawingColor.FromArgb(74, 163, 255));

    private readonly TownGame game;
    private readonly HybridWebView web;
    private readonly MauiGameContext context;
    private GameEngineBase? engine;

    /// <param name="game">The game of the page.</param>
    /// <param name="leave">What the host does when the game ends: back to the choice of the games.</param>
    public GamePage(TownGame game, Action leave)
    {
        this.game = game;
        web = new HybridWebView { HybridRoot = "wwwroot", DefaultFile = "index.html" };
        context = new MauiGameContext(web, Path.Combine(FileSystem.AppDataDirectory, "settings.json"));
        context.Ready += Start;
        context.Closed += () =>
        {
            Stop();
            leave();
        };
        Content = web;
        BackgroundColor = Colors.White;
        NavigationPage.SetHasNavigationBar(this, false);
    }

    /// <summary>Stops the game loop: the game has ended, or the window closes.</summary>
    public void Stop()
    {
        engine?.RequestStop();
        context.Dispose();
    }

    // The page is ready: it learns which game runs (its buttons), and the game starts the first time.
    private void Start()
    {
        web.SendRawMessage(game == TownGame.Rescue ? "{\"game\":\"rescue\"}" : "{\"game\":\"driving\"}");
        if (engine is not null)
        {
            return;
        }

        var touch = context.Touch;
        var menu = game == TownGame.Rescue
            ? new MenuGameEngine(context, "RESCUE", host => new RescueGameEngine(host) { MapAtTop = touch }, RescueCredits)
            {
                Appearance = RescueLook,
                Settings = RescueGameEngine.Settings
            }
            : new MenuGameEngine(context, "DRIVING", host => new DrivingGameEngine(host) { MapAtTop = touch }, DrivingCredits)
            {
                Appearance = DrivingLook,
                Settings = DrivingGameEngine.Settings
            };
        engine = menu;
        Task.Factory.StartNew(() => menu.GameLoop(33), CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
    }
}

using System.Globalization;

namespace EmojiWilds;

internal enum AppMode
{
    Title,
    HeroSelect,
    Help,
    Playing,
    Paused,
    LevelComplete,
    GameOver,
    Quit
}

/// <summary>
/// The screens of the program. A host (the terminal or a window) passes the pressed keys to <see cref="HandleKey"/>,
/// calls <see cref="Tick"/> ten times a second and shows the screens it returns.
/// </summary>
internal sealed class App(Random random)
{
    public const int TickMilliseconds = 1000 / Game.TicksPerSecond;
    private const int MaxQueuedCommands = 4;

    // A held key repeats faster than the game moves. The same move is queued only once, so the hero stops when the key is released.
    private readonly Queue<GameCommand> commands = new();
    private GameCommand lastQueued;
    private AppMode mode = AppMode.Title;
    private AppMode returnFromHelp = AppMode.Title;
    private Game? game;
    private int heroIndex;
    private int frame;
    private int modeFrame;
    private int columns = 80;
    private int rows = 25;
    private int bestScore = BestScore.Load();
    private bool newBest;

    public bool IsRunning => mode != AppMode.Quit;

    /// <summary>
    /// The random source of a game: "--seed 42" in the arguments plays the same maps again.
    /// </summary>
    public static Random RandomFrom(IReadOnlyList<string> args)
    {
        ArgumentNullException.ThrowIfNull(args);

        for (var i = 0; i + 1 < args.Count; i++)
        {
            if (args[i] == "--seed" && int.TryParse(args[i + 1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var seed))
            {
                return new Random(seed);
            }
        }

        return new Random();
    }

    /// <summary>
    /// Plays a game moment and draws the screen of the given size: <paramref name="width"/> columns
    /// (a cell of the map takes two) and <paramref name="height"/> rows.
    /// </summary>
    public Screen Tick(int width, int height)
    {
        columns = width;
        rows = height;
        Update();
        var screen = Render();
        frame++;
        modeFrame++;
        return screen;
    }

    public void HandleKey(ConsoleKeyInfo key)
    {
        if (key.Key == ConsoleKey.C && key.Modifiers.HasFlag(ConsoleModifiers.Control))
        {
            Quit();
            return;
        }

        switch (mode)
        {
            case AppMode.Title:
                if (key.Key is ConsoleKey.Enter or ConsoleKey.Spacebar)
                {
                    SetMode(AppMode.HeroSelect);
                }
                else if (key.Key is ConsoleKey.H or ConsoleKey.F1)
                {
                    ShowHelp();
                }
                else if (key.Key is ConsoleKey.Escape or ConsoleKey.Q)
                {
                    Quit();
                }

                break;
            case AppMode.HeroSelect:
                if (key.Key is ConsoleKey.LeftArrow or ConsoleKey.A)
                {
                    heroIndex = (heroIndex + Heroes.All.Length - 1) % Heroes.All.Length;
                }
                else if (key.Key is ConsoleKey.RightArrow or ConsoleKey.D)
                {
                    heroIndex = (heroIndex + 1) % Heroes.All.Length;
                }
                else if (key.Key is ConsoleKey.Enter or ConsoleKey.Spacebar)
                {
                    StartGame();
                }
                else if (key.Key == ConsoleKey.Escape)
                {
                    SetMode(AppMode.Title);
                }

                break;
            case AppMode.Help:
                SetMode(returnFromHelp);
                break;
            case AppMode.Playing:
                HandlePlayingKey(key);
                break;
            case AppMode.Paused:
                if (key.Key is ConsoleKey.P or ConsoleKey.Enter or ConsoleKey.Spacebar)
                {
                    SetMode(AppMode.Playing);
                }
                else if (key.Key is ConsoleKey.H or ConsoleKey.F1)
                {
                    ShowHelp();
                }
                else if (key.Key is ConsoleKey.Escape or ConsoleKey.Q)
                {
                    SaveBest();
                    game = null;
                    SetMode(AppMode.Title);
                }

                break;
            case AppMode.LevelComplete:
                // A key that was still held from the game does not skip the screen.
                if (modeFrame >= 5 && key.Key is ConsoleKey.Enter or ConsoleKey.Spacebar)
                {
                    NextLevel();
                }

                break;
            case AppMode.GameOver:
                if (modeFrame < 10)
                {
                    break;
                }

                if (key.Key is ConsoleKey.Enter or ConsoleKey.Spacebar)
                {
                    game = null;
                    SetMode(AppMode.Title);
                }
                else if (key.Key is ConsoleKey.Escape or ConsoleKey.Q)
                {
                    Quit();
                }

                break;
        }
    }

    /// <summary>
    /// Pauses a running game, for example when its window loses the focus.
    /// </summary>
    public void Pause()
    {
        if (mode == AppMode.Playing)
        {
            SetMode(AppMode.Paused);
        }
    }

    /// <summary>
    /// Ends the program. The score of a running game counts for the best score.
    /// </summary>
    public void Quit()
    {
        if (mode == AppMode.Quit)
        {
            return;
        }

        SaveBest();
        mode = AppMode.Quit;
    }

    private void HandlePlayingKey(ConsoleKeyInfo key)
    {
        switch (key.Key)
        {
            case ConsoleKey.P:
            case ConsoleKey.Escape:
                SetMode(AppMode.Paused);
                return;
            case ConsoleKey.H:
            case ConsoleKey.F1:
                ShowHelp();
                return;
        }

        var command = key.Key switch
        {
            ConsoleKey.UpArrow or ConsoleKey.W => GameCommand.Up,
            ConsoleKey.DownArrow or ConsoleKey.S => GameCommand.Down,
            ConsoleKey.LeftArrow or ConsoleKey.A => GameCommand.Left,
            ConsoleKey.RightArrow or ConsoleKey.D => GameCommand.Right,
            ConsoleKey.Spacebar => GameCommand.Shoot,
            ConsoleKey.F or ConsoleKey.Enter => GameCommand.Fire,
            _ => GameCommand.None
        };

        if (command == GameCommand.None || commands.Count >= MaxQueuedCommands || (commands.Count > 0 && command == lastQueued))
        {
            return;
        }

        commands.Enqueue(command);
        lastQueued = command;
    }

    private void Update()
    {
        if (mode != AppMode.Playing || game == null || !Renderer.Fits(columns, rows, game.Level))
        {
            return;
        }

        game.Update(commands.Count > 0 ? commands.Dequeue() : GameCommand.None);
        if (game.IsOver)
        {
            SaveBest();
            SetMode(AppMode.GameOver);
        }
        else if (game.LevelComplete)
        {
            SetMode(AppMode.LevelComplete);
        }
    }

    private Screen Render()
    {
        var screen = new Screen(columns, rows);
        switch (mode)
        {
            case AppMode.Title:
                Renderer.Title(screen, frame, bestScore);
                break;
            case AppMode.HeroSelect:
                Renderer.HeroSelect(screen, heroIndex, frame);
                break;
            case AppMode.Help:
                Renderer.Help(screen);
                break;
            case AppMode.GameOver when game != null:
                Renderer.GameOver(screen, game, bestScore, newBest);
                break;
            case AppMode.Playing or AppMode.Paused or AppMode.LevelComplete when game != null:
                if (!Renderer.Fits(screen.Width, screen.Height, game.Level))
                {
                    Renderer.TooSmall(screen, game.Level);
                }
                else if (mode == AppMode.Paused)
                {
                    Renderer.DrawGame(screen, game, frame, ["PAUSED", string.Empty, "P  continue", "H  help", "Esc  quit to title"]);
                }
                else if (mode == AppMode.LevelComplete)
                {
                    var next = Themes.ForLevel(game.Level.Number + 1);
                    Renderer.DrawGame(
                        screen,
                        game,
                        frame,
                        [$"LEVEL {game.Level.Number} COMPLETE", string.Empty, $"Bonus +{game.LevelBonus}", string.Empty, "Enter  next level"],
                        $"Next: {next.Icon} {next.Name}{(next.Night ? ", at night" : string.Empty)}");
                }
                else
                {
                    Renderer.DrawGame(screen, game, frame);
                }

                break;
        }

        return screen;
    }

    private void SetMode(AppMode next)
    {
        mode = next;
        modeFrame = 0;
        commands.Clear();
    }

    // From a running game the help returns to the pause menu.
    private void ShowHelp()
    {
        returnFromHelp = mode == AppMode.Title ? AppMode.Title : AppMode.Paused;
        SetMode(AppMode.Help);
    }

    private void StartGame()
    {
        var (width, height) = Renderer.MapSizeFor(columns, rows);
        game = new Game(Heroes.All[heroIndex], width, height, random);
        newBest = false;
        SetMode(AppMode.Playing);
    }

    private void NextLevel()
    {
        if (game == null)
        {
            return;
        }

        var (width, height) = Renderer.MapSizeFor(columns, rows);
        game.NextLevel(width, height);
        SetMode(AppMode.Playing);
    }

    private void SaveBest()
    {
        if (game == null || game.Score <= bestScore)
        {
            return;
        }

        bestScore = game.Score;
        newBest = true;
        BestScore.Save(bestScore);
    }
}

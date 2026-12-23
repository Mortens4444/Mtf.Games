using Mtf.Drawing;
using Mtf.Drawing.Render;
using Mtf.Games.General.Arcade;
using Mtf.Games.Interfaces;
using System.Drawing;

namespace Mtf.Games.General;

/// <summary>
/// A main menu around any game: New Game, Credits and Exit (and Continue while a game is running, and Settings when
/// the host keeps settings and the game has some, or the host has a volume: <see cref="Settings"/>).
/// Up and down choose, the center button (or the secondary one) selects, the back button leaves the game or a page.
/// Pass it to a host instead of the game engine. It creates a fresh game for every New Game
/// and shows the result of a finished game before it returns to the menu.
/// </summary>
public sealed class MenuGameEngine : GameEngineBase
{
    /// <summary>
    /// Game moments a result stays on the screen at most.
    /// </summary>
    public const int ResultLength = 100;

    private const int BackdropBands = 24;
    private const int ResultLockedTicks = 6;

    private readonly ButtonTracker buttons = new();
    private readonly List<MenuAction> items = [];

    private readonly string title;
    private readonly Func<IGameContext, GameEngineBase> createGame;
    private readonly List<string> credits;
    private GameEngineBase? game;
    private Screen screen;
    private int selected;
    private string result = GameOver;
    private int resultTicks;
    private IReadOnlyList<MenuSetting> settings = [];
    private int settingRow;

    private enum Screen
    {
        Menu,
        Playing,
        Credits,
        Settings,
        Result
    }

    private enum MenuAction
    {
        Continue,
        NewGame,
        Settings,
        Credits,
        Exit
    }

    /// <param name="context">The host of the game.</param>
    /// <param name="title">Shown above the menu.</param>
    /// <param name="createGame">Creates a new game. Called for every New Game.</param>
    /// <param name="credits">The lines of the Credits page.</param>
    public MenuGameEngine(IGameContext? context, string title, Func<IGameContext, GameEngineBase> createGame, IEnumerable<string>? credits = null)
        : base(context)
    {
        ArgumentNullException.ThrowIfNull(title);
        ArgumentNullException.ThrowIfNull(createGame);

        this.title = title;
        this.createGame = createGame;
        this.credits = credits == null ? [] : [.. credits];
        BuildItems();
    }

    /// <summary>
    /// True while a game is started and not finished, and the menu was opened on top of it.
    /// </summary>
    public bool CanContinue => game is { IsInGame: true };

    public MenuAppearance Appearance { get; init; } = MenuAppearance.Default;

    /// <summary>
    /// The settings of the game on the Settings page: left and right change a setting, and the choice is kept in the
    /// host's settings (<see cref="IGameSettings"/>) for the next games and runs. A host that keeps no settings has
    /// no Settings page. Under them the page has the volume of the sounds (<see cref="Audio.SoundLevel"/>: one for
    /// every game of the host), when the host has one (<see cref="ISoundVolumeContext"/>).
    /// </summary>
    public IReadOnlyList<MenuSetting> Settings
    {
        get => settings;
        init
        {
            settings = value ?? [];
            BuildItems();
        }
    }

    private IGameSettings? Store => gameContext as IGameSettings;

    // The rows of the Settings page: the game's settings, then the volume of the host.
    private IReadOnlyList<MenuSetting> Rows => gameContext is ISoundVolumeContext ? [.. settings, Audio.SoundLevel.Setting] : settings;

    // Called by the base constructor, before the fields of this class are assigned: only the initialized ones may be used.
    protected override void StartNewGame()
    {
        game = null;
        screen = Screen.Menu;
        selected = 0;
        buttons.Reset();
        inGame = true;
    }

    public override IButtonStates? GameMoment()
    {
        buttons.Update(gameContext.GetButtonStates());

        var wasPlaying = screen == Screen.Playing;
        switch (screen)
        {
            case Screen.Playing:
                PlayMoment();
                break;
            case Screen.Menu:
                UpdateMenu();
                break;
            case Screen.Credits:
                UpdateCredits();
                break;
            case Screen.Settings:
                UpdateSettings();
                break;
            default:
                UpdateResult();
                break;
        }

        // The moment that chooses a game already plays it: nothing else draws in this moment, and the host would present an empty frame.
        if (screen == Screen.Playing && !wasPlaying)
        {
            RunGame();
        }

        switch (screen)
        {
            case Screen.Menu:
                DrawMenu();
                break;
            case Screen.Credits:
                DrawCredits();
                break;
            case Screen.Settings:
                DrawSettings();
                break;
            case Screen.Result:
                DrawResult();
                break;
        }

        // The buttons belong to the menu: the loop must not treat the back button as the end of the game.
        return null;
    }

    private void BuildItems()
    {
        items.Clear();
        if (CanContinue)
        {
            items.Add(MenuAction.Continue);
        }

        items.Add(MenuAction.NewGame);
        if (Rows.Count > 0 && Store is not null)
        {
            items.Add(MenuAction.Settings);
        }

        items.Add(MenuAction.Credits);
        items.Add(MenuAction.Exit);
        selected = Math.Max(0, Math.Min(selected, items.Count - 1));
    }

    private void OpenMenu()
    {
        screen = Screen.Menu;
        selected = 0;
        BuildItems();
    }

    private void PlayMoment()
    {
        if (buttons.WasPressed(ArcadeButton.Back))
        {
            OpenMenu();
            return;
        }

        RunGame();
    }

    private void RunGame()
    {
        game!.GameMoment();
        if (game.IsInGame)
        {
            return;
        }

        screen = Screen.Result;
        resultTicks = 0;
        if (result == YouWon)
        {
            gameContext.PlayYouWon();
        }
        else
        {
            gameContext.PlayGameOver();
        }
    }

    private void UpdateMenu()
    {
        if (buttons.WasPressed(ArcadeButton.Up))
        {
            selected = (selected + items.Count - 1) % items.Count;
            PlayTone(440, 15);
        }
        else if (buttons.WasPressed(ArcadeButton.Down))
        {
            selected = (selected + 1) % items.Count;
            PlayTone(440, 15);
        }
        else if (buttons.WasPressed(ArcadeButton.Center) || buttons.WasPressed(ArcadeButton.Secondary))
        {
            PlayTone(880, 30);
            Select(items[selected]);
        }
        else if (buttons.WasPressed(ArcadeButton.Back))
        {
            // Back goes back to the running game, or leaves the program from the main menu.
            Select(CanContinue ? MenuAction.Continue : MenuAction.Exit);
        }
    }

    private void Select(MenuAction action)
    {
        switch (action)
        {
            case MenuAction.Continue:
                EnterGame();
                break;
            case MenuAction.NewGame:
                StartGame();
                break;
            case MenuAction.Credits:
                screen = Screen.Credits;
                break;
            case MenuAction.Settings:
                screen = Screen.Settings;
                settingRow = 0;
                break;
            default:
                RequestStop();
                break;
        }
    }

    private void StartGame()
    {
        result = GameOver;
        var newGame = createGame(gameContext);
        newGame.OnGameOver += () => result = GameOver;
        newGame.OnWon += () => result = YouWon;
        game = newGame;
        EnterGame();
    }

    private void EnterGame()
    {
        // The key that chose the game is still down: the game must not take it for a press of its own.
        (game as ArcadeGameEngineBase)?.IgnoreHeldButtons();
        screen = Screen.Playing;
    }

    private void UpdateCredits()
    {
        if (buttons.WasPressed(ArcadeButton.Back) || buttons.WasPressed(ArcadeButton.Center) || buttons.WasPressed(ArcadeButton.Secondary))
        {
            OpenMenu();
            selected = items.IndexOf(MenuAction.Credits);
        }
    }

    // Up and down choose a setting (the last row goes back), left and right change it, the center button changes it
    // forward or goes back from the last row.
    private void UpdateSettings()
    {
        var listed = Rows;
        var rows = listed.Count + 1;
        if (buttons.WasPressed(ArcadeButton.Up))
        {
            settingRow = (settingRow + rows - 1) % rows;
            PlayTone(440, 15);
        }
        else if (buttons.WasPressed(ArcadeButton.Down))
        {
            settingRow = (settingRow + 1) % rows;
            PlayTone(440, 15);
        }
        else if (settingRow < listed.Count && (buttons.WasPressed(ArcadeButton.Left) || buttons.WasPressed(ArcadeButton.Right) ||
            buttons.WasPressed(ArcadeButton.Center) || buttons.WasPressed(ArcadeButton.Secondary)))
        {
            var setting = listed[settingRow];
            var step = buttons.WasPressed(ArcadeButton.Left) ? -1 : 1;
            var next = (setting.IndexIn(Store) + step + setting.Choices.Count) % setting.Choices.Count;
            Store?.WriteSetting(setting.Key, setting.Choices[next].Value);
            if (setting.Key == Audio.SoundLevel.Key && gameContext is ISoundVolumeContext sound)
            {
                // The volume at once: the tone of the change is heard with it.
                sound.SoundVolume = Audio.SoundLevel.Of(Store);
            }

            PlayTone(660, 20);
        }
        else if (buttons.WasPressed(ArcadeButton.Back) || (settingRow == listed.Count &&
            (buttons.WasPressed(ArcadeButton.Center) || buttons.WasPressed(ArcadeButton.Secondary))))
        {
            PlayTone(880, 30);
            OpenMenu();
            selected = items.IndexOf(MenuAction.Settings);
        }
    }

    private void UpdateResult()
    {
        resultTicks++;

        // A key that is still down from the game must not skip the result.
        var skipped = resultTicks > ResultLockedTicks
            && (buttons.WasPressed(ArcadeButton.Center) || buttons.WasPressed(ArcadeButton.Secondary) || buttons.WasPressed(ArcadeButton.Back));
        if (skipped || resultTicks >= ResultLength)
        {
            game = null;
            OpenMenu();
        }
    }

    private void DrawMenu()
    {
        DrawBackdrop();

        var titleHeight = TextHeight(FontType.Big);
        var itemHeight = TextHeight(FontType.Normal);
        var headHeight = titleHeight + itemHeight * 1.5f;

        // The hint stays at the bottom of the screen, the title and the items share the room above it.
        // A small screen closes the gaps between the items first.
        var room = gameContext.ScreenHeight - itemHeight * 1.5f;
        var gap = MathF.Max(0f, MathF.Min(itemHeight * 0.5f, (room - headHeight - items.Count * itemHeight) / items.Count));
        var total = headHeight + items.Count * (itemHeight + gap);
        var y = MathF.Max(0f, (room - total) / 2f);

        DrawTitle(title, y);
        y += headHeight;

        var barWidth = items.Max(item => TextWidth(Label(item), FontType.Normal)) + itemHeight * 2f;
        var barLeft = (gameContext.ScreenWidth - barWidth) / 2f;
        for (var i = 0; i < items.Count; i++)
        {
            var label = Label(items[i]);
            if (i == selected)
            {
                float barTop = y - gap / 2f;
                float barHeight = itemHeight + gap;
                gameContext.DrawBox(barLeft, barTop, barWidth, barHeight, true, Appearance.Selected);
                if (Appearance.SelectionAccent is Color accent)
                {
                    gameContext.DrawBox(MathF.Max(0f, barLeft), barTop, MathF.Max(1f, itemHeight * 0.1f), barHeight, true, accent);
                }
            }

            DrawCentered(label, y, FontType.Normal, i == selected ? Appearance.SelectedText : Appearance.Item);
            y += itemHeight + gap;
        }

        // On a screen that is too small for the hint, it would be drawn over the last item.
        if (y - gap <= room)
        {
            DrawCentered("Up / Down: choose    Space: select", room, FontType.Normal, Appearance.Hint);
        }
    }

    private void DrawSettings()
    {
        var listed = Rows;
        DrawBackdrop();

        var titleHeight = TextHeight(FontType.Big);
        var itemHeight = TextHeight(FontType.Normal);
        var headHeight = titleHeight + itemHeight * 1.5f;
        var rows = listed.Count + 1;

        // Like the menu: the hint stays at the bottom, and a small screen closes the gaps first.
        var room = gameContext.ScreenHeight - itemHeight * 1.5f;
        var gap = MathF.Max(0f, MathF.Min(itemHeight * 0.4f, (room - headHeight - rows * itemHeight) / rows));
        var total = headHeight + rows * (itemHeight + gap);
        var y = MathF.Max(0f, (room - total) / 2f);
        DrawTitle("Settings", y);
        y += headHeight;
        var lines = listed.Select(setting => $"{setting.Name}:  < {setting.Choices[setting.IndexIn(Store)].Label} >").Append("Back").ToList();
        var barWidth = lines.Max(line => TextWidth(line, FontType.Normal)) + itemHeight * 2f;
        var barLeft = (gameContext.ScreenWidth - barWidth) / 2f;
        for (var i = 0; i < lines.Count; i++)
        {
            if (i == settingRow)
            {
                gameContext.DrawBox(barLeft, y - gap / 2f, barWidth, itemHeight + gap, true, Appearance.Selected);
                if (Appearance.SelectionAccent is Color accent)
                {
                    gameContext.DrawBox(MathF.Max(0f, barLeft), y - gap / 2f, MathF.Max(1f, itemHeight * 0.1f), itemHeight + gap, true, accent);
                }
            }

            DrawCentered(lines[i], y, FontType.Normal, i == settingRow ? Appearance.SelectedText : Appearance.Item);
            y += itemHeight + gap;
        }

        if (y - gap <= room)
        {
            DrawCentered("Up / Down: choose    Left / Right: change    Esc: back", room, FontType.Normal, Appearance.Hint);
        }
    }

    private void DrawCredits()
    {
        DrawBackdrop();

        var titleHeight = TextHeight(FontType.Big);
        var itemHeight = TextHeight(FontType.Normal);
        var headHeight = titleHeight + itemHeight * 1.5f;

        // Like the menu: the hint stays at the bottom, and a small screen packs the lines closer together.
        var room = gameContext.ScreenHeight - itemHeight * 1.5f;
        var lineHeight = MathF.Max(itemHeight, MathF.Min(itemHeight * 1.4f, (room - headHeight) / Math.Max(1, credits.Count)));
        var total = headHeight + credits.Count * lineHeight;
        var y = MathF.Max(0f, (room - total) / 2f);

        DrawTitle("Credits", y);
        y += headHeight;
        foreach (var line in credits)
        {
            DrawCentered(line, y, FontType.Normal, Appearance.Item);
            y += lineHeight;
        }

        if (y <= room)
        {
            DrawCentered("Space: back", room, FontType.Normal, Appearance.Hint);
        }
    }

    private void DrawResult()
    {
        DrawBackdrop();

        var titleHeight = TextHeight(FontType.Big);
        var itemHeight = TextHeight(FontType.Normal);
        var lines = game is ArcadeGameEngineBase arcade ? 2 : 1;
        var y = MathF.Max(0f, (gameContext.ScreenHeight - titleHeight - lines * itemHeight * 1.5f) / 2f);

        DrawTitle(result, y);
        y += titleHeight + itemHeight * 0.5f;
        if (game is ArcadeGameEngineBase scored)
        {
            DrawCentered(scored.ResultLine, y, FontType.Normal, Appearance.Item);
        }

        DrawCentered("Space: menu", gameContext.ScreenHeight - itemHeight * 1.5f, FontType.Normal, Appearance.Hint);
    }

    // A dark gradient from the top to the bottom, made of thin bands.
    private void DrawBackdrop()
    {
        if (Appearance.Backdrop is { } draw)
        {
            draw(gameContext);
            return;
        }

        var topColor = Appearance.BackdropTop;
        var bottomColor = Appearance.BackdropBottom;
        var bandHeight = gameContext.ScreenHeight / (float)BackdropBands;
        for (var i = 0; i < BackdropBands; i++)
        {
            var amount = i / (float)(BackdropBands - 1);
            var color = Color.FromArgb(
                (int)(topColor.R + (bottomColor.R - topColor.R) * amount),
                (int)(topColor.G + (bottomColor.G - topColor.G) * amount),
                (int)(topColor.B + (bottomColor.B - topColor.B) * amount));
            var top = i * bandHeight;
            gameContext.DrawBox(0f, top, gameContext.ScreenWidth, i == BackdropBands - 1 ? gameContext.ScreenHeight - top : bandHeight + 1f, true, color);
        }
    }

    private void DrawTitle(string text, float y)
    {
        // A small text (on a terminal, where one character is one pixel) would only get blurred by a shadow.
        var shadow = TextHeight(FontType.Big) / 16f;
        if (shadow >= 1f)
        {
            DrawCentered(text, y + shadow, FontType.Big, Appearance.TitleShadow, shadow);
        }

        DrawCentered(text, y, FontType.Big, Appearance.Title);
    }

    private void DrawCentered(string text, float y, FontType fontType, Color color, float shift = 0f)
    {
        // A text that is longer than the screen starts at the left edge.
        var width = TextWidth(text, fontType);
        gameContext.DrawLabel(MathF.Max(0f, (gameContext.ScreenWidth - width) / 2f + shift), MathF.Max(0f, y), text, fontType, color);
    }

    private float TextWidth(string text, FontType fontType)
    {
        if (gameContext is ITextMeasureContext measure)
        {
            return measure.MeasureText(text, fontType).Width;
        }

        return text.Length * FontSize(fontType) * 0.55f;
    }

    private float TextHeight(FontType fontType)
    {
        if (gameContext is ITextMeasureContext measure)
        {
            return measure.MeasureText("Ag", fontType).Height;
        }

        return FontSize(fontType) * 1.25f;
    }

    private static float FontSize(FontType fontType)
    {
        var size = new TextPrimitive(0f, 0f, "A", fontType).Layout.FontSize;
        return size > 0f ? size : 12f;
    }

    private static string Label(MenuAction action)
    {
        return action switch
        {
            MenuAction.Continue => "Continue",
            MenuAction.NewGame => "New Game",
            MenuAction.Settings => "Settings",
            MenuAction.Credits => "Credits",
            _ => "Exit"
        };
    }

    private void PlayTone(int frequency, int durationMilliseconds)
    {
        if (gameContext is ISoundEffectContext soundEffects)
        {
            soundEffects.PlayTone(frequency, durationMilliseconds);
        }
    }
}

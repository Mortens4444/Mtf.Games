using System.Globalization;

namespace EmojiWilds;

/// <summary>
/// Draws the screens of the game into a <see cref="Screen"/>.
/// </summary>
internal static class Renderer
{
    /// <summary>
    /// The status rows above the map. A row for the messages goes below the map, and the last row of the terminal stays empty.
    /// </summary>
    public const int HudRows = 2;
    private const int MaxMapWidth = 40;
    private const int MaxMapHeight = 22;
    private const double SeenLight = 0.4;

    private static readonly string[] ParadeAnimals =
    [
        Glyphs.Squirrel, Glyphs.Camel, Glyphs.Donkey, Glyphs.Poodle, Glyphs.Penguin, Glyphs.Phoenix, Glyphs.Turtle, Glyphs.Fish,
        Glyphs.LadyBeetle, Glyphs.Bee, Glyphs.Ant, Glyphs.Elephant, Glyphs.Pig, Glyphs.Dog, Glyphs.Rooster, Glyphs.Monkey,
        Glyphs.Sheep, Glyphs.Goat, Glyphs.Ram, Glyphs.Horse, Glyphs.Snake, Glyphs.Snail, Glyphs.Whale, Glyphs.Crocodile,
        Glyphs.Dragon, Glyphs.BlackCat, Glyphs.Cat, Glyphs.Rabbit, Glyphs.Leopard, Glyphs.Tiger, Glyphs.Cow, Glyphs.WaterBuffalo,
        Glyphs.Ox, Glyphs.Mouse, Glyphs.Rat
    ];

    private static readonly string[] ParadePlaces =
    [
        Glyphs.Tornado, Glyphs.Mosque, Glyphs.Kaaba, Glyphs.Castle, Glyphs.Factory, Glyphs.School, Glyphs.DepartmentStore,
        Glyphs.Storm, Glyphs.Shop, Glyphs.HeartHotel, Glyphs.Hotel, Glyphs.Bank, Glyphs.Hospital, Glyphs.PostOffice, Glyphs.Volcano,
        Glyphs.Office, Glyphs.HouseWithGarden, Glyphs.House, Glyphs.Stadium, Glyphs.Park, Glyphs.Portal, Glyphs.Island,
        Glyphs.Desert, Glyphs.Temple, Glyphs.Ruin, Glyphs.Mountain
    ];

    private static readonly string[] ParadeThings =
    [
        Glyphs.Knife, Glyphs.HotDog, Glyphs.HotPepper, Glyphs.Bow, Glyphs.Tulip, Glyphs.Rose, Glyphs.Hammer, Glyphs.RiceEar,
        Glyphs.Corn, Glyphs.Wrench, Glyphs.Clover, Glyphs.Herb, Glyphs.Fire, Glyphs.Mushroom, Glyphs.BrownMushroom, Glyphs.Flashlight,
        Glyphs.Tomato, Glyphs.Eggplant, Glyphs.Key, Glyphs.Grapes, Glyphs.Melon, Glyphs.Locked, Glyphs.Watermelon, Glyphs.Tangerine,
        Glyphs.Unlocked, Glyphs.Lemon, Glyphs.Lime, Glyphs.Gift, Glyphs.Banana, Glyphs.Pineapple, Glyphs.Cake, Glyphs.RedApple,
        Glyphs.GreenApple, Glyphs.Balloon, Glyphs.Pear, Glyphs.Peach, Glyphs.Backpack, Glyphs.Cherries, Glyphs.Strawberry,
        Glyphs.Hamburger, Glyphs.Pizza, Glyphs.Meat, Glyphs.Poultry, Glyphs.RiceCracker, Glyphs.RiceBall, Glyphs.Rice, Glyphs.Curry,
        Glyphs.Spaghetti, Glyphs.Bread, Glyphs.Fries, Glyphs.SweetPotato, Glyphs.Sushi, Glyphs.ShavedIce, Glyphs.IceCream,
        Glyphs.Doughnut, Glyphs.Cookie, Glyphs.Chocolate, Glyphs.Candy, Glyphs.Lollipop, Glyphs.Custard, Glyphs.Honey,
        Glyphs.Shortcake, Glyphs.Wine, Glyphs.Cocktail, Glyphs.TropicalDrink, Glyphs.Beer, Glyphs.Popcorn
    ];

    private static readonly string[] HelpIntro =
    [
        "Arrows or WASD walk, Space shoots an arrow, F breathes fire.",
        "P pauses, H shows this page, Esc opens the pause menu.",
        $"Eat the foods of a level to open the {Glyphs.Portal} portal, then step into it.",
        $"On the mountains a {Glyphs.Dragon} dragon guards the portal: beat it first.",
        $"{Glyphs.Energy} Energy drains as you go. When it is gone, you lose hearts.",
        "Bump into a hunter with a weapon to fight it. Bare paws only get you bitten.",
        $"Hide in the {Glyphs.RiceEar} tall grass: hunters lose your track there."
    ];

    private static readonly (string Glyph, string Text)[] HelpItems =
    [
        (Glyphs.Knife, "knife: fight the hunters you bump into"),
        (Glyphs.Hammer, $"hammer: hits harder, breaks {Glyphs.Ruin} ruins"),
        (Glyphs.Bow, "bow: five arrows, Space shoots"),
        (Glyphs.Fire, $"fire: three breaths, F, burns {Glyphs.RiceEar}"),
        (Glyphs.Key, $"key: opens the {Glyphs.Locked} vault"),
        (Glyphs.Gift, "gift: a surprise"),
        (Glyphs.Cake, "cake: food and full energy"),
        (Glyphs.Wrench, "wrench: every heart back"),
        (Glyphs.Clover, "clover: one more heart"),
        (Glyphs.Flashlight, "flashlight: see farther at night"),
        (Glyphs.Balloon, "balloon: float over the water"),
        (Glyphs.Backpack, "backpack: carry twice the ammo"),
        (Glyphs.Mushroom, "red mushroom: rampage, hunters flee"),
        (Glyphs.BrownMushroom, "brown mushroom: poison"),
        (Glyphs.HotPepper, "pepper: food and two fire breaths"),
        (Glyphs.Phoenix, "phoenix: one more life"),
        ($"{Glyphs.Wine}{Glyphs.Beer}", "drinks: the controls are reversed"),
        (Glyphs.Storm, "storm: lightning where the ground flashes"),
        (Glyphs.Tornado, "tornado: throws you across the map"),
        (Glyphs.Volcano, "volcano: spits lava when it glows")
    ];

    /// <summary>
    /// The map size for a screen of the given columns and rows: a cell is two columns wide, and the status rows need room as well.
    /// </summary>
    public static (int Width, int Height) MapSizeFor(int columns, int rows) => (
        Math.Clamp((columns - 2) / 2, LevelGenerator.MinWidth, MaxMapWidth),
        Math.Clamp(rows - HudRows - 2, LevelGenerator.MinHeight, MaxMapHeight));

    public static bool Fits(int columns, int rows, Level level) =>
        columns >= level.Width * 2 + 2 && rows >= level.Height + HudRows + 2;

    public static void Title(Screen screen, int frame, int bestScore)
    {
        var middle = screen.Height / 2;
        Parade(screen, middle - 8, ParadeAnimals, frame, 1);
        var title = "E M O J I   W I L D S";
        var column = screen.Center(middle - 5, title, Palette.Gold);
        screen.Text(middle - 5, column - 4, Glyphs.Portal, Palette.Text);
        screen.Text(middle - 5, column + title.Length + 2, Glyphs.Portal, Palette.Text);
        screen.Center(middle - 3, "Eat, explore and survive among the beasts of the wilds.", Palette.Dim);
        screen.Center(middle, "Enter  start        H  help        Esc  quit", Palette.Text);
        if (bestScore > 0)
        {
            screen.Center(middle + 2, $"{Glyphs.Trophy} Best score {bestScore.ToString(CultureInfo.InvariantCulture)}", Palette.Gold);
        }

        Parade(screen, middle + 5, ParadePlaces, frame / 2, 1);
        Parade(screen, middle + 7, ParadeThings, frame, -1);
    }

    public static void HeroSelect(Screen screen, int selected, int frame)
    {
        var heroes = Heroes.All;
        var middle = screen.Height / 2;
        screen.Center(middle - 6, "Choose your hero", Palette.Gold);
        const int spacing = 12;
        var start = screen.Width / 2 - (heroes.Length - 1) * spacing / 2;
        for (var i = 0; i < heroes.Length; i++)
        {
            var center = start + i * spacing;
            var isSelected = i == selected;
            var row = isSelected && frame / 4 % 2 == 0 ? middle - 4 : middle - 3;
            if (isSelected)
            {
                screen.Text(middle - 4, center - 4, "        ", Palette.Text, Palette.Highlight);
                screen.Text(middle - 3, center - 4, "        ", Palette.Text, Palette.Highlight);
                screen.Text(middle - 3, center - 6, "»", Palette.Gold);
                screen.Text(middle - 3, center + 5, "«", Palette.Gold);
            }

            screen.Text(row, center - 1, heroes[i].Glyph, Palette.Text, isSelected ? Palette.Highlight : Palette.Background);
            var name = heroes[i].Name;
            screen.Text(middle - 1, center - name.Length / 2, name, isSelected ? Palette.Gold : Palette.Dim);
        }

        var hero = heroes[selected];
        screen.Center(middle + 2, hero.Description, Palette.Text);
        screen.Center(middle + 4, string.Concat(Enumerable.Repeat(Glyphs.Heart, hero.Hearts)), Palette.Text);
        screen.Center(middle + 7, "Left / Right  choose        Enter  start        Esc  back", Palette.Dim);
    }

    public static void Help(Screen screen)
    {
        var row = 1;
        screen.Center(row, "How to play", Palette.Gold);
        row += 2;
        foreach (var line in HelpIntro)
        {
            screen.Center(row++, line, Palette.Text);
        }

        row++;
        var twoColumns = screen.Width >= 96;
        var columnWidth = 46;
        var left = Math.Max(0, (screen.Width - (twoColumns ? columnWidth * 2 : columnWidth)) / 2);
        for (var i = 0; i < HelpItems.Length; i++)
        {
            var (glyph, text) = HelpItems[i];
            var itemRow = row + (twoColumns ? i / 2 : i);
            var column = left + (twoColumns ? i % 2 * columnWidth : 0);
            column = screen.Text(itemRow, column, glyph, Palette.Text);
            screen.Text(itemRow, column + 1, text, Palette.Dim);
        }

        screen.Center(screen.Height - 2, "Press any key", Palette.Gold);
    }

    public static void TooSmall(Screen screen, Level level)
    {
        var middle = screen.Height / 2;
        screen.Center(middle - 1, "The window is too small for this map.", Palette.Gold);
        screen.Center(middle + 1, $"It needs {level.Width * 2 + 2} x {level.Height + HudRows + 2}, now it is {screen.Width} x {screen.Height}.", Palette.Text);
    }

    public static void GameOver(Screen screen, Game game, int bestScore, bool newBest)
    {
        var middle = screen.Height / 2;
        var theme = game.Level.Theme;
        screen.Center(middle - 6, "G A M E   O V E R", Palette.Red);
        screen.Center(middle - 4, game.Message, Palette.Text);
        screen.Center(middle - 2, $"{game.Hero.Glyph} The {game.Hero.Name.ToLowerInvariant()} reached level {game.Level.Number}, {theme.Icon} {theme.Name}.", Palette.Dim);
        screen.Center(middle, $"{Glyphs.Trophy} Score {game.Score.ToString(CultureInfo.InvariantCulture)}", Palette.Gold);
        screen.Center(middle + 2, newBest ? $"{Glyphs.Sparkles} New best score! {Glyphs.Sparkles}" : $"Best score {bestScore.ToString(CultureInfo.InvariantCulture)}", newBest ? Palette.Gold : Palette.Dim);
        screen.Center(middle + 5, "Enter  title        Esc  quit", Palette.Text);
    }

    /// <summary>
    /// The running game: the status rows, the map and the message row. The pause and the end of a level are drawn over the map.
    /// </summary>
    public static void DrawGame(Screen screen, Game game, int frame, string[]? banner = null, string? footer = null)
    {
        var level = game.Level;
        var left = Math.Max(0, (screen.Width - level.Width * 2) / 2);
        screen.SetGrid(left, HudRows, level.Width, level.Height);

        var light = Light(game);
        bool Lit(Position p) => light == null || light[p.Y * level.Width + p.X] >= SeenLight;

        foreach (var position in level.Positions())
        {
            screen.Cell(position) = Terrain(level, position, frame);
        }

        foreach (var item in level.Items)
        {
            screen.Cell(item.Position) = screen.Cell(item.Position) with { Glyph = item.Type.Glyph };
        }

        foreach (var animal in level.Animals)
        {
            ref var cell = ref screen.Cell(animal.Position);
            var background = animal.Flash > 0 ? Palette.Mix(cell.Background, Palette.Red, 0.6) : cell.Background;
            if (animal.Type.Behavior == Behavior.Boss)
            {
                background = Palette.Mix(background, Palette.Lava, 0.35);
            }

            cell = new CellView(animal.Type.Glyph, background, Palette.Text);
        }

        if (light != null)
        {
            Darken(screen, level, light);
        }

        // The portal can be seen in the dark as well: it is the goal.
        var pulse = 0.5 + 0.5 * Math.Sin(frame * 0.5);
        screen.Cell(level.Portal) = new CellView(
            Glyphs.Portal,
            game.PortalIsOpen ? Palette.Mix(Palette.PortalOpen, 0xC0A0FF, pulse) : Palette.PortalClosed,
            Palette.Text);

        DrawHazards(screen, level, frame, Lit);
        DrawProjectiles(screen, level, Lit);
        DrawPlayer(screen, game, frame);
        DrawHud(screen, game, left, level.Width * 2);

        var messageRow = HudRows + level.Height;
        if (footer != null)
        {
            screen.Text(messageRow, left, footer, Palette.Gold);
        }
        else if (game.MessageTimer > 0)
        {
            screen.Text(messageRow, left, game.Message, Palette.Text);
        }
        else
        {
            screen.Text(messageRow, left, "Arrows/WASD walk  Space arrow  F fire  P pause  H help  Esc menu", Palette.Dim);
        }

        if (banner != null)
        {
            Banner(screen, banner);
        }
    }

    private static CellView Terrain(Level level, Position position, int frame)
    {
        var tile = level[position];
        var theme = level.Theme;
        var shade = 0.94 + tile.Noise * 0.04;
        var ground = Palette.Shade(theme.Ground, shade);
        switch (tile.Kind)
        {
            case TileKind.Water:
                // A slow glint runs over the water.
                var glint = (position.X * 3 + position.Y * 5 + frame / 3) % 11 == 0 ? 1.18 : 1.0;
                return new CellView(Glyphs.Empty, Palette.Shade(theme.Water, shade * glint), Palette.Text);
            case TileKind.TallGrass:
                return new CellView(tile.Glyph ?? Glyphs.RiceEar, Palette.Shade(ground, 0.8), Palette.Text);
            case TileKind.Wall:
            case TileKind.Ruin:
            case TileKind.Volcano:
                return new CellView(tile.Glyph ?? Glyphs.Empty, Palette.Shade(ground, 0.72), Palette.Text);
            case TileKind.LockedDoor:
            case TileKind.OpenDoor:
                return new CellView(tile.Glyph ?? Glyphs.Empty, Palette.Shade(ground, 0.6), Palette.Text);
            default:
                return new CellView(tile.Glyph ?? Glyphs.Empty, ground, Palette.Text);
        }
    }

    /// <summary>
    /// The light at night: the player carries a small light (a bigger one with the flashlight), and lightning,
    /// a glowing volcano, fire and the open portal light up their surroundings.
    /// </summary>
    private static double[]? Light(Game game)
    {
        var level = game.Level;
        if (!level.Theme.Night)
        {
            return null;
        }

        var light = new double[level.Width * level.Height];
        AddLight(light, level, game.Player, game.HasFlashlight ? 8 : 4.5);
        foreach (var hazard in level.Hazards)
        {
            if (hazard.Kind == HazardKind.Storm && hazard.Flash > 0)
            {
                AddLight(light, level, hazard.Position, 3);
            }
            else if (hazard.Kind == HazardKind.Volcano && hazard.IsWarning)
            {
                AddLight(light, level, hazard.Position, 1.5);
            }
        }

        foreach (var projectile in level.Projectiles)
        {
            if (projectile.Kind != ProjectileKind.Arrow)
            {
                AddLight(light, level, projectile.Position, 1.2);
            }
        }

        if (game.PortalIsOpen)
        {
            AddLight(light, level, level.Portal, 1.5);
        }

        return light;
    }

    private static void AddLight(double[] light, Level level, Position center, double radius)
    {
        var reach = (int)Math.Ceiling(radius + 2);
        for (var y = center.Y - reach; y <= center.Y + reach; y++)
        {
            for (var x = center.X - reach; x <= center.X + reach; x++)
            {
                var position = new Position(x, y);
                if (!level.Contains(position))
                {
                    continue;
                }

                var value = Math.Clamp((radius + 1.5 - position.Distance(center)) / 2, 0, 1);
                var index = y * level.Width + x;
                light[index] = Math.Max(light[index], value);
            }
        }
    }

    /// <summary>
    /// Hides what lies in the dark. The buildings, the mountains and the volcanoes stay visible as dark shapes, so the map can be found.
    /// </summary>
    private static void Darken(Screen screen, Level level, double[] light)
    {
        foreach (var position in level.Positions())
        {
            var amount = light[position.Y * level.Width + position.X];
            if (amount >= 1)
            {
                continue;
            }

            ref var cell = ref screen.Cell(position);
            var background = Palette.Mix(Palette.Shade(cell.Background, 0.12), cell.Background, amount);
            var landmark = level[position].Kind is TileKind.Wall or TileKind.Volcano or TileKind.LockedDoor or TileKind.OpenDoor;
            cell = new CellView(amount >= SeenLight || landmark ? cell.Glyph : Glyphs.Empty, background, cell.Foreground);
        }
    }

    private static void DrawHazards(Screen screen, Level level, int frame, Func<Position, bool> lit)
    {
        foreach (var hazard in level.Hazards)
        {
            switch (hazard.Kind)
            {
                case HazardKind.Volcano when hazard.IsWarning:
                {
                    ref var cell = ref screen.Cell(hazard.Position);
                    cell = new CellView(Glyphs.Volcano, Palette.Mix(cell.Background, Palette.Lava, frame % 4 < 2 ? 0.8 : 0.5), Palette.Text);
                    break;
                }

                case HazardKind.Storm:
                    if (hazard.Flash > 0 || hazard.IsWarning)
                    {
                        var color = hazard.Flash > 0 ? 0xFFFFFF : Palette.Lightning;
                        var amount = hazard.Flash > 0 ? 0.85 : frame % 4 < 2 ? 0.55 : 0.3;
                        for (var dy = -1; dy <= 1; dy++)
                        {
                            for (var dx = -1; dx <= 1; dx++)
                            {
                                var position = hazard.Position.Offset(dx, dy);
                                if (level.Contains(position))
                                {
                                    ref var cell = ref screen.Cell(position);
                                    cell = cell with { Background = Palette.Mix(cell.Background, color, amount) };
                                }
                            }
                        }
                    }

                    screen.Cell(hazard.Position) = screen.Cell(hazard.Position) with { Glyph = Glyphs.Storm };
                    break;

                case HazardKind.Tornado when lit(hazard.Position):
                {
                    ref var cell = ref screen.Cell(hazard.Position);
                    cell = new CellView(Glyphs.Tornado, Palette.Mix(cell.Background, 0xB0B0B0, 0.3), Palette.Text);
                    break;
                }
            }
        }
    }

    private static void DrawProjectiles(Screen screen, Level level, Func<Position, bool> lit)
    {
        foreach (var projectile in level.Projectiles)
        {
            ref var cell = ref screen.Cell(projectile.Position);
            switch (projectile.Kind)
            {
                case ProjectileKind.Arrow:
                    if (lit(projectile.Position))
                    {
                        cell = cell with { Glyph = ArrowGlyph(projectile), Foreground = Palette.Arrow };
                    }

                    break;
                case ProjectileKind.Fire:
                    cell = cell with { Glyph = Glyphs.Fire };
                    break;
                default:
                    cell = new CellView(Glyphs.Fire, Palette.Mix(cell.Background, Palette.Lava, 0.6), Palette.Text);
                    break;
            }
        }
    }

    private static string ArrowGlyph(Projectile projectile) => (projectile.Dx, projectile.Dy) switch
    {
        (1, 0) => "─>",
        (-1, 0) => "<─",
        (0, -1) => " ↑",
        _ => " ↓"
    };

    private static void DrawPlayer(Screen screen, Game game, int frame)
    {
        ref var cell = ref screen.Cell(game.Player);
        var background = cell.Background;
        if (game.Rampage > 0)
        {
            background = frame % 4 < 2 ? Palette.Gold : 0xFF9A3C;
        }
        else if (game.Invulnerable > 0 && frame % 4 < 2)
        {
            background = Palette.Mix(background, 0xFFFFFF, 0.55);
        }
        else if (game.Float > 0 && game.Level[game.Player].Kind == TileKind.Water && game.Hero.Perk != Perk.Swimmer)
        {
            background = Palette.Sky;
        }
        else if (game.IsHidden)
        {
            background = Palette.Shade(background, 0.6);
        }
        else if (game.Dizzy > 0)
        {
            background = Palette.Mix(background, 0xB060E0, 0.45);
        }

        cell = new CellView(game.Hero.Glyph, background, Palette.Text);
    }

    private static void DrawHud(Screen screen, Game game, int left, int width)
    {
        var level = game.Level;
        var column = left;
        for (var i = 0; i < game.MaxHearts; i++)
        {
            column = screen.Text(0, column, i < game.Hearts ? Glyphs.Heart : Glyphs.EmptyHeart, Palette.Text);
        }

        column = screen.Text(0, column + 2, Glyphs.Energy, Palette.Text) + 1;
        const int bar = 10;
        var filled = (game.Energy * bar + Game.MaxEnergy - 1) / Game.MaxEnergy;
        var energyColor = game.Energy > 50 ? Palette.Green : game.Energy > 20 ? Palette.Gold : Palette.Red;
        column = screen.Text(0, column, new string('█', filled), energyColor);
        column = screen.Text(0, column, new string('░', bar - filled), Palette.Dim);
        column = screen.Text(0, column + 3, $"{Glyphs.Trophy} {game.Score.ToString(CultureInfo.InvariantCulture)}", Palette.Gold);

        var place = $"Level {level.Number} {level.Theme.Icon} {level.Theme.Name}";
        if (left + width - TextWidth.Of(place) <= column + 2)
        {
            place = $"L{level.Number} {level.Theme.Icon}";
        }

        screen.Text(0, Math.Max(column + 2, left + width - TextWidth.Of(place)), place, Palette.Text);

        column = left;
        var boss = game.Boss;
        if (game.PortalIsOpen)
        {
            column = screen.Text(1, column, $"{Glyphs.Portal} open!", Palette.Green);
        }
        else
        {
            column = screen.Text(1, column, $"{Glyphs.Portal} {Math.Min(game.FoodEaten, level.FoodGoal)}/{level.FoodGoal}", Palette.Text);
            if (boss != null)
            {
                column = screen.Text(1, column + 1, $"{boss.Type.Glyph} {boss.Hp}", Palette.Red);
            }
        }

        column += 2;
        if (game.Weapon != Weapon.None)
        {
            column = screen.Text(1, column, game.Weapon == Weapon.Knife ? Glyphs.Knife : Glyphs.Hammer, Palette.Text) + 2;
        }

        column = screen.Text(1, column, $"{Glyphs.Bow} {game.Arrows}", game.Arrows > 0 ? Palette.Text : Palette.Dim) + 2;
        column = screen.Text(1, column, $"{Glyphs.Fire} {game.FireCharges}", game.FireCharges > 0 ? Palette.Text : Palette.Dim) + 2;
        if (game.Keys > 0)
        {
            column = screen.Text(1, column, $"{Glyphs.Key} {game.Keys}", Palette.Text) + 2;
        }

        if (game.HasFlashlight)
        {
            column = screen.Text(1, column, Glyphs.Flashlight, Palette.Text) + 2;
        }

        if (game.HasBackpack)
        {
            column = screen.Text(1, column, Glyphs.Backpack, Palette.Text) + 2;
        }

        if (game.ExtraLives > 0)
        {
            column = screen.Text(1, column, $"{Glyphs.Phoenix} {game.ExtraLives}", Palette.Text) + 2;
        }

        column = Effect(screen, column, Glyphs.Dizzy, game.Dizzy);
        column = Effect(screen, column, Glyphs.Mushroom, game.Rampage);
        Effect(screen, column, Glyphs.Balloon, game.Float);
    }

    private static int Effect(Screen screen, int column, string glyph, int ticks)
    {
        if (ticks <= 0)
        {
            return column;
        }

        var seconds = (ticks + Game.TicksPerSecond - 1) / Game.TicksPerSecond;
        return screen.Text(1, column, $"{glyph} {seconds}s", Palette.Cyan) + 2;
    }

    /// <summary>
    /// A box over the middle of the map. The lines are plain text: every map cell takes two of their characters.
    /// </summary>
    private static void Banner(Screen screen, string[] lines)
    {
        var cells = Math.Min(screen.GridWidth, (lines.Max(line => line.Length) + 7) / 2);
        var x0 = (screen.GridWidth - cells) / 2;
        var y0 = (screen.GridHeight - lines.Length) / 2 - 1;
        for (var row = -1; row <= lines.Length; row++)
        {
            var y = y0 + row + 1;
            if (y < 0 || y >= screen.GridHeight)
            {
                continue;
            }

            var line = row >= 0 && row < lines.Length ? lines[row] : string.Empty;
            var padding = Math.Max(0, cells * 2 - line.Length);
            var text = (new string(' ', padding / 2) + line).PadRight(cells * 2)[..(cells * 2)];
            var color = row == 0 ? Palette.Gold : Palette.Text;
            for (var x = 0; x < cells; x++)
            {
                screen.Cell(x0 + x, y) = new CellView(text.Substring(x * 2, 2), Palette.Panel, color);
            }
        }
    }

    private static void Parade(Screen screen, int row, string[] glyphs, int frame, int direction)
    {
        if (row < 0 || row >= screen.Height)
        {
            return;
        }

        const int spacing = 4;
        var span = Math.Max(glyphs.Length * spacing, screen.Width + spacing);
        for (var i = 0; i < glyphs.Length; i++)
        {
            var column = ((i * spacing + frame / 2 * direction) % span + span) % span;
            if (column + 2 < screen.Width)
            {
                screen.Text(row, column, glyphs[i], Palette.Text);
            }
        }
    }
}

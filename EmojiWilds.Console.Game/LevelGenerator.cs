namespace EmojiWilds.Console.Game;

/// <summary>
/// Builds the random map of a level: ponds, buildings, ruins, plants, a locked vault with treasures, the portal,
/// the food, the animals and the hazards of the theme.
/// </summary>
internal static class LevelGenerator
{
    public const int MinWidth = 20;
    public const int MinHeight = 12;
    private const int VaultWidth = 5;
    private const int VaultHeight = 4;
    private const int InitialFood = 7;
    private const int Attempts = 60;

    public static Level Generate(int width, int height, int number, Random random)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(width, MinWidth);
        ArgumentOutOfRangeException.ThrowIfLessThan(height, MinHeight);
        ArgumentOutOfRangeException.ThrowIfLessThan(number, 1);

        for (var attempt = 0; attempt < Attempts; attempt++)
        {
            var level = TryBuildMap(width, height, number, random, attempt < Attempts - 1);
            if (level != null)
            {
                Populate(level, random);
                return level;
            }
        }

        throw new InvalidOperationException("No playable map could be built.");
    }

    /// <summary>
    /// The things that can turn up on a level besides the food.
    /// </summary>
    public static List<ItemType> BonusPool(Theme theme)
    {
        List<ItemType> pool =
        [
            Items.Bow, Items.Bow, Items.Fire, Items.Gift, Items.Gift, Items.Clover,
            Items.Knife, Items.Hammer, Items.Wrench, Items.Backpack
        ];

        if (theme.Ponds > 0)
        {
            pool.Add(Items.Balloon);
        }

        pool.AddRange(theme.Treats);
        pool.AddRange(theme.Treats);
        return pool;
    }

    /// <summary>
    /// One attempt. Null when the map is not good enough to play; the last attempt leaves out the water and most buildings, so it never fails.
    /// </summary>
    private static Level? TryBuildMap(int width, int height, int number, Random random, bool full)
    {
        var theme = Themes.ForLevel(number);
        var level = new Level(width, height, theme, number);
        var area = width * height;
        foreach (var position in level.Positions())
        {
            level[position] = new Tile { Kind = TileKind.Ground, Noise = (byte)random.Next(4) };
        }

        level.Start = new Position(2, height / 2);
        var vault = new Position(random.Next(width / 3, width - VaultWidth - 1), random.Next(1, height - VaultHeight - 1));

        bool Reserved(Position p) =>
            p.ChebyshevDistance(level.Start) <= 2 ||
            (p.X >= vault.X - 1 && p.X <= vault.X + VaultWidth && p.Y >= vault.Y - 1 && p.Y <= vault.Y + VaultHeight);

        Position RandomCell() => new(random.Next(width), random.Next(height));

        void Set(Position p, TileKind kind, string? glyph)
        {
            if (level.Contains(p) && !Reserved(p) && level[p].Kind == TileKind.Ground)
            {
                level[p].Kind = kind;
                level[p].Glyph = glyph;
            }
        }

        if (full)
        {
            // A pond is a random walk. The size is given for a 36x20 map and grows with the map.
            for (var i = 0; i < theme.Ponds; i++)
            {
                var size = theme.PondSize * area / 720 * random.Next(75, 126) / 100;
                var current = RandomCell();
                for (var step = 0; step < size * 3; step++)
                {
                    Set(current, TileKind.Water, null);
                    var next = current.Step(Directions.All[random.Next(4)]);
                    current = level.Contains(next) ? next : current;
                }
            }
        }

        // Buildings stand in short rows.
        var buildings = full ? area / 30 : area / 80;
        for (var i = 0; i < buildings; i++)
        {
            var position = RandomCell();
            var direction = random.Next(2) == 0 ? Direction.Right : Direction.Down;
            var length = 1 + random.Next(3);
            for (var k = 0; k < length; k++)
            {
                Set(position, TileKind.Wall, Pick(random, theme.Buildings));
                position = position.Step(direction);
            }
        }

        for (var i = 0; i < theme.Ruins; i++)
        {
            Set(RandomCell(), TileKind.Ruin, Glyphs.Ruin);
        }

        if (theme.Hazards.Contains(HazardKind.Volcano))
        {
            var volcanoes = Math.Min(2, 1 + Themes.RoundOf(number));
            for (var i = 0; i < volcanoes; i++)
            {
                var position = RandomCell();
                if (position.ManhattanDistance(level.Start) >= 8)
                {
                    Set(position, TileKind.Volcano, Glyphs.Volcano);
                }
            }
        }

        for (var i = 0; i < theme.TallGrassPatches; i++)
        {
            var current = RandomCell();
            var size = random.Next(4, 9);
            for (var step = 0; step < size; step++)
            {
                Set(current, TileKind.TallGrass, Glyphs.RiceEar);
                var next = current.Step(Directions.All[random.Next(4)]);
                current = level.Contains(next) ? next : current;
            }
        }

        for (var i = 0; i < area / 22; i++)
        {
            Set(RandomCell(), TileKind.Plant, Pick(random, theme.Plants));
        }

        var outside = BuildVault(level, vault, random);
        level.UpdateReachable();

        var reachable = level.Positions().Count(level.IsReachable);
        if (full && (reachable < area * 45 / 100 || !level.IsReachable(outside)))
        {
            return null;
        }

        // The portal is on one of the farthest cells from the start.
        var distances = level.Distances(level.Start, tile => tile.IsLand);
        var farthest = level.Positions().Where(level.IsReachable).Max(p => distances[p.X, p.Y]);
        if (full && farthest < width / 2)
        {
            return null;
        }

        var portals = level.Positions()
            .Where(p => level.IsReachable(p) && p != level.Start && distances[p.X, p.Y] >= farthest * 8 / 10)
            .ToList();
        level.Portal = Pick(random, portals);
        level[level.Portal].Kind = TileKind.Ground;
        level[level.Portal].Glyph = null;
        return level;
    }

    /// <summary>
    /// A small house of walls with a locked door and room for three treasures. Returns the cell in front of the door.
    /// </summary>
    private static Position BuildVault(Level level, Position corner, Random random)
    {
        var walls = level.Theme.Buildings;
        for (var y = 0; y < VaultHeight; y++)
        {
            for (var x = 0; x < VaultWidth; x++)
            {
                var position = corner.Offset(x, y);
                var border = x == 0 || y == 0 || x == VaultWidth - 1 || y == VaultHeight - 1;
                level[position].Kind = border ? TileKind.Wall : TileKind.Ground;
                level[position].Glyph = border ? Pick(random, walls) : null;
                if (!border)
                {
                    level.VaultInterior.Add(position);
                }
            }
        }

        // The door is in the middle of one of the sides; the ring around the vault is kept free, so the cell in front of it is ground.
        Position door;
        Position outside;
        switch (random.Next(4))
        {
            case 0:
                door = corner.Offset(0, 1 + random.Next(VaultHeight - 2));
                outside = door.Offset(-1, 0);
                break;
            case 1:
                door = corner.Offset(VaultWidth - 1, 1 + random.Next(VaultHeight - 2));
                outside = door.Offset(1, 0);
                break;
            case 2:
                door = corner.Offset(1 + random.Next(VaultWidth - 2), 0);
                outside = door.Offset(0, -1);
                break;
            default:
                door = corner.Offset(1 + random.Next(VaultWidth - 2), VaultHeight - 1);
                outside = door.Offset(0, 1);
                break;
        }

        level[door].Kind = TileKind.LockedDoor;
        level[door].Glyph = Glyphs.Locked;
        return outside;
    }

    private static void Populate(Level level, Random random)
    {
        var theme = level.Theme;
        var round = Themes.RoundOf(level.Number);
        level.FoodGoal = Math.Min(20, 6 + 2 * level.Number);

        // The treasures of the vault. The key lies outside, on a cell that can be reached without opening the door.
        ItemType[] loot = [Items.Gift, random.Next(100) < 35 ? Items.Phoenix : Items.Cake, Pick(random, new[] { Items.Backpack, Items.Fire, Items.Wrench, Items.Bow })];
        var vaultCells = level.VaultInterior.OrderBy(_ => random.Next()).ToList();
        for (var i = 0; i < loot.Length && i < vaultCells.Count; i++)
        {
            level.Items.Add(new Item(loot[i], vaultCells[i]));
        }

        var doors = level.Positions().Where(p => level[p].Kind == TileKind.LockedDoor).ToList();
        Place(level, random, Items.Key, p => p.ManhattanDistance(level.Start) >= 6 && doors.TrueForAll(door => door.ManhattanDistance(p) >= 6));

        for (var i = 0; i < InitialFood; i++)
        {
            Place(level, random, Pick(random, theme.Foods), p => p.ManhattanDistance(level.Start) >= 3);
        }

        List<ItemType> bonus = [];
        if (level.Number == 1)
        {
            bonus.Add(Items.Knife);
            bonus.Add(Items.Bow);
        }

        if (theme.Night)
        {
            bonus.Add(Items.Flashlight);
        }

        if (theme.Ponds >= 3)
        {
            bonus.Add(Items.Balloon);
        }

        var pool = BonusPool(theme);
        var extra = 2 + random.Next(2);
        for (var i = 0; i < extra; i++)
        {
            bonus.Add(Pick(random, pool));
        }

        foreach (var item in bonus)
        {
            Place(level, random, item, p => p.ManhattanDistance(level.Start) >= 3);
        }

        var grazers = 3 + random.Next(3);
        for (var i = 0; i < grazers; i++)
        {
            AddAnimal(level, random, Pick(random, theme.Grazers), p => p.ManhattanDistance(level.Start) >= 3);
        }

        level.HunterCount = Math.Min(9, 2 + level.Number / 2 + round);
        for (var i = 0; i < level.HunterCount; i++)
        {
            var hunter = Pick(random, theme.Hunters);
            if (!AddAnimal(level, random, hunter, p => p.ManhattanDistance(level.Start) >= 10))
            {
                AddAnimal(level, random, hunter, p => p.ManhattanDistance(level.Start) >= 6);
            }
        }

        var water = level.Positions().Where(p => level[p].Kind == TileKind.Water).ToList();
        if (theme.Swimmers.Length > 0 && water.Count >= 6)
        {
            var swimmers = 1 + random.Next(3);
            for (var i = 0; i < swimmers; i++)
            {
                var position = Pick(random, water);
                if (level.AnimalAt(position) == null)
                {
                    level.Animals.Add(new Animal(Pick(random, theme.Swimmers), position));
                }
            }
        }

        if (theme.Boss != null)
        {
            var portal = level.Portal;
            if (level.TryFindFreeCell(random, p => p.ChebyshevDistance(portal) is >= 2 and <= 5, out var lair) ||
                level.TryFindFreeCell(random, p => p.ManhattanDistance(level.Start) >= 10, out lair))
            {
                level.Animals.Add(new Animal(theme.Boss, lair) { Hp = theme.Boss.Hp + round * 6 });
            }
        }

        AddHazards(level, random, round);
    }

    private static void AddHazards(Level level, Random random, int round)
    {
        foreach (var kind in level.Theme.Hazards)
        {
            switch (kind)
            {
                case HazardKind.Storm:
                    for (var i = 0; i < Math.Min(3, 1 + round); i++)
                    {
                        if (level.TryFindFreeCell(random, p => p.ManhattanDistance(level.Start) >= 8, out var position))
                        {
                            level.Hazards.Add(new Hazard(kind, position) { Countdown = random.Next(20, 31), MoveTimer = 4 });
                        }
                    }

                    break;
                case HazardKind.Tornado:
                    for (var i = 0; i < Math.Min(3, 1 + round); i++)
                    {
                        if (level.TryFindFreeCell(random, p => p.ManhattanDistance(level.Start) >= 10, out var position))
                        {
                            level.Hazards.Add(new Hazard(kind, position) { MoveTimer = 2 });
                        }
                    }

                    break;
                case HazardKind.Volcano:
                    foreach (var position in level.Positions().Where(p => level[p].Kind == TileKind.Volcano))
                    {
                        level.Hazards.Add(new Hazard(kind, position) { Countdown = random.Next(15, 41) });
                    }

                    break;
            }
        }
    }

    private static void Place(Level level, Random random, ItemType type, Func<Position, bool> predicate)
    {
        if (level.TryFindFreeCell(random, p => p != level.Start && predicate(p), out var position) ||
            level.TryFindFreeCell(random, p => p != level.Start, out position))
        {
            level.Items.Add(new Item(type, position));
        }
    }

    private static bool AddAnimal(Level level, Random random, AnimalType type, Func<Position, bool> predicate)
    {
        if (!level.TryFindFreeCell(random, p => p != level.Start && predicate(p), out var position))
        {
            return false;
        }

        level.Animals.Add(new Animal(type, position) { MoveTimer = 1 + random.Next(type.MoveEvery) });
        return true;
    }

    private static T Pick<T>(Random random, IReadOnlyList<T> values) => values[random.Next(values.Count)];
}

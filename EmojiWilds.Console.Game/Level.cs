namespace EmojiWilds.Console.Game;

internal enum TileKind
{
    Ground,
    Plant,
    TallGrass,
    Water,
    Wall,
    Ruin,
    Volcano,
    LockedDoor,
    OpenDoor
}

internal struct Tile
{
    public TileKind Kind;

    /// <summary>
    /// The picture of a building, a plant or a door. Null on the bare ground and on the water.
    /// </summary>
    public string? Glyph;

    /// <summary>
    /// A small random value that makes the ground a little lighter or darker, so it does not look flat.
    /// </summary>
    public byte Noise;

    /// <summary>
    /// Walkable ground. A plant and tall grass are only decoration.
    /// </summary>
    public readonly bool IsLand => Kind is TileKind.Ground or TileKind.Plant or TileKind.TallGrass or TileKind.OpenDoor;

    public readonly bool BlocksProjectiles => Kind is TileKind.Wall or TileKind.Ruin or TileKind.Volcano or TileKind.LockedDoor;
}

internal sealed class Item(ItemType type, Position position)
{
    public ItemType Type { get; } = type;

    public Position Position { get; } = position;
}

internal sealed class Animal(AnimalType type, Position position)
{
    public AnimalType Type { get; } = type;

    public Position Position { get; set; } = position;

    public int Hp { get; set; } = type.Hp;

    public int MoveTimer { get; set; } = type.MoveEvery;

    /// <summary>
    /// The moments until the next fire breath of a boss.
    /// </summary>
    public int AttackTimer { get; set; } = 20;

    /// <summary>
    /// The moments the animal is still drawn as hit.
    /// </summary>
    public int Flash { get; set; }

    public bool IsDead => Hp <= 0;
}

internal sealed class Hazard(HazardKind kind, Position position)
{
    /// <summary>
    /// The ground around a storm flashes this many moments before the lightning strikes.
    /// </summary>
    public const int StormWarning = 6;

    /// <summary>
    /// A volcano glows this many moments before it erupts.
    /// </summary>
    public const int VolcanoWarning = 8;

    public HazardKind Kind { get; } = kind;

    public Position Position { get; set; } = position;

    /// <summary>
    /// The moments until the next lightning of a storm or the next eruption of a volcano.
    /// </summary>
    public int Countdown { get; set; }

    public int MoveTimer { get; set; }

    /// <summary>
    /// The moments the lightning of a storm is still drawn.
    /// </summary>
    public int Flash { get; set; }

    public bool IsWarning => Kind switch
    {
        HazardKind.Storm => Countdown <= StormWarning,
        HazardKind.Volcano => Countdown <= VolcanoWarning,
        _ => false
    };
}

internal enum ProjectileKind
{
    Arrow,
    Fire,
    Lava,
    DragonFire
}

internal sealed class Projectile(ProjectileKind kind, Position position, int dx, int dy, int range)
{
    public ProjectileKind Kind { get; } = kind;

    public Position Position { get; set; } = position;

    public int Dx { get; } = dx;

    public int Dy { get; } = dy;

    /// <summary>
    /// The cells the projectile can still fly.
    /// </summary>
    public int Range { get; set; } = range;

    public bool IsSpent { get; set; }

    public bool FromPlayer => Kind is ProjectileKind.Arrow or ProjectileKind.Fire;

    public int Damage => Kind == ProjectileKind.Fire ? 2 : 1;

    /// <summary>
    /// The cells the projectile flies in a game moment.
    /// </summary>
    public int Speed => Kind == ProjectileKind.Arrow ? 2 : 1;
}

/// <summary>
/// The map of a level with everything on it.
/// </summary>
internal sealed class Level
{
    private readonly Tile[,] tiles;

    public Level(int width, int height, Theme theme, int number)
    {
        Width = width;
        Height = height;
        Theme = theme;
        Number = number;
        tiles = new Tile[width, height];
        Reachable = new bool[width, height];
    }

    public int Width { get; }

    public int Height { get; }

    public Theme Theme { get; }

    public int Number { get; }

    public Position Start { get; set; }

    public Position Portal { get; set; }

    public int FoodGoal { get; set; }

    /// <summary>
    /// The number of hunters the level keeps: a defeated hunter is replaced after a while.
    /// </summary>
    public int HunterCount { get; set; }

    /// <summary>
    /// The cells inside the locked vault.
    /// </summary>
    public List<Position> VaultInterior { get; } = [];

    public List<Item> Items { get; } = [];

    public List<Animal> Animals { get; } = [];

    public List<Hazard> Hazards { get; } = [];

    public List<Projectile> Projectiles { get; } = [];

    /// <summary>
    /// The land cells that can be walked to from the start. New things are put only on these cells.
    /// </summary>
    public bool[,] Reachable { get; private set; }

    public ref Tile this[Position position] => ref tiles[position.X, position.Y];

    public bool Contains(Position position) => position.X >= 0 && position.Y >= 0 && position.X < Width && position.Y < Height;

    public bool IsReachable(Position position) => Contains(position) && Reachable[position.X, position.Y];

    public Animal? AnimalAt(Position position) => Animals.Find(animal => !animal.IsDead && animal.Position == position);

    public Item? ItemAt(Position position) => Items.Find(item => item.Position == position);

    public bool HasHazardAt(Position position) => Hazards.Exists(hazard => hazard.Position == position);

    /// <summary>
    /// A land cell without an animal or an item that is not the portal.
    /// </summary>
    public bool IsFree(Position position) =>
        Contains(position) && this[position].IsLand && position != Portal && AnimalAt(position) == null && ItemAt(position) == null;

    public IEnumerable<Position> Positions()
    {
        for (var y = 0; y < Height; y++)
        {
            for (var x = 0; x < Width; x++)
            {
                yield return new Position(x, y);
            }
        }
    }

    public void UpdateReachable()
    {
        Reachable = new bool[Width, Height];
        var distances = Distances(Start, tile => tile.IsLand);
        foreach (var position in Positions())
        {
            Reachable[position.X, position.Y] = distances[position.X, position.Y] >= 0;
        }
    }

    /// <summary>
    /// The number of steps from <paramref name="from"/> to every cell over the cells that <paramref name="passable"/> lets through, -1 where there is no way.
    /// </summary>
    public int[,] Distances(Position from, Func<Tile, bool> passable)
    {
        var distances = new int[Width, Height];
        foreach (var position in Positions())
        {
            distances[position.X, position.Y] = -1;
        }

        if (!Contains(from))
        {
            return distances;
        }

        var queue = new Queue<Position>();
        distances[from.X, from.Y] = 0;
        queue.Enqueue(from);
        while (queue.Count > 0)
        {
            var current = queue.Dequeue();
            foreach (var direction in Directions.All)
            {
                var next = current.Step(direction);
                if (Contains(next) && distances[next.X, next.Y] < 0 && passable(this[next]))
                {
                    distances[next.X, next.Y] = distances[current.X, current.Y] + 1;
                    queue.Enqueue(next);
                }
            }
        }

        return distances;
    }

    /// <summary>
    /// The nearest cell to <paramref name="from"/> that fits <paramref name="predicate"/>, searched over every cell of the map.
    /// </summary>
    public Position? FindNearest(Position from, Func<Position, bool> predicate)
    {
        var distances = Distances(from, _ => true);
        Position? best = null;
        var bestDistance = int.MaxValue;
        foreach (var position in Positions())
        {
            var distance = distances[position.X, position.Y];
            if (distance >= 0 && distance < bestDistance && predicate(position))
            {
                best = position;
                bestDistance = distance;
            }
        }

        return best;
    }

    /// <summary>
    /// A random free and reachable cell that fits <paramref name="predicate"/>.
    /// </summary>
    public bool TryFindFreeCell(Random random, Func<Position, bool> predicate, out Position position)
    {
        var candidates = Positions().Where(p => Reachable[p.X, p.Y] && IsFree(p) && !HasHazardAt(p) && predicate(p)).ToList();
        if (candidates.Count == 0)
        {
            position = default;
            return false;
        }

        position = candidates[random.Next(candidates.Count)];
        return true;
    }
}

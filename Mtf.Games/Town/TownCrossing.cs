using System.Numerics;

namespace Mtf.Games.Town;

/// <summary>A person walking over the zebra: across the street (0 is its middle), the way, and the place along it.</summary>
public sealed class TownWalker(float across, int way, float along)
{
    public float Across { get; internal set; } = across;

    public int Way { get; } = way;

    public float Along { get; } = along;
}

/// <summary>
/// The zebra crossing in the middle of the school's street and the people walking over it: one comes every few seconds
/// from either side and walks across. A car gives way to everyone on it or about to step onto it (KRESZ 43. §) who has
/// not yet got past the car's way: one walking toward the car's lane, or still on it. One already past it and walking
/// away is not held up, the car may go.
/// </summary>
public sealed class TownCrossing
{
    public const float Walk = 1.3f;
    private const float GapMin = 6f;
    private const float GapMax = 16f;
    private const float Kerb = 1.5f;

    // How far past the side of a car a walker walking away from it must be before the car may go.
    private const float Clear = 1f;

    private readonly List<TownWalker> walkers = [];
    private float next = 2f;

    public TownCrossing(TownMap town)
    {
        ArgumentNullException.ThrowIfNull(town);
        Street = town.School;
        var middle = Street.PoseAt(Street.Length / 2f);
        Along = middle.Heading;
        Across = TownMap.RightOf(Along);
        Position = middle.Position;
    }

    public TownStreet Street { get; }

    /// <summary>The middle of the zebra.</summary>
    public Vector2 Position { get; }

    /// <summary>The way the school's street runs at the zebra (a unit vector).</summary>
    public Vector2 Along { get; }

    /// <summary>The way across it, the walkers' (a unit vector): positive <see cref="TownWalker.Across"/> lies this way.</summary>
    public Vector2 Across { get; }

    public IReadOnlyList<TownWalker> Walkers => walkers;

    /// <summary>Anyone on the zebra's road, or about to step onto it.</summary>
    public bool Blocked => walkers.Any(OnRoad);

    /// <summary>
    /// Whether a car (its middle and width) must still give way at the zebra: someone on the road or about to step onto
    /// it who has not got more than a metre past the car's side in the way they walk.
    /// </summary>
    public bool BlockedFor(Vector2 position, float width)
    {
        var across = Vector2.Dot(position - Position, Across);
        return walkers.Any(walker => OnRoad(walker) && walker.Way * (walker.Across - across) < width / 2f + Clear);
    }

    private static bool OnRoad(TownWalker walker) =>
        MathF.Abs(walker.Across) < TownMap.Road / 2f + (MathF.Sign(walker.Across) == -walker.Way ? Kerb : 0f) + 0.3f;

    public void Step(float seconds, TownRandom random)
    {
        ArgumentNullException.ThrowIfNull(random);
        next -= seconds;
        if (next <= 0f)
        {
            var side = random.Next() < 0.5 ? -1 : 1;
            walkers.Add(new TownWalker(side * (TownMap.Road / 2f + Kerb + 1f), -side, (random.NextSingle() - 0.5f) * 2f));
            next = GapMin + random.NextSingle() * (GapMax - GapMin);
        }

        foreach (var walker in walkers)
        {
            walker.Across += walker.Way * Walk * seconds;
        }

        walkers.RemoveAll(walker => MathF.Abs(walker.Across) >= TownMap.Road / 2f + Kerb + 2f);
    }

    /// <summary>The place of a walker in the town.</summary>
    public Vector2 PlaceOf(TownWalker walker)
    {
        ArgumentNullException.ThrowIfNull(walker);
        return Position + Along * walker.Along + Across * walker.Across;
    }

    /// <summary>Whether the footprint of a moving car (its middle, heading, length, width) touches a walker.</summary>
    public bool Hits(Vector2 position, Vector2 heading, float length, float width, float speed)
    {
        if (MathF.Abs(speed) < 0.1f)
        {
            return false;
        }

        return walkers.Any(walker =>
        {
            var relative = PlaceOf(walker) - position;
            var along = MathF.Max(0f, MathF.Abs(Vector2.Dot(relative, heading)) - length / 2f);
            var across = MathF.Max(0f, MathF.Abs(relative.X * heading.Y - relative.Y * heading.X) - width / 2f);
            return along * along + across * across <= 0.3f * 0.3f;
        });
    }

    /// <summary>
    /// How far a point is from the zebra along its street, for a car heading so (positive: the zebra still lies ahead),
    /// or null when the point is off the street or the car crosses the street.
    /// </summary>
    public float? ToCrossing(Vector2 point, Vector2 heading)
    {
        var distance = Vector2.Dot(Position - point, Along);
        var way = Vector2.Dot(heading, Along);
        var side = Vector2.Dot(point - Position, Across);
        if (MathF.Abs(side) > TownMap.Road / 2f + 1f || MathF.Abs(way) < 0.5f)
        {
            return null;
        }

        return distance * MathF.Sign(way);
    }
}

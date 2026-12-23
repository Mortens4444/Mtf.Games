namespace Mtf.Games.Town;

/// <summary>
/// The random stream of the town games: the same small generator (mulberry32) the browser versions use,
/// so a seed gives the same town, the same houses and the same alarms there and here.
/// </summary>
public sealed class TownRandom(uint seed)
{
    private uint state = seed;

    /// <summary>
    /// The next number of the stream, in [0, 1).
    /// </summary>
    public double Next()
    {
        unchecked
        {
            state += 0x6D2B79F5;
            uint t = (state ^ (state >> 15)) * (state | 1);
            t = (t + (t ^ (t >> 7)) * (t | 61)) ^ t;
            return (t ^ (t >> 14)) / 4294967296.0;
        }
    }

    /// <summary>
    /// The next number of the stream as a float, in [0, 1].
    /// </summary>
    public float NextSingle() => (float)Next();

    /// <summary>
    /// A whole number in [0, count): an index of a list of that many items.
    /// </summary>
    public int Below(int count) => Math.Min(count - 1, (int)(Next() * count));

    /// <summary>
    /// One item of the list.
    /// </summary>
    public T Pick<T>(IReadOnlyList<T> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        return items[Below(items.Count)];
    }
}

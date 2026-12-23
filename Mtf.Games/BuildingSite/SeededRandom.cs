namespace Mtf.Games.BuildingSite;

/// <summary>
/// The small random generator of the building site (the mulberry32 generator of the browser version):
/// the same seed gives the same numbers on every machine, so the number of a plot gives the same hills, pit and road again.
/// It works on 32 bit unsigned integers, exactly as the original does with its integer operations.
/// </summary>
public sealed class SeededRandom(uint seed)
{
    private const uint Increment = 0x6D2B79F5;
    private const double Range = 4294967296.0;

    private uint state = seed;

    /// <summary>
    /// The next number, at least 0 and less than 1.
    /// </summary>
    public double NextDouble()
    {
        unchecked
        {
            state += Increment;
            var mixed = (state ^ (state >> 15)) * (state | 1u);
            mixed ^= mixed + (mixed ^ (mixed >> 7)) * (mixed | 61u);
            return (mixed ^ (mixed >> 14)) / Range;
        }
    }
}

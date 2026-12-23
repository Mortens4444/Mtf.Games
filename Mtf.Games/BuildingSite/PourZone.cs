namespace Mtf.Games.BuildingSite;

/// <summary>
/// The middle of the pit, where the concrete mixer has to stand to pour the slab.
/// </summary>
public sealed record PourZone(double X, double Z, double HalfWidth, double HalfLength)
{
    public bool Contains(double x, double z) => Math.Abs(x - X) <= HalfWidth && Math.Abs(z - Z) <= HalfLength;
}

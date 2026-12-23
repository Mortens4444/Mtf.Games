namespace Mtf.Games.BuildingSite;

/// <summary>
/// The foundation pit: a rectangle round its middle, <see cref="Width"/> metres along x (east and west)
/// and <see cref="Length"/> metres along z. The excavator digs it down to its <see cref="Floor"/>.
/// </summary>
public sealed record PitArea(double X, double Z, double Width, double Length, double Floor)
{
    /// <summary>
    /// True when the point is inside the rectangle of the pit (its edge included).
    /// </summary>
    public bool Contains(double x, double z) => Math.Abs(x - X) <= Width / 2 && Math.Abs(z - Z) <= Length / 2;
}

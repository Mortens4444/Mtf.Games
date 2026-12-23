namespace Mtf.Games.BuildingSite;

/// <summary>
/// The access road: from <see cref="Start"/> to <see cref="End"/> along x, <see cref="Width"/> metres wide round <see cref="Z"/>.
/// The roller presses it to an even level, a straight slope between the heights of its two ends.
/// </summary>
public sealed record AccessRoad(double Start, double End, double Z, double Width)
{
    public bool Contains(double x, double z) => x >= Start && x <= End && Math.Abs(z - Z) <= Width / 2;
}

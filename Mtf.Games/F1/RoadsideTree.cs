namespace Mtf.Games.F1;

public enum TreeKind
{
    Round,
    Pine
}

/// <summary>
/// A tree beside the track. <see cref="X"/> is a lateral position in the same units as the road and the cars,
/// so a car that leaves the road can run into it.
/// </summary>
/// <param name="X">Lateral position of the trunk.</param>
/// <param name="Kind">Shape of the tree.</param>
/// <param name="Size">Scale of the tree, 1 is a normal tree.</param>
public sealed record RoadsideTree(float X, TreeKind Kind, float Size)
{
    /// <summary>
    /// Half width of the trunk area a car crashes into.
    /// </summary>
    public float HitHalfWidth => 1.2f * Size;
}

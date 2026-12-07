namespace Mtf.Games.F1;

public enum HazardKind
{
    /// <summary>
    /// The car loses its grip and slides for a while.
    /// </summary>
    Oil,

    /// <summary>
    /// The car is shaken, knocked sideways and loses speed.
    /// </summary>
    Pothole
}

/// <summary>
/// Something on the road surface, centered on the distance of its segment.
/// </summary>
/// <param name="X">Lateral position of the center.</param>
/// <param name="Kind">What it does to a car that drives over it.</param>
/// <param name="Size">Scale of the hazard, 1 is a normal one.</param>
public sealed record RoadHazard(float X, HazardKind Kind, float Size)
{
    public float HalfWidth => (Kind == HazardKind.Oil ? 5f : 3f) * Size;

    public float HalfLength => (Kind == HazardKind.Oil ? 2.5f : 1.5f) * Size;
}

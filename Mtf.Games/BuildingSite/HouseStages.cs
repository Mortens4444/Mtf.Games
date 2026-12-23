namespace Mtf.Games.BuildingSite;

/// <summary>
/// How far the house is, each from 0 to 1: the poured slab, the walls and the roof.
/// </summary>
public readonly record struct HouseStages(double Slab, double Walls, double Roof)
{
    /// <summary>
    /// The whole house from 0 to 1.
    /// </summary>
    public double Share => (Slab + Walls + Roof) / 3;
}

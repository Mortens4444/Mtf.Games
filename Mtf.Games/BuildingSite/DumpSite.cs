namespace Mtf.Games.BuildingSite;

/// <summary>
/// Where the truck unloads the soil: within <see cref="Radius"/> metres of its middle.
/// </summary>
public sealed record DumpSite(double X, double Z, double Radius)
{
    public bool Contains(double x, double z) => double.Hypot(x - X, z - Z) <= Radius;
}

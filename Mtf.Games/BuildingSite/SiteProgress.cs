namespace Mtf.Games.BuildingSite;

/// <summary>
/// How far the jobs are, each from 0 to 1: the part of the pit dug to its floor, the part of the road pressed to its level,
/// the part of the soil hauled to the dump site, and the poured part of the slab.
/// </summary>
public readonly record struct SiteProgress(double Pit, double Road, double Haul, double Concrete)
{
    /// <summary>
    /// The pit, the road and the haul are done: the mixer may pour the slab.
    /// </summary>
    public bool IsPrepared => Pit >= ConstructionSite.ReadyShare && Road >= ConstructionSite.ReadyShare && Haul >= 1;

    /// <summary>
    /// The slab is poured too: the builders may start once no machine stands over the pit.
    /// </summary>
    public bool IsReady => IsPrepared && Concrete >= 1;
}

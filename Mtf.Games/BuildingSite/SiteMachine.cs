namespace Mtf.Games.BuildingSite;

/// <summary>
/// One machine of the building site. Its front looks along its yaw: forward is (sin yaw, cos yaw) in x and z,
/// its right hand side is (-cos yaw, sin yaw), and a larger yaw turns it to the left.
/// <see cref="MachineRules"/> drives it and does its work.
/// </summary>
public sealed class SiteMachine(MachineKind kind, double x, double z, double yaw, double capacity = 0)
{
    public MachineKind Kind { get; } = kind;

    public double X { get; set; } = x;

    public double Z { get; set; } = z;

    public double Yaw { get; set; } = yaw;

    /// <summary>
    /// Metres per second, negative when it backs.
    /// </summary>
    public double Speed { get; set; }

    /// <summary>
    /// Where its front wheels point, from -1 (left) to 1 (right).
    /// </summary>
    public double Steer { get; set; }

    public MachinePhase Phase { get; set; }

    /// <summary>
    /// Seconds since its scoop, dump or pour started.
    /// </summary>
    public double PhaseTime { get; set; }

    /// <summary>
    /// The soil in the bucket of the excavator or on the truck, in cubic metres.
    /// </summary>
    public double Load { get; set; }

    /// <summary>
    /// The most soil the truck carries, in cubic metres; 0 for the other machines.
    /// </summary>
    public double Capacity { get; } = capacity;

    /// <summary>
    /// The concrete still in the drum of the mixer, in cubic metres.
    /// </summary>
    public double ConcreteLeft { get; set; }

    /// <summary>
    /// The metres it drove forward since the start, less the metres it backed: the picture turns its tracks and drum by it.
    /// </summary>
    public double Travelled { get; set; }
}

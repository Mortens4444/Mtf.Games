namespace Mtf.Games.BuildingSite;

/// <summary>
/// The tape round the pit: four lines at the given x (west, east) and z (south, north) positions.
/// The north line has a gate of <see cref="GateWidth"/> metres round <see cref="GateX"/>; a machine drives in and out there only.
/// </summary>
public sealed record TapeFence(double West, double East, double South, double North, double GateX, double GateWidth)
{
    /// <summary>
    /// The west end of the gate.
    /// </summary>
    public double GateStart => GateX - GateWidth / 2;

    /// <summary>
    /// The east end of the gate.
    /// </summary>
    public double GateEnd => GateX + GateWidth / 2;
}

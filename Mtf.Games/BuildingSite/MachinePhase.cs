namespace Mtf.Games.BuildingSite;

/// <summary>
/// What a machine is doing. Only the excavator scoops and dumps, and only the concrete mixer pours;
/// a machine that is not idle stands still.
/// </summary>
public enum MachinePhase
{
    Idle,
    Scoop,
    Dump,
    Pour
}

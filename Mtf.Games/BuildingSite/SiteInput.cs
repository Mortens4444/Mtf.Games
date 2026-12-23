namespace Mtf.Games.BuildingSite;

/// <summary>
/// The hands of the player in one step of the site. <see cref="Steer"/> and <see cref="Throttle"/> go from -1 to 1
/// (right and forward are positive); <see cref="Act"/>, <see cref="NextMachine"/> and <see cref="Pick"/> are set
/// only in the step their button went down.
/// </summary>
public readonly record struct SiteInput(double Steer = 0, double Throttle = 0, bool Act = false, bool NextMachine = false, MachineKind? Pick = null);

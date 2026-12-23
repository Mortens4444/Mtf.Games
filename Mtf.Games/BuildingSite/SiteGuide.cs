using System.Globalization;

namespace Mtf.Games.BuildingSite;

/// <summary>
/// The words of the building site: the names of the machines, the clock, how far each job is in percent,
/// and what to do next with the machine being driven.
/// </summary>
public static class SiteGuide
{
    /// <summary>
    /// The longest text <see cref="AdviceOf"/> gives: a screen keeps room for it.
    /// </summary>
    public const string LongestAdvice = "Park beside the excavator to receive soil · 1: excavator.";

    public static string NameOf(MachineKind kind) => kind switch
    {
        MachineKind.Excavator => "Excavator",
        MachineKind.Roller => "Road roller",
        MachineKind.Truck => "Truck",
        _ => "Concrete mixer"
    };

    /// <summary>
    /// The number key of the machine with its name, as the advice texts write it, for example "3: truck".
    /// </summary>
    public static string KeyOf(MachineKind kind) => String.Create(CultureInfo.InvariantCulture, $"{(int)kind + 1}: {CommonNameOf(kind)}");

    // The name inside a sentence.
    private static string CommonNameOf(MachineKind kind) => kind switch
    {
        MachineKind.Excavator => "excavator",
        MachineKind.Roller => "road roller",
        MachineKind.Truck => "truck",
        _ => "concrete mixer"
    };

    /// <summary>
    /// The time as minutes and seconds, for example 3:07.
    /// </summary>
    public static string Clock(double seconds)
    {
        var whole = (int)Math.Floor(Math.Max(0, seconds));
        return String.Create(CultureInfo.InvariantCulture, $"{whole / 60}:{whole % 60:00}");
    }

    /// <summary>
    /// The pit or the road in percent: 100 once its goal (<see cref="ConstructionSite.ReadyShare"/>) is reached.
    /// </summary>
    public static int PercentOfGoal(double share) => share >= ConstructionSite.ReadyShare ? 100 : (int)Math.Floor(100 * share / ConstructionSite.ReadyShare);

    /// <summary>
    /// The haul in percent: 100 only when all of it is done.
    /// </summary>
    public static int PercentOfWhole(double share) => share >= 1 ? 100 : (int)Math.Floor(100 * share);

    /// <summary>
    /// The concrete or the house in percent, rounded.
    /// </summary>
    public static int PercentRounded(double share) => (int)Math.Round(100 * share, MidpointRounding.AwayFromZero);

    /// <summary>
    /// What the cargo of the machine is, for example "12.0 / 24 m³" on the truck; empty for the other machines.
    /// </summary>
    public static string CargoOf(SiteMachine machine)
    {
        ArgumentNullException.ThrowIfNull(machine);

        return machine.Kind == MachineKind.Truck
            ? String.Create(CultureInfo.InvariantCulture, $"{machine.Load:0.0} / {machine.Capacity:0} m³")
            : String.Empty;
    }

    /// <summary>
    /// The line over the site: the builders at work, the end, or what to do next with the machine being driven.
    /// </summary>
    public static string NoteOf(ConstructionSite site)
    {
        ArgumentNullException.ThrowIfNull(site);

        if (site.IsDone)
        {
            return $"The house is built! {Clock(site.Time)}";
        }

        return site.Building > 0 ? "The builders are at work..." : AdviceOf(site);
    }

    /// <summary>
    /// What to do next with the machine being driven, as the browser version says it.
    /// </summary>
    public static string AdviceOf(ConstructionSite site)
    {
        ArgumentNullException.ThrowIfNull(site);

        var progress = site.Progress;
        var machine = site.ActiveMachine;

        // Everything is ready, but the builders start only when no machine stands over the pit. The browser version tells
        // it to the mixer only; seen from above, a machine parked at the tape is easy to miss.
        if (progress.IsReady && site.Building == 0)
        {
            if (!site.OverPit(machine.X, machine.Z))
            {
                var inTheWay = site.Machines.FirstOrDefault(other => site.OverPit(other.X, other.Z));
                if (inTheWay != null)
                {
                    return $"The {CommonNameOf(inTheWay.Kind)} stands over the pit · {KeyOf(inTheWay.Kind)}.";
                }
            }
            else if (machine.Kind != MachineKind.Mixer)
            {
                return "The builders are waiting · drive out of the pit.";
            }
        }

        var pitReady = progress.Pit >= ConstructionSite.ReadyShare;
        var roadReady = progress.Road >= ConstructionSite.ReadyShare;
        var hauled = progress.Haul >= 1;
        var poured = progress.Concrete >= 1;
        return machine.Kind switch
        {
            MachineKind.Excavator => pitReady
                ? !hauled ? "The pit is ready · 3: select the truck." : !roadReady ? "The pit is ready · 2: select the road roller." : "The pit is ready · 4: concrete mixer."
                : machine.Load > 0 ? "Space: dump · 2: road roller · 3: truck." : "Space: dig · 2: road roller · 3: truck.",
            MachineKind.Roller => roadReady
                ? !hauled ? "The road is ready · 3: truck." : !poured ? "The road is ready · 4: concrete mixer." : "The road is ready · 1: excavator."
                : "Drive the road · 1: excavator · 3: truck.",
            MachineKind.Truck => machine.Load > 0
                ? site.Dump.Contains(machine.X, machine.Z) ? "Space: unload soil at the dump site." : "Drive to the dump site · Space: unload."
                : !hauled ? LongestAdvice
                : !pitReady ? "The soil haul is complete · 1: excavator."
                : !roadReady ? "The soil haul is complete · 2: road roller." : "The soil haul is complete · 4: concrete mixer.",
            _ => !pitReady ? "1: excavator · dig the pit first."
                : !roadReady ? "2: road roller · finish the road first."
                : !hauled ? "3: truck · finish hauling soil first."
                : poured ? "Concrete is poured · drive out of the pit."
                : machine.Phase == MachinePhase.Pour ? "Pouring the foundation..."
                : site.PourZone.Contains(machine.X, machine.Z) ? "Space: pour the foundation." : "Drive into the foundation pit to pour concrete."
        };
    }
}

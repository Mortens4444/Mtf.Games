namespace Mtf.Games.BuildingSite;

/// <summary>
/// The machines at work. Driving: the excavator on its tracks turns on the spot, the others steer as they roll;
/// every machine stays on the plot, off the other machines, off the tape (except through its gate), and off the pit
/// while the house is built. The bucket of the excavator, <see cref="Reach"/> metres ahead, scoops a bucketful from the
/// ground (in the pit not below its floor, elsewhere at most 0.6 metres down); then its cab swings a quarter turn to the
/// right, dumps the soil there (into the truck when the truck is close enough) and swings back. The drum of the roller
/// presses the ground it passes over: the road towards its even level, elsewhere towards the mean under the drum.
/// The truck unloads at the dump site, the mixer pours the slab once the pit, the road and the haul are done.
/// </summary>
public static class MachineRules
{
    /// <summary>
    /// How far ahead of the excavator its bucket reaches the ground, in metres.
    /// </summary>
    public const double Reach = 5.5;

    /// <summary>
    /// Cubic metres in a full bucket.
    /// </summary>
    public const double Bucket = 3;

    public const double ScoopSeconds = 1.1;

    public const double DumpSeconds = 1.8;

    /// <summary>
    /// The part of a scoop or a dump at which the bucket reaches the ground or the end of its swing.
    /// </summary>
    public const double WorkMoment = 0.55;

    // The roller presses the ground only while it rolls faster than this, in metres per second.
    private const double RollingSpeed = 0.2;

    // A steered machine turns at its full rate from this speed on.
    private const double FullTurnSpeed = 1.5;

    // How far a machine has to keep from the edge of the plot.
    private const double EdgeMargin = 3;

    /// <summary>
    /// Metres per second at full throttle.
    /// </summary>
    public static double PaceOf(MachineKind kind) => kind switch
    {
        MachineKind.Excavator => 2.4,
        MachineKind.Roller => 3.2,
        MachineKind.Truck => 4.2,
        _ => 4.0
    };

    /// <summary>
    /// Radians per second of turning at full steering.
    /// </summary>
    public static double TurnOf(MachineKind kind) => kind switch
    {
        MachineKind.Excavator => 1.1,
        MachineKind.Roller => 0.7,
        MachineKind.Truck => 0.55,
        _ => 0.5
    };

    /// <summary>
    /// How far the middle of a machine keeps from the middle of another: the sum of their radii.
    /// </summary>
    public static double RadiusOf(MachineKind kind) => kind switch
    {
        MachineKind.Excavator => 2.6,
        MachineKind.Roller => 2.0,
        MachineKind.Truck => 3.0,
        _ => 3.2
    };

    /// <summary>
    /// How far the middle of a machine keeps from the posts of the gate when it drives through it.
    /// </summary>
    public static double GateRadiusOf(MachineKind kind) => kind switch
    {
        MachineKind.Excavator => 2.6,
        MachineKind.Roller => 1.1,
        _ => 1.4
    };

    /// <summary>
    /// The swing of the cab to the right while the excavator dumps: up to a quarter turn and back, in radians.
    /// </summary>
    public static double SwingOf(SiteMachine machine)
    {
        ArgumentNullException.ThrowIfNull(machine);

        return machine.Phase == MachinePhase.Dump ? Math.PI / 2 * Math.Sin(Math.PI * Math.Min(1, machine.PhaseTime / DumpSeconds)) : 0;
    }

    /// <summary>
    /// Where the bucket of the excavator is, swung or not.
    /// </summary>
    public static (double X, double Z) BucketOf(SiteMachine machine)
    {
        ArgumentNullException.ThrowIfNull(machine);

        var angle = machine.Yaw - SwingOf(machine);
        return (machine.X + Math.Sin(angle) * Reach, machine.Z + Math.Cos(angle) * Reach);
    }

    /// <summary>
    /// Where the excavator dumps its bucket: at the end of its swing to the right. The truck takes the soil when its middle
    /// is within <see cref="ConstructionSite.TruckReach"/> metres of this point.
    /// </summary>
    public static (double X, double Z) DumpPointOf(SiteMachine machine)
    {
        ArgumentNullException.ThrowIfNull(machine);

        var angle = machine.Yaw - Math.PI / 2 * Math.Sin(Math.PI * WorkMoment);
        return (machine.X + Math.Sin(angle) * Reach, machine.Z + Math.Cos(angle) * Reach);
    }

    /// <summary>
    /// Moves the machine by the input. A machine at work stands; a blocked one stops where it is.
    /// </summary>
    public static void Drive(ConstructionSite site, SiteMachine machine, SiteInput input, double seconds)
    {
        ArgumentNullException.ThrowIfNull(site);
        ArgumentNullException.ThrowIfNull(machine);

        var busy = machine.Phase != MachinePhase.Idle;
        machine.Speed = busy ? 0 : input.Throttle * PaceOf(machine.Kind);
        machine.Steer = busy ? 0 : input.Steer;
        var turning = machine.Kind == MachineKind.Excavator ? 1 : Math.Sign(machine.Speed) * Math.Min(1, Math.Abs(machine.Speed) / FullTurnSpeed);
        if (!busy)
        {
            machine.Yaw -= input.Steer * TurnOf(machine.Kind) * turning * seconds;
        }

        var x = machine.X + Math.Sin(machine.Yaw) * machine.Speed * seconds;
        var z = machine.Z + Math.Cos(machine.Yaw) * machine.Speed * seconds;
        var blocked = site.Machines.Any(other => other != machine && double.Hypot(other.X - x, other.Z - z) < RadiusOf(machine.Kind) + RadiusOf(other.Kind))
            || site.TapeBlocks(machine.X, machine.Z, x, z, RadiusOf(machine.Kind), GateRadiusOf(machine.Kind))
            || (site.Building > 0 && site.OverPit(x, z));
        if (blocked)
        {
            machine.Speed = 0;
            return;
        }

        const double edge = ConstructionSite.Size / 2 - EdgeMargin;
        var newX = Math.Max(-edge, Math.Min(edge, x));
        var newZ = Math.Max(-edge, Math.Min(edge, z));
        machine.Travelled += Math.Sign(machine.Speed) * double.Hypot(newX - machine.X, newZ - machine.Z);
        machine.X = newX;
        machine.Z = newZ;
    }

    /// <summary>
    /// The work of the machine: the mixer pours, the truck unloads, the roller presses, the excavator scoops and dumps.
    /// </summary>
    public static void Work(ConstructionSite site, SiteMachine machine, SiteInput input, double seconds)
    {
        ArgumentNullException.ThrowIfNull(site);
        ArgumentNullException.ThrowIfNull(machine);

        switch (machine.Kind)
        {
            case MachineKind.Mixer:
                Pour(site, machine, input, seconds);
                break;
            case MachineKind.Truck:
                if (input.Act && machine.Load > 0 && site.Dump.Contains(machine.X, machine.Z))
                {
                    site.Hauled += machine.Load;
                    machine.Load = 0;
                    site.AddEvent(SiteEvent.Hauled);
                }

                break;
            case MachineKind.Roller:
                if (Math.Abs(machine.Speed) > RollingSpeed)
                {
                    site.Ground.Roll(machine.X, machine.Z, machine.Yaw, 2.2, 1.1, site.RoadLevelOf, Math.Min(1, Math.Abs(machine.Speed) * seconds * 1.5));
                }

                break;
            default:
                Excavate(site, machine, input, seconds);
                break;
        }
    }

    private static void Pour(ConstructionSite site, SiteMachine mixer, SiteInput input, double seconds)
    {
        if (mixer.Phase == MachinePhase.Idle)
        {
            var ready = site.PourZone.Contains(mixer.X, mixer.Z);
            if (!input.Act || !ready || !site.Progress.IsPrepared || site.Concrete >= 1)
            {
                return;
            }

            mixer.Phase = MachinePhase.Pour;
            mixer.PhaseTime = 0;
            site.AddEvent(SiteEvent.Pour);
            return;
        }

        mixer.PhaseTime += seconds;
        site.Concrete = Math.Min(1, site.Concrete + seconds / ConstructionSite.PourSeconds);
        mixer.ConcreteLeft = site.ConcreteVolume * (1 - site.Concrete);
        if (site.Concrete >= 1)
        {
            mixer.Phase = MachinePhase.Idle;
            site.AddEvent(SiteEvent.Poured);
        }
    }

    private static void Excavate(ConstructionSite site, SiteMachine excavator, SiteInput input, double seconds)
    {
        if (excavator.Phase == MachinePhase.Idle)
        {
            if (!input.Act)
            {
                return;
            }

            excavator.Phase = excavator.Load > 0.01 ? MachinePhase.Dump : MachinePhase.Scoop;
            excavator.PhaseTime = 0;
            site.AddEvent(excavator.Phase == MachinePhase.Dump ? SiteEvent.Dump : SiteEvent.Scoop);
            return;
        }

        var before = excavator.PhaseTime;
        var length = excavator.Phase == MachinePhase.Scoop ? ScoopSeconds : DumpSeconds;
        excavator.PhaseTime += seconds;
        if (before < length * WorkMoment && excavator.PhaseTime >= length * WorkMoment)
        {
            if (excavator.Phase == MachinePhase.Scoop)
            {
                Scoop(site, excavator);
            }
            else
            {
                Unload(site, excavator);
            }
        }

        if (excavator.PhaseTime >= length)
        {
            excavator.Phase = MachinePhase.Idle;
        }
    }

    private static void Scoop(ConstructionSite site, SiteMachine excavator)
    {
        var ground = site.Ground;
        var (bucketX, bucketZ) = BucketOf(excavator);
        var taken = ground.Dig(bucketX, bucketZ, 1.6, 0.6, index => site.IsPitCell(index) ? site.Pit.Floor : ground.FirstHeightOf(index) - 0.6);
        if (taken > Bucket)
        {
            ground.Pile(bucketX, bucketZ, 1.6, taken - Bucket);
        }

        excavator.Load = Math.Min(Bucket, taken);
        site.AddEvent(taken > 0.05 ? SiteEvent.Scooped : SiteEvent.Scraped);
    }

    // Into the truck when it is close enough to the swung bucket (what does not fit falls beside it), else on the ground.
    private static void Unload(ConstructionSite site, SiteMachine excavator)
    {
        var (bucketX, bucketZ) = BucketOf(excavator);
        var truck = site.Machines.FirstOrDefault(machine => machine.Kind == MachineKind.Truck);
        var room = truck == null ? 0 : truck.Capacity - truck.Load;
        var load = truck != null && room > 0 && double.Hypot(truck.X - bucketX, truck.Z - bucketZ) <= ConstructionSite.TruckReach
            ? Math.Min(excavator.Load, room)
            : 0;
        if (load > 0)
        {
            truck!.Load += load;
            if (excavator.Load > load)
            {
                site.Ground.Pile(bucketX, bucketZ, 1.5, excavator.Load - load);
            }

            site.AddEvent(SiteEvent.Loaded);
        }
        else
        {
            site.Ground.Pile(bucketX, bucketZ, 1.5, excavator.Load);
            site.AddEvent(SiteEvent.Dumped);
        }

        excavator.Load = 0;
    }
}

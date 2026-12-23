namespace Mtf.Games.BuildingSite;

/// <summary>
/// The building site: a plot of gentle hills made from its number, a foundation pit staked out with tape for the excavator,
/// an access road for the roller, a dump site for the soil of the truck, and the middle of the pit where the concrete
/// mixer pours the slab. When the pit, the road and the soil haul reach their goals and the slab is poured, the builders
/// put up the walls and the roof as soon as no machine stands over the pit; when the roof is on, the time is the score.
/// <see cref="Step"/> moves it forward by a little time: the machine being driven moves and works, the others stand.
/// No drawing here, so the rules can be tested on their own.
/// </summary>
public sealed class ConstructionSite
{
    /// <summary>
    /// The length of a side of the square plot in metres.
    /// </summary>
    public const double Size = 64;

    /// <summary>
    /// The distance of two samples of the ground in metres.
    /// </summary>
    public const double Cell = 0.5;

    /// <summary>
    /// The part of the pit and of the road that has to be ready, and the part of the dug soil that has to be hauled away.
    /// </summary>
    public const double ReadyShare = 0.88;

    /// <summary>
    /// The floor of the pit lies this many metres below the mean height of the ground over it.
    /// </summary>
    public const double PitDepth = 1.2;

    public const double SlabThickness = 0.3;

    /// <summary>
    /// Seconds the mixer pours the whole slab in.
    /// </summary>
    public const double PourSeconds = 8;

    /// <summary>
    /// Seconds the builders put up the walls in.
    /// </summary>
    public const double WallSeconds = 5;

    /// <summary>
    /// Seconds the builders put the roof on in, after the walls.
    /// </summary>
    public const double RoofSeconds = 4;

    /// <summary>
    /// The width of the gate in the tape, in metres.
    /// </summary>
    public const double TapeGate = 7;

    /// <summary>
    /// Cubic metres of soil the truck carries.
    /// </summary>
    public const double TruckCapacity = 24;

    /// <summary>
    /// The excavator dumps into the truck when the middle of the truck is this close to the swung bucket.
    /// </summary>
    public const double TruckReach = 3.2;

    // A pit cell is dug when it is this close to the floor, a road cell is pressed when it is this close to its level.
    private const double FloorTolerance = 0.1;
    private const double LevelTolerance = 0.06;

    private static readonly double[] WaveNumbers = [0.07, 0.13, 0.29];

    private readonly List<SiteMachine> machines;
    private readonly List<SiteEvent> events = [];
    private readonly int[] pitCells;
    private readonly int[] roadCells;
    private readonly bool[] isPitCell;
    private readonly double[] roadLevels;
    private int measuredChanges;
    private double measuredHaul;
    private double measuredConcrete;

    /// <param name="seed">The number of the plot: the same number gives the same hills, pit and road.</param>
    public ConstructionSite(int seed = 1)
    {
        Seed = seed;
        var random = new SeededRandom(unchecked((uint)(seed * 41 + 7)));
        var waves = new Wave[WaveNumbers.Length];
        for (var i = 0; i < waves.Length; i++)
        {
            var number = WaveNumbers[i];
            var phaseX = random.NextDouble() * 6.3;
            var phaseZ = random.NextDouble() * 6.3;
            waves[i] = new Wave(number, phaseX, phaseZ, 0.5 / (1 + number * 6));
        }

        double Hill(double x, double z)
        {
            var sum = 0.0;
            foreach (var wave in waves)
            {
                sum += wave.Height * Math.Sin(wave.Number * x + wave.PhaseX) * Math.Cos(wave.Number * z + wave.PhaseZ);
            }

            return sum + 0.012 * x;
        }

        var pitX = 4 + random.NextDouble() * 4;
        var pitZ = -6 - random.NextDouble() * 4;
        const double pitWidth = 10;
        const double pitLength = 8;
        PourZone = new PourZone(pitX, pitZ, pitWidth / 2 - 3.3, pitLength / 2 - 1.4);
        Fence = new TapeFence(pitX - pitWidth / 2 - 0.3, pitX + pitWidth / 2 + 0.3, pitZ - pitLength / 2 - 0.3, pitZ + pitLength / 2 + 0.3, pitX - 1.8, TapeGate);
        Road = new AccessRoad(-Size / 2, pitX - pitWidth / 2 - 1, pitZ + 6 + random.NextDouble() * 3, 3.6);
        Dump = new DumpSite(Road.Start + 5, Road.Z + 5.5, 4.5);
        ConcreteVolume = (pitWidth - 1) * (pitLength - 1) * SlabThickness;

        // The ruts of the unfinished road: the roller has to press them flat.
        var road = Road;
        double Ruts(double x, double z) => road.Contains(x, z) ? 0.18 * Math.Sin(x * 1.7 + seed) * Math.Cos(z * 2.3) + 0.12 * Math.Sin(x * 0.6) : 0;
        Ground = new SiteGround(Size, Cell, (x, z) => Hill(x, z) + Ruts(x, z));

        var pitWithoutFloor = new PitArea(pitX, pitZ, pitWidth, pitLength, 0);
        pitCells = CellsWhere(pitWithoutFloor.Contains);
        roadCells = CellsWhere(road.Contains);

        var sum = 0.0;
        foreach (var index in pitCells)
        {
            sum += Ground.HeightOf(index);
        }

        Pit = pitWithoutFloor with { Floor = sum / pitCells.Length - PitDepth };

        var volume = 0.0;
        foreach (var index in pitCells)
        {
            volume += Math.Max(0, Ground.HeightOf(index) - Pit.Floor) * Cell * Cell;
        }

        HaulGoal = volume * ReadyShare;

        isPitCell = new bool[Ground.Length];
        foreach (var index in pitCells)
        {
            isPitCell[index] = true;
        }

        // The even level of the road: a straight slope between the heights of the hills at its two ends.
        var startHeight = Hill(road.Start, road.Z);
        var endHeight = Hill(road.End, road.Z);
        roadLevels = new double[Ground.Length];
        Array.Fill(roadLevels, double.NaN);
        foreach (var index in roadCells)
        {
            var x = Ground.PointOf(index % Ground.Count, 0).X;
            roadLevels[index] = startHeight + (endHeight - startHeight) * (x - road.Start) / (road.End - road.Start);
        }

        machines =
        [
            new SiteMachine(MachineKind.Excavator, pitX - 2, pitZ + 10, Math.PI),
            new SiteMachine(MachineKind.Roller, road.Start + 4, road.Z, Math.PI / 2),
            new SiteMachine(MachineKind.Truck, pitX + 4, pitZ + 10.5, 0, TruckCapacity),
            new SiteMachine(MachineKind.Mixer, road.Start + 9, road.Z + 6.5, Math.PI / 2) { ConcreteLeft = ConcreteVolume }
        ];
    }

    private readonly record struct Wave(double Number, double PhaseX, double PhaseZ, double Height);

    /// <summary>
    /// The number of the plot.
    /// </summary>
    public int Seed { get; }

    public SiteGround Ground { get; }

    public PitArea Pit { get; }

    public PourZone PourZone { get; }

    public TapeFence Fence { get; }

    public AccessRoad Road { get; }

    public DumpSite Dump { get; }

    /// <summary>
    /// The excavator, the roller, the truck and the mixer, in the order of <see cref="MachineKind"/>.
    /// </summary>
    public IReadOnlyList<SiteMachine> Machines => machines;

    /// <summary>
    /// The index of the machine being driven.
    /// </summary>
    public int Active { get; set; }

    public SiteMachine ActiveMachine => machines[Active];

    /// <summary>
    /// Seconds since the start. It stops when the house is done: it is the score, the lower the better.
    /// </summary>
    public double Time { get; private set; }

    /// <summary>
    /// The soil the truck has to unload at the dump site, in cubic metres.
    /// </summary>
    public double HaulGoal { get; }

    /// <summary>
    /// The soil unloaded at the dump site so far, in cubic metres.
    /// </summary>
    public double Hauled { get; set; }

    /// <summary>
    /// The poured part of the slab, from 0 to 1.
    /// </summary>
    public double Concrete { get; set; }

    /// <summary>
    /// The concrete of the whole slab, in cubic metres.
    /// </summary>
    public double ConcreteVolume { get; }

    /// <summary>
    /// The progress of the jobs, measured again in a step after the ground, the haul or the concrete changed.
    /// </summary>
    public SiteProgress Progress { get; private set; }

    /// <summary>
    /// Seconds the builders have been at work, 0 before they start.
    /// </summary>
    public double Building { get; private set; }

    /// <summary>
    /// The roof is on: the game is over.
    /// </summary>
    public bool IsDone { get; private set; }

    /// <summary>
    /// What happened in the last step.
    /// </summary>
    public IReadOnlyList<SiteEvent> Events => events;

    /// <summary>
    /// The stages of the house.
    /// </summary>
    public HouseStages House
    {
        get
        {
            var time = Building;
            var walls = Math.Max(0, Math.Min(1, time / WallSeconds));
            time -= WallSeconds;
            return new HouseStages(Concrete, walls, Math.Max(0, Math.Min(1, time / RoofSeconds)));
        }
    }

    public SiteMachine MachineOf(MachineKind kind) => machines.First(machine => machine.Kind == kind);

    /// <summary>
    /// True when the sample of the ground is in the rectangle of the pit.
    /// </summary>
    public bool IsPitCell(int index) => isPitCell[index];

    /// <summary>
    /// The level the roller presses the sample to, or null when the sample is not on the road.
    /// </summary>
    public double? RoadLevelOf(int index) => double.IsNaN(roadLevels[index]) ? null : roadLevels[index];

    internal void AddEvent(SiteEvent siteEvent) => events.Add(siteEvent);

    /// <summary>
    /// True when the way of a machine from the first point to the second crosses the tape. A machine of the given radius
    /// keeps that far from the ends of the lines, and passes the gate only when it keeps <paramref name="gateRadius"/>
    /// metres from its posts.
    /// </summary>
    public bool TapeBlocks(double fromX, double fromZ, double toX, double toZ, double radius, double gateRadius)
    {
        var fence = Fence;
        bool AlongX(double line) => Crosses(fromX, toX, line) && Within(Across(fromX, toX, fromZ, toZ, line), fence.South - radius, fence.North + radius);
        bool AlongZ(double line) => Crosses(fromZ, toZ, line) && Within(Across(fromZ, toZ, fromX, toX, line), fence.West - radius, fence.East + radius);

        if (AlongX(fence.West) || AlongX(fence.East) || AlongZ(fence.South))
        {
            return true;
        }

        if (!AlongZ(fence.North))
        {
            return false;
        }

        return Math.Abs(Across(fromZ, toZ, fromX, toX, fence.North) - fence.GateX) > fence.GateWidth / 2 - gateRadius;
    }

    /// <summary>
    /// True when a machine at the point stands over the pit: no house is built over a machine, and none drives in while it is built.
    /// </summary>
    public bool OverPit(double x, double z) => Math.Abs(x - Pit.X) < Pit.Width / 2 + 1 && Math.Abs(z - Pit.Z) < Pit.Length / 2 + 1;

    /// <summary>
    /// Measures how far the jobs are now.
    /// </summary>
    public SiteProgress MeasureProgress()
    {
        var dug = 0;
        foreach (var index in pitCells)
        {
            if (Ground.HeightOf(index) <= Pit.Floor + FloorTolerance)
            {
                dug++;
            }
        }

        var pressed = 0;
        foreach (var index in roadCells)
        {
            if (Math.Abs(Ground.HeightOf(index) - roadLevels[index]) <= LevelTolerance)
            {
                pressed++;
            }
        }

        var haul = HaulGoal > 0 ? Math.Min(1, Hauled / HaulGoal) : 1;
        return new SiteProgress((double)dug / pitCells.Length, (double)pressed / roadCells.Length, haul, Concrete);
    }

    /// <summary>
    /// True when the sample of the pit is dug down to the floor.
    /// </summary>
    public bool IsDugToFloor(int index) => Ground.HeightOf(index) <= Pit.Floor + FloorTolerance;

    /// <summary>
    /// True when the sample of the road is pressed to its level.
    /// </summary>
    public bool IsPressed(int index) => !double.IsNaN(roadLevels[index]) && Math.Abs(Ground.HeightOf(index) - roadLevels[index]) <= LevelTolerance;

    /// <summary>
    /// Moves the site forward: picks the machine asked for, drives and works the active machine with the input
    /// (the others stand), measures the jobs again, and lets the builders work once everything is ready.
    /// </summary>
    public void Step(SiteInput input, double seconds)
    {
        events.Clear();
        if (IsDone)
        {
            return;
        }

        Time += seconds;
        if (input.Pick is { } pick)
        {
            Active = (int)pick;
        }
        else if (input.NextMachine)
        {
            Active = (Active + 1) % machines.Count;
        }

        if (input.Pick.HasValue || input.NextMachine)
        {
            events.Add(SiteEvent.Swap);
        }

        for (var i = 0; i < machines.Count; i++)
        {
            var hands = i == Active && Building == 0 ? input : default;
            MachineRules.Drive(this, machines[i], hands, seconds);
            MachineRules.Work(this, machines[i], hands, seconds);
        }

        if (Building == 0 && (Ground.ChangeCount != measuredChanges || Hauled != measuredHaul || Concrete != measuredConcrete))
        {
            measuredChanges = Ground.ChangeCount;
            measuredHaul = Hauled;
            measuredConcrete = Concrete;
            Progress = MeasureProgress();
        }

        if (Building == 0 && Progress.IsReady && !machines.Any(machine => OverPit(machine.X, machine.Z)))
        {
            Building = 1e-6;
            events.Add(SiteEvent.Build);
        }

        if (Building > 0)
        {
            Building += seconds;
            if (Building >= WallSeconds + RoofSeconds)
            {
                IsDone = true;
                events.Add(SiteEvent.Done);
            }
        }
    }

    private static bool Crosses(double from, double to, double line) => from != to && (from - line) * (to - line) <= 0;

    // Where the way crosses the line, along the other axis.
    private static double Across(double from, double to, double otherFrom, double otherTo, double line) =>
        otherFrom + (otherTo - otherFrom) * (line - from) / (to - from);

    private static bool Within(double value, double low, double high) => value >= low && value <= high;

    private int[] CellsWhere(Func<double, double, bool> test)
    {
        var found = new List<int>();
        for (var index = 0; index < Ground.Length; index++)
        {
            var (x, z) = Ground.PointOf(index);
            if (test(x, z))
            {
                found.Add(index);
            }
        }

        return [.. found];
    }
}

using Mtf.Games.BuildingSite;

namespace Mtf.Games.Tests.BuildingSite;

[TestFixture]
public class ConstructionSiteTests
{
    private const double Step = 1.0 / 60.0;

    [Test]
    public void SeededRandom_GivesTheNumbersOfTheBrowserVersion()
    {
        // seeded(48) of site.js, run in node.
        var random = new SeededRandom(48);

        Assert.That(random.NextDouble(), Is.EqualTo(0.8452139683067799));
        Assert.That(random.NextDouble(), Is.EqualTo(0.5347564755938947));
        Assert.That(random.NextDouble(), Is.EqualTo(0.2506574275903404));
    }

    // newSite(seed) of site.js, run in node: the pit, the road, the floor, the counted cells and the road already at its level.
    [TestCase(1, 4.565182467922568, -7.739294300787151, 0.6097477555740625, -0.6966174350120127, 434, 0.2672811059907834)]
    [TestCase(2, 7.6392402881756425, -9.111657541245222, -0.44248186331242323, -1.1108174941859033, 476, 0.22899159663865545)]
    [TestCase(7, 7.101321410387754, -6.616305019706488, 0.6265313953626901, -1.1815036023748688, 469, 0.14072494669509594)]
    public void NewSite_LaysOutThePlotOfTheBrowserVersion(int seed, double pitX, double pitZ, double roadZ, double floor, int roadCells, double road)
    {
        var site = new ConstructionSite(seed);

        Assert.That(site.Pit.X, Is.EqualTo(pitX).Within(1e-12));
        Assert.That(site.Pit.Z, Is.EqualTo(pitZ).Within(1e-12));
        Assert.That(site.Road.Z, Is.EqualTo(roadZ).Within(1e-12));
        Assert.That(site.Pit.Floor, Is.EqualTo(floor).Within(1e-5));
        Assert.That(site.HaulGoal, Is.EqualTo(84.48).Within(1e-6));
        Assert.That(Enumerable.Range(0, site.Ground.Length).Count(site.IsPitCell), Is.EqualTo(320));
        Assert.That(Enumerable.Range(0, site.Ground.Length).Count(index => site.RoadLevelOf(index) != null), Is.EqualTo(roadCells));
        Assert.That(site.MeasureProgress().Road, Is.EqualTo(road).Within(0.005));
    }

    [Test]
    public void NewSite_TheSameNumberGivesTheSamePlot()
    {
        var first = new ConstructionSite(7);
        var again = new ConstructionSite(7);
        var other = new ConstructionSite(8);

        Assert.That(Enumerable.Range(0, first.Ground.Length).All(index => first.Ground.HeightOf(index) == again.Ground.HeightOf(index)), Is.True);
        Assert.That(again.Pit, Is.EqualTo(first.Pit));
        Assert.That(again.Road, Is.EqualTo(first.Road));
        Assert.That(other.Pit.X != first.Pit.X || other.Road.Z != first.Road.Z, Is.True);
    }

    [Test]
    public void Ground_DigsNeverBelowTheFloor_HeapsAllOfIt_AndRollsToTheLevel()
    {
        var ground = new SiteGround(10, 0.5, (_, _) => 1);

        var taken = ground.Dig(0, 0, 1, 0.6, _ => 0.7);
        var lowest = Enumerable.Range(0, ground.Length).Min(ground.HeightOf);
        var before = Enumerable.Range(0, ground.Length).Sum(index => (double)ground.HeightOf(index));
        ground.Pile(0, 0, 1.5, 2);
        var piled = (Enumerable.Range(0, ground.Length).Sum(index => (double)ground.HeightOf(index)) - before) * 0.25;

        var wavy = new SiteGround(10, 0.5, (x, _) => 1 + 0.3 * Math.Sin(x * 3));
        for (var i = 0; i < 30; i++)
        {
            wavy.Roll(0, 0, 0, 2, 2, _ => 1, 0.3);
        }

        Assert.That(taken, Is.GreaterThan(0.1));
        Assert.That(lowest, Is.GreaterThanOrEqualTo(0.7 - 1e-6));
        Assert.That(piled, Is.EqualTo(2).Within(0.01));
        Assert.That(Math.Abs(wavy.HeightAt(0.2, 0.1) - 1), Is.LessThan(0.01));
    }

    [Test]
    public void Excavator_DigsThePitAndFillsItsBucket()
    {
        var site = new ConstructionSite(1);
        var excavator = site.MachineOf(MachineKind.Excavator);
        var (x, z) = (site.Pit.X, site.Pit.Z + 2);
        PlaceFacingSouth(excavator, x, z);
        var before = site.Ground.HeightAt(x, z);

        var events = Scoop(site);

        Assert.That(events, Does.Contain(SiteEvent.Scoop).And.Contain(SiteEvent.Scooped));
        Assert.That(excavator.Load, Is.GreaterThan(1).And.LessThanOrEqualTo(MachineRules.Bucket));
        Assert.That(site.Ground.HeightAt(x, z), Is.LessThan(before - 0.3));
        Assert.That(Enumerable.Range(0, site.Ground.Length).Where(site.IsPitCell).Min(site.Ground.HeightOf), Is.GreaterThanOrEqualTo(site.Pit.Floor - 1e-6));
        Assert.That(excavator.Phase, Is.EqualTo(MachinePhase.Idle));
    }

    [Test]
    public void Excavator_DumpsIntoTheTruckOnItsRight()
    {
        var site = new ConstructionSite(1);
        var excavator = site.MachineOf(MachineKind.Excavator);
        var truck = site.MachineOf(MachineKind.Truck);
        PlaceFacingSouth(excavator, site.Pit.X, site.Pit.Z + 2);
        Scoop(site);
        var bucketful = excavator.Load;
        PlaceOnTheRight(truck, excavator);

        var events = Dump(site);

        Assert.That(events, Does.Contain(SiteEvent.Dump).And.Contain(SiteEvent.Loaded));
        Assert.That(truck.Load, Is.EqualTo(bucketful).Within(1e-9));
        Assert.That(excavator.Load, Is.Zero);
    }

    [Test]
    public void Excavator_DumpsOnTheGroundWhenTheTruckIsOutOfReach()
    {
        var site = new ConstructionSite(1);
        var excavator = site.MachineOf(MachineKind.Excavator);
        var truck = site.MachineOf(MachineKind.Truck);
        PlaceFacingSouth(excavator, site.Pit.X, site.Pit.Z + 2);
        Scoop(site);
        (truck.X, truck.Z) = (20, 20);
        var (dumpX, dumpZ) = MachineRules.DumpPointOf(excavator);
        var before = site.Ground.HeightAt(dumpX, dumpZ);

        var events = Dump(site);

        Assert.That(events, Does.Contain(SiteEvent.Dumped).And.Not.Contain(SiteEvent.Loaded));
        Assert.That(truck.Load, Is.Zero);
        Assert.That(site.Ground.HeightAt(dumpX, dumpZ), Is.GreaterThan(before + 0.1));
    }

    [Test]
    public void Truck_UnloadsOnlyAtTheDumpSite_AndCountsTowardTheHaul()
    {
        var site = new ConstructionSite(1);
        var truck = site.MachineOf(MachineKind.Truck);
        truck.Load = 10;
        (truck.X, truck.Z) = (site.Dump.X + site.Dump.Radius + 1, site.Dump.Z);
        site.Active = (int)MachineKind.Truck;

        site.Step(new SiteInput(Act: true), Step);
        var awayHauled = site.Hauled;
        (truck.X, truck.Z) = (site.Dump.X, site.Dump.Z);
        site.Step(new SiteInput(Act: true), Step);

        Assert.That(awayHauled, Is.Zero);
        Assert.That(site.Events, Does.Contain(SiteEvent.Hauled));
        Assert.That(site.Hauled, Is.EqualTo(10));
        Assert.That(truck.Load, Is.Zero);
        Assert.That(site.Progress.Haul, Is.EqualTo(10 / site.HaulGoal).Within(1e-12));
    }

    [Test]
    public void Roller_PressesTheRoadFlat()
    {
        var site = new ConstructionSite(1);
        var before = site.MeasureProgress().Road;

        RollTheRoad(site);

        Assert.That(before, Is.LessThan(0.5));
        Assert.That(site.MeasureProgress().Road, Is.GreaterThanOrEqualTo(ConstructionSite.ReadyShare));
    }

    [Test]
    public void Mixer_PoursNoConcreteIntoAPitNotDugYet()
    {
        var site = new ConstructionSite(2);
        var mixer = site.MachineOf(MachineKind.Mixer);
        (mixer.X, mixer.Z) = (site.PourZone.X, site.PourZone.Z);
        site.Active = (int)MachineKind.Mixer;

        site.Step(new SiteInput(Act: true), Step);
        for (var i = 0; i < 60; i++)
        {
            site.Step(default, Step);
        }

        Assert.That(site.Concrete, Is.Zero);
        Assert.That(mixer.Phase, Is.EqualTo(MachinePhase.Idle));
    }

    [Test]
    public void Tape_LetsAMachineInThroughTheGateOnly()
    {
        var gate = FreeSite();
        var throughGate = gate.MachineOf(MachineKind.Roller);
        (throughGate.X, throughGate.Z, throughGate.Yaw) = (gate.Fence.GateX, gate.Fence.North + 3, Math.PI);
        DriveForward(gate, MachineKind.Roller, 180);

        var tape = FreeSite();
        var atTape = tape.MachineOf(MachineKind.Roller);
        (atTape.X, atTape.Z, atTape.Yaw) = (tape.Fence.GateEnd + 1, tape.Fence.North + 3, Math.PI);
        DriveForward(tape, MachineKind.Roller, 180);

        Assert.That(throughGate.Z, Is.LessThan(gate.Fence.North - 1));
        Assert.That(throughGate.Z, Is.GreaterThan(gate.Fence.South));
        Assert.That(atTape.Z, Is.GreaterThan(tape.Fence.North));
        Assert.That(atTape.Z, Is.LessThan(tape.Fence.North + 1));
        Assert.That(tape.TapeBlocks(tape.Fence.East + 1, tape.Pit.Z, tape.Fence.East - 1, tape.Pit.Z, 2, 1), Is.True);
        Assert.That(tape.TapeBlocks(tape.Pit.X, tape.Fence.South - 1, tape.Pit.X, tape.Fence.South + 1, 2, 1), Is.True);
        Assert.That(tape.TapeBlocks(tape.Fence.GateX, tape.Fence.North + 1, tape.Fence.GateX, tape.Fence.North - 1, 2, 1.1), Is.False);
    }

    [Test]
    public void Machines_KeepOffEachOther()
    {
        var site = new ConstructionSite(1);
        var excavator = site.MachineOf(MachineKind.Excavator);
        var roller = site.MachineOf(MachineKind.Roller);
        (roller.X, roller.Z, roller.Yaw) = (excavator.X - 6, excavator.Z, Math.PI / 2);

        DriveForward(site, MachineKind.Roller, 300);

        Assert.That(double.Hypot(roller.X - excavator.X, roller.Z - excavator.Z), Is.GreaterThanOrEqualTo(4.5));
        Assert.That(roller.X, Is.GreaterThan(excavator.X - 6));
    }

    [Test]
    public void Step_PicksTheMachineByItsNumber_OrTheNextOne()
    {
        var site = new ConstructionSite(3);

        site.Step(new SiteInput(Pick: MachineKind.Truck), Step);
        var picked = site.Active;
        site.Step(new SiteInput(NextMachine: true), Step);
        var next = site.Active;
        site.Step(new SiteInput(NextMachine: true), Step);

        Assert.That(picked, Is.EqualTo((int)MachineKind.Truck));
        Assert.That(next, Is.EqualTo((int)MachineKind.Mixer));
        Assert.That(site.Active, Is.EqualTo((int)MachineKind.Excavator));
        Assert.That(site.Events, Does.Contain(SiteEvent.Swap));
    }

    [TestCase(1)]
    [TestCase(2)]
    [TestCase(3)]
    [TestCase(4)]
    public void FullSequence_BuildsTheHouse(int seed)
    {
        var site = new ConstructionSite(seed);

        var played = Operator.Play(site);

        Assert.That(site.IsDone, Is.True, $"cycles {played.Cycles}, progress {played.Progress}");
        Assert.That(played.Progress.Pit, Is.GreaterThanOrEqualTo(ConstructionSite.ReadyShare));
        Assert.That(played.Progress.Road, Is.GreaterThanOrEqualTo(ConstructionSite.ReadyShare));
        Assert.That(played.Progress.Haul, Is.GreaterThanOrEqualTo(1));
        Assert.That(site.Concrete, Is.EqualTo(1));
        Assert.That(played.Waited, Is.Zero, "the house waits until the mixer drove out of the pit");
        Assert.That(played.Cycles, Is.LessThan(120));
        Assert.That(played.SwungRight, Is.GreaterThan(5), "the bucket swings a quarter turn to the right of the excavator");
        Assert.That(site.House, Is.EqualTo(new HouseStages(1, 1, 1)));
        Assert.That(site.Time, Is.GreaterThan(0));
    }

    [Test]
    public void Guide_TellsWhatToDoNext()
    {
        var site = new ConstructionSite(1);

        var dig = SiteGuide.AdviceOf(site);
        site.Active = (int)MachineKind.Truck;
        var park = SiteGuide.AdviceOf(site);
        site.Active = (int)MachineKind.Mixer;
        var first = SiteGuide.AdviceOf(site);

        Assert.That(dig, Is.EqualTo("Space: dig · 2: road roller · 3: truck."));
        Assert.That(park, Is.EqualTo(SiteGuide.LongestAdvice));
        Assert.That(first, Is.EqualTo("1: excavator · dig the pit first."));
        Assert.That(SiteGuide.Clock(125.7), Is.EqualTo("2:05"));
        Assert.That(SiteGuide.PercentOfGoal(0.44), Is.EqualTo(50));
        Assert.That(SiteGuide.PercentOfGoal(0.9), Is.EqualTo(100));
        Assert.That(SiteGuide.PercentOfWhole(0.999), Is.EqualTo(99));
        Assert.That(SiteGuide.CargoOf(site.MachineOf(MachineKind.Truck)), Is.EqualTo("0.0 / 24 m³"));
        Assert.That(SiteGuide.KeyOf(MachineKind.Roller), Is.EqualTo("2: road roller"));
    }

    [Test]
    public void Guide_TellsWhichMachineKeepsTheBuildersWaiting()
    {
        var site = new ConstructionSite(1);
        var excavator = site.MachineOf(MachineKind.Excavator);
        var mixer = site.MachineOf(MachineKind.Mixer);
        site.Hauled = site.HaulGoal;
        site.Concrete = 1;
        for (var index = 0; index < site.Ground.Length; index++)
        {
            // Every pit sample at the floor, every road sample at its level.
            var level = site.RoadLevelOf(index) ?? (site.IsPitCell(index) ? site.Pit.Floor : double.NaN);
            if (!double.IsNaN(level))
            {
                site.Ground.Roll(site.Ground.PointOf(index).X, site.Ground.PointOf(index).Z, 0, 0.1, 0.1, _ => level, 1);
            }
        }

        (excavator.X, excavator.Z) = (site.Pit.X, site.Fence.North + 0.4);
        site.Active = (int)MachineKind.Mixer;
        site.Step(default, Step);
        var waiting = SiteGuide.AdviceOf(site);
        var building = site.Building;
        site.Active = (int)MachineKind.Excavator;
        var drive = SiteGuide.AdviceOf(site);
        (excavator.X, excavator.Z) = (site.Pit.X, site.Fence.North + 6);
        site.Step(default, Step);

        Assert.That(mixer.Phase, Is.EqualTo(MachinePhase.Idle));
        Assert.That(building, Is.Zero);
        Assert.That(waiting, Is.EqualTo("The excavator stands over the pit · 1: excavator."));
        Assert.That(drive, Is.EqualTo("The builders are waiting · drive out of the pit."));
        Assert.That(site.Building, Is.GreaterThan(0));
        Assert.That(SiteGuide.NoteOf(site), Is.EqualTo("The builders are at work..."));
    }

    // The excavator north of the point (at a larger z), facing it: its bucket reaches the point.
    private static void PlaceFacingSouth(SiteMachine excavator, double x, double z)
    {
        (excavator.X, excavator.Z, excavator.Yaw) = (x, z + MachineRules.Reach, Math.PI);
    }

    // Where the excavator swings its bucket to: its right hand side.
    private static void PlaceOnTheRight(SiteMachine truck, SiteMachine excavator)
    {
        truck.X = excavator.X - Math.Cos(excavator.Yaw) * MachineRules.Reach;
        truck.Z = excavator.Z + Math.Sin(excavator.Yaw) * MachineRules.Reach;
    }

    private static List<SiteEvent> Scoop(ConstructionSite site) => WorkTheExcavator(site);

    private static List<SiteEvent> Dump(ConstructionSite site) => WorkTheExcavator(site);

    private static List<SiteEvent> WorkTheExcavator(ConstructionSite site)
    {
        var excavator = site.MachineOf(MachineKind.Excavator);
        site.Active = (int)MachineKind.Excavator;
        site.Step(new SiteInput(Act: true), Step);
        var events = new List<SiteEvent>(site.Events);
        for (var i = 0; i < 200 && excavator.Phase != MachinePhase.Idle; i++)
        {
            site.Step(default, Step);
            events.AddRange(site.Events);
        }

        return events;
    }

    private static void DriveForward(ConstructionSite site, MachineKind kind, int steps)
    {
        site.Active = (int)kind;
        for (var i = 0; i < steps; i++)
        {
            site.Step(new SiteInput(Throttle: 1), Step);
        }
    }

    // A site whose excavator and truck stand far from the gate.
    private static ConstructionSite FreeSite()
    {
        var site = new ConstructionSite(1);
        var excavator = site.MachineOf(MachineKind.Excavator);
        var truck = site.MachineOf(MachineKind.Truck);
        (excavator.X, excavator.Z) = (20, 20);
        (truck.X, truck.Z) = (20, 26);
        return site;
    }

    // Two lanes of the road, each way once, as the operator of the browser version rolls it.
    internal static void RollTheRoad(ConstructionSite site)
    {
        var roller = site.MachineOf(MachineKind.Roller);
        site.Active = (int)MachineKind.Roller;
        foreach (var lane in new[] { -1, 1 })
        {
            foreach (var direction in new[] { 1, -1 })
            {
                roller.X = direction > 0 ? site.Road.Start + 3 : site.Road.End - 1;
                roller.Z = site.Road.Z + lane * 0.9;
                roller.Yaw = direction > 0 ? Math.PI / 2 : -Math.PI / 2;
                for (var i = 0; i < 60 * 12; i++)
                {
                    site.Step(new SiteInput(Throttle: 1), Step);
                }
            }
        }
    }

    /// <summary>
    /// The operator of the tests of the browser version: digs the pit from its two long sides into the truck on the right of
    /// the excavator, empties the truck at the dump site, rolls the road, pours the slab and drives the mixer out of the pit.
    /// The machines are placed by hand, the rules do the rest.
    /// </summary>
    internal static class Operator
    {
        public readonly record struct Result(int Cycles, int Trips, SiteProgress Progress, double Waited, double SwungRight);

        public static Result Play(ConstructionSite site)
        {
            var excavator = site.MachineOf(MachineKind.Excavator);
            var truck = site.MachineOf(MachineKind.Truck);
            var mixer = site.MachineOf(MachineKind.Mixer);
            var pit = site.Pit;

            void Act(MachineKind who)
            {
                site.Active = (int)who;
                site.Step(new SiteInput(Act: true), Step);
            }

            void Rest() => site.Step(default, Step);

            void Finish()
            {
                for (var i = 0; i < 200 && excavator.Phase != MachinePhase.Idle; i++)
                {
                    Rest();
                }
            }

            void Haul()
            {
                (truck.X, truck.Z) = (site.Dump.X, site.Dump.Z);
                Act(MachineKind.Truck);
            }

            var cycles = 0;
            var trips = 0;
            double? swungRight = null;
            var parked = (truck.X, truck.Z);
            for (var pass = 0; pass < 3; pass++)
            {
                for (var z = pit.Z - pit.Length / 2 + 0.5; z <= pit.Z + pit.Length / 2 - 0.4; z += 1.1)
                {
                    for (var x = pit.X - pit.Width / 2 + 0.5; x <= pit.X + pit.Width / 2 - 0.4; x += 1.1)
                    {
                        var north = z > pit.Z;
                        (excavator.X, excavator.Z, excavator.Yaw) = (x, north ? z + MachineRules.Reach : z - MachineRules.Reach, north ? Math.PI : 0);
                        for (var k = 0; k < 6 && site.Ground.HeightAt(x, z) > pit.Floor + 0.08; k++)
                        {
                            Act(MachineKind.Excavator);
                            Finish();
                            if (truck.Capacity - truck.Load < MachineRules.Bucket)
                            {
                                Haul();
                                trips++;
                            }

                            PlaceOnTheRight(truck, excavator);
                            Act(MachineKind.Excavator);
                            while (excavator.Phase == MachinePhase.Dump && excavator.PhaseTime < 0.9)
                            {
                                Rest();
                            }

                            if (swungRight == null)
                            {
                                var (bucketX, bucketZ) = MachineRules.BucketOf(excavator);
                                swungRight = (bucketX - excavator.X) * -Math.Cos(excavator.Yaw) + (bucketZ - excavator.Z) * Math.Sin(excavator.Yaw);
                            }

                            Finish();
                            cycles++;
                        }
                    }
                }
            }

            Haul();
            trips++;
            (truck.X, truck.Z) = parked;

            RollTheRoad(site);
            var progress = site.MeasureProgress();

            var garage = (mixer.X, mixer.Z);
            (mixer.X, mixer.Z) = (site.PourZone.X, site.PourZone.Z);
            Act(MachineKind.Mixer);
            for (var i = 0; i < 60 * 10; i++)
            {
                Rest();
            }

            var waited = site.Building;
            (mixer.X, mixer.Z) = garage;
            for (var i = 0; i < 60 * 15 && !site.IsDone; i++)
            {
                Rest();
            }

            return new Result(cycles, trips, progress, waited, swungRight ?? 0);
        }
    }
}

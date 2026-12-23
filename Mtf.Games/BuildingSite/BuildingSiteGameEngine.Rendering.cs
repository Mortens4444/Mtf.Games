using Mtf.Drawing;
using Mtf.Drawing.Render;
using Mtf.Games.General.Arcade;
using Mtf.Games.Interfaces;
using System.Drawing;
using System.Globalization;

namespace Mtf.Games.BuildingSite;

/// <summary>
/// Drawing of the building site from above: x grows to the right and z downwards, so the gate of the tape is on the lower
/// side of the pit and a machine turns on the screen as its driver turns it. The whole plot is one square below the HUD,
/// the jobs are listed beside it when the screen is wide enough and in the HUD otherwise. The ground is drawn from its
/// grid of heights, one block for every sample (or for every pixel on a small screen), colored by what it is and lit from
/// the upper left, so the dug pit, the heaps and the ruts of the road stand out.
/// </summary>
public partial class BuildingSiteGameEngine
{
    // The plot shows the whole grid: a half sample beyond the outer samples on every side.
    private const double HalfExtent = ConstructionSite.Size / 2 + ConstructionSite.Cell / 2;

    // A dug sample turns from grass into bare earth over this many metres, in this many steps.
    private const double EarthDepth = 0.15;
    private const double EarthSteps = 4;

    // The light of the ground: how much the height and the slope towards the upper left brighten it, in steps of 1 / LightSteps.
    private const double HeightLight = 0.2;
    private const double SlopeLight = 1.2;
    private const double LightSteps = 25;

    private const string LongJobSample = "Dig the foundation pit 100%";
    private const string ShortJobSample = "House 100%";
    private const string JobSeparator = "  ";

    private static readonly Color Grass = Color.FromArgb(0x5d, 0x8f, 0x3e);
    private static readonly Color FarGrass = Color.FromArgb(0x4a, 0x74, 0x31);
    private static readonly Color Earth = Color.FromArgb(0x7a, 0x5b, 0x3a);
    private static readonly Color PitFloor = Color.FromArgb(0x5f, 0x46, 0x30);
    private static readonly Color Gravel = Color.FromArgb(0x9a, 0x8a, 0x70);
    private static readonly Color Pressed = Color.FromArgb(0x77, 0x79, 0x7c);
    private static readonly Color Tape = Color.FromArgb(0xff, 0x3b, 0x30);
    private static readonly Color TapeWhite = Color.FromArgb(245, 245, 240);
    private static readonly Color Stake = Color.FromArgb(0xd8, 0xc4, 0x9a);
    private static readonly Color Cone = Color.FromArgb(0xff, 0x7a, 0x1a);
    private static readonly Color Yard = Color.FromArgb(0x76, 0x63, 0x47);
    private static readonly Color YardRing = Color.FromArgb(170, 0xc8, 0xb0, 0x80);
    private static readonly Color Mound = Color.FromArgb(0x76, 0x56, 0x33);
    private static readonly Color MoundShade = Color.FromArgb(0x5a, 0x41, 0x26);
    private static readonly Color MoundLight = Color.FromArgb(0x93, 0x70, 0x47);
    private static readonly Color Concrete = Color.FromArgb(0xb9, 0xb6, 0xad);
    private static readonly Color WetConcrete = Color.FromArgb(0x9b, 0x94, 0x85);
    private static readonly Color Wall = Color.FromArgb(0xe9, 0xdc, 0xc3);
    private static readonly Color Window = Color.FromArgb(0x35, 0x52, 0x6b);
    private static readonly Color RoofLit = Color.FromArgb(0xbc, 0x50, 0x34);
    private static readonly Color RoofShaded = Color.FromArgb(0x8e, 0x36, 0x22);
    private static readonly Color RoofRidge = Color.FromArgb(0x6a, 0x26, 0x18);
    private static readonly Color MachineYellow = Color.FromArgb(0xf2, 0xb2, 0x1b);
    private static readonly Color MachineShade = Color.FromArgb(0xc0, 0x8a, 0x12);
    private static readonly Color CabRoof = Color.FromArgb(0xf8, 0xcc, 0x5a);
    private static readonly Color TruckYellow = Color.FromArgb(0xe4, 0xad, 0x28);
    private static readonly Color Dark = Color.FromArgb(0x2a, 0x2c, 0x30);
    private static readonly Color TrackLink = Color.FromArgb(0x4a, 0x4d, 0x52);
    private static readonly Color Glass = Color.FromArgb(0x9e, 0xc3, 0xd8);
    private static readonly Color Bed = Color.FromArgb(0x42, 0x46, 0x4b);
    private static readonly Color BedInside = Color.FromArgb(0x58, 0x5d, 0x64);
    private static readonly Color Steel = Color.FromArgb(0x8a, 0x90, 0x97);
    private static readonly Color SteelRib = Color.FromArgb(0x5e, 0x63, 0x69);
    private static readonly Color MixerDrum = Color.FromArgb(0xb8, 0xbe, 0xc1);
    private static readonly Color MixerStripe = Color.FromArgb(0x7f, 0x86, 0x8a);
    private static readonly Color Highlight = Color.FromArgb(190, 255, 255, 255);
    private static readonly Color TargetRing = Color.FromArgb(120, 255, 255, 255);
    private static readonly Color TargetInReach = Color.FromArgb(210, 140, 235, 120);
    private static readonly Color PourIdle = Color.FromArgb(90, 255, 255, 255);
    private static readonly Color PourReady = Color.FromArgb(255, 211, 90);
    private static readonly Color HudBack = Color.FromArgb(43, 33, 24);
    private static readonly Color PanelBack = Color.FromArgb(54, 42, 31);
    private static readonly Color LabelColor = Color.FromArgb(243, 233, 210);
    private static readonly Color AdviceColor = Color.FromArgb(255, 211, 90);
    private static readonly Color HintColor = Color.FromArgb(190, 175, 150);
    private static readonly Color BarTrack = Color.FromArgb(82, 66, 50);
    private static readonly Color BarFill = Color.FromArgb(150, 108, 48);
    private static readonly Color BarDone = Color.FromArgb(76, 128, 52);
    private static readonly Color OverlayBack = Color.FromArgb(190, 24, 18, 12);

    private static readonly string[] KeyLines =
    [
        "Arrows: drive",
        "Space: dig, dump, pour",
        "Enter: next machine",
        "1 2 3 4: pick a machine",
        "P: pause    R: start again",
        "Esc: menu"
    ];

    private ScreenLayout? layout;
    private float plotLeft;
    private float plotTop;
    private double pixelsPerMetre;

    /// <summary>
    /// Where the parts of the screen are: the HUD lines at the top, the square of the plot, and the panel of the jobs beside it.
    /// </summary>
    private readonly record struct ScreenLayout(
        float LineHeight,
        float Padding,
        int AdviceLines,
        float HudHeight,
        float PlotLeft,
        float PlotTop,
        float PlotSize,
        RectangleF Panel,
        int JobLines,
        bool LongJobNames);

    /// <summary>
    /// A machine or a part of it: its middle and the way its front looks.
    /// </summary>
    private readonly record struct Frame(double X, double Z, double Yaw)
    {
        // Forward is (sin yaw, cos yaw), the right hand side is (-cos yaw, sin yaw).
        public (double X, double Z) At(double forward, double right) =>
            (X + Math.Sin(Yaw) * forward - Math.Cos(Yaw) * right, Z + Math.Cos(Yaw) * forward + Math.Sin(Yaw) * right);
    }

    protected override int HudHeight => layout is { } shape ? (int)shape.HudHeight : base.HudHeight;

    protected override void DrawGame()
    {
        var shape = MeasureLayout();
        layout = shape;
        var fieldWidth = shape.Panel.Width > 0f ? shape.Panel.Left : gameContext.ScreenWidth;
        gameContext.DrawBox(0f, shape.HudHeight, fieldWidth, gameContext.ScreenHeight - shape.HudHeight, true, FarGrass);
        if (shape.PlotSize < 4f)
        {
            return;
        }

        plotLeft = shape.PlotLeft;
        plotTop = shape.PlotTop;
        pixelsPerMetre = shape.PlotSize / (2 * HalfExtent);

        DrawGround((int)shape.PlotSize);
        DrawDumpSite();
        DrawPourZone();
        DrawHouse();
        DrawCones();
        DrawTape();
        DrawTruckTarget();
        DrawMachines();
        DrawOverlay(shape);
    }

    protected override void DrawHud()
    {
        var shape = layout ?? MeasureLayout();
        layout = shape;
        float width = gameContext.ScreenWidth;
        gameContext.DrawBox(0f, 0f, width, shape.HudHeight, true, HudBack);

        var y = shape.Padding / 2f;
        var status = StatusText();
        gameContext.DrawLabel(shape.Padding, y, status, color: LabelColor);
        var plot = String.Create(CultureInfo.InvariantCulture, $"Plot {PlotNumber}");
        var plotWidth = TextWidth(plot);
        if (TextWidth(status) + plotWidth + shape.Padding * 4f <= width)
        {
            gameContext.DrawLabel(width - shape.Padding - plotWidth, y, plot, color: HintColor);
        }

        y += shape.LineHeight;
        foreach (var line in JobLines(width - shape.Padding * 2f).Take(shape.JobLines))
        {
            gameContext.DrawLabel(shape.Padding, y, line, color: LabelColor);
            y += shape.LineHeight;
        }

        var note = paused ? "Paused · P: go on" : SiteGuide.NoteOf(site);
        foreach (var line in Wrap(note, width - shape.Padding * 2f).Take(shape.AdviceLines))
        {
            gameContext.DrawLabel(shape.Padding, y, line, color: AdviceColor);
            y += shape.LineHeight;
        }

        if (shape.Panel.Width > 0f)
        {
            DrawPanel(shape);
        }
    }

    private ScreenLayout MeasureLayout()
    {
        float width = gameContext.ScreenWidth;
        float height = gameContext.ScreenHeight;
        var line = TextHeight();

        // An even padding keeps the lines of a terminal (two pixel rows for a text row) on whole text rows.
        var padding = 2f * MathF.Round(line / 8f);
        var margin = MathF.Max(1f, padding);
        var adviceLines = Math.Max(1, Wrap(SiteGuide.LongestAdvice, width - margin * 2f).Count);
        var hud = (1 + adviceLines) * line + padding;
        var size = MathF.Floor(MathF.Max(0f, MathF.Min(height - hud, width)));
        var room = width - size;
        if (room >= TextWidth(ShortJobSample) + margin * 2f)
        {
            var top = MathF.Floor(hud + (height - hud - size) / 2f);
            var panel = new RectangleF(size, hud, room, MathF.Max(0f, height - hud));
            return new ScreenLayout(line, margin, adviceLines, hud, 0f, top, size, panel, 0, room >= TextWidth(LongJobSample) + margin * 2f);
        }

        // No room beside the plot: the jobs get lines of the HUD, as many as they take with every job at 100%.
        var jobLines = Math.Max(1, Pack(Jobs(false).Select(job => job.Name + " 100%"), JobSeparator, width - margin * 2f).Count);
        hud += jobLines * line;
        size = MathF.Floor(MathF.Max(0f, MathF.Min(height - hud, width)));
        return new ScreenLayout(line, margin, adviceLines, hud, MathF.Floor((width - size) / 2f), MathF.Floor(hud + (height - hud - size) / 2f), size,
            RectangleF.Empty, jobLines, false);
    }

    private void DrawPanel(ScreenLayout shape)
    {
        var panel = shape.Panel;
        gameContext.DrawBox(panel.Left, panel.Top, panel.Width, panel.Height, true, PanelBack);

        var line = shape.LineHeight;
        var left = panel.Left + shape.Padding;
        var width = panel.Width - shape.Padding * 2f;
        var y = panel.Top + shape.Padding / 2f;

        // A terminal measures a text row as two pixel rows with room round it: there the bar fills the row of the text.
        var barHeight = line < 8f ? MathF.Max(1f, MathF.Floor(line / 2f)) : MathF.Round(line * 0.85f);
        foreach (var (name, share, percent, done) in Jobs(shape.LongJobNames))
        {
            if (y + line > panel.Bottom)
            {
                return;
            }

            gameContext.DrawBox(left, y, width, barHeight, true, BarTrack);
            gameContext.DrawBox(left, y, MathF.Round(width * (float)Math.Clamp(share, 0, 1)), barHeight, true, done ? BarDone : BarFill);
            gameContext.DrawLabel(left + MathF.Floor(shape.Padding / 2f), y, String.Create(CultureInfo.InvariantCulture, $"{name} {percent}%"), color: LabelColor);
            y += line;
        }

        y += 2f * MathF.Floor(line / 4f);
        foreach (var part in KeyLines.SelectMany(text => Wrap(text, width)))
        {
            if (y + line > panel.Bottom)
            {
                return;
            }

            gameContext.DrawLabel(left, y, part, color: HintColor);
            y += line;
        }
    }

    // The jobs with their names, their share of the bar, their percent and whether they are done.
    private (string Name, double Share, int Percent, bool Done)[] Jobs(bool longNames)
    {
        var progress = site.Progress;
        var house = site.House.Share;
        return
        [
            (longNames ? "Dig the foundation pit" : "Pit", progress.Pit / ConstructionSite.ReadyShare, SiteGuide.PercentOfGoal(progress.Pit), progress.Pit >= ConstructionSite.ReadyShare),
            (longNames ? "Roll the road flat" : "Road", progress.Road / ConstructionSite.ReadyShare, SiteGuide.PercentOfGoal(progress.Road), progress.Road >= ConstructionSite.ReadyShare),
            (longNames ? "Haul soil" : "Haul", progress.Haul, SiteGuide.PercentOfWhole(progress.Haul), progress.Haul >= 1),
            (longNames ? "Pour the foundation" : "Pour", progress.Concrete, SiteGuide.PercentRounded(progress.Concrete), progress.Concrete >= 1),
            (longNames ? "The house" : "House", house, SiteGuide.PercentRounded(house), site.IsDone)
        ];
    }

    // The jobs in the HUD: whole jobs on a line, as many as fit.
    private List<string> JobLines(float width) =>
        Pack(Jobs(false).Select(job => String.Create(CultureInfo.InvariantCulture, $"{job.Name} {job.Percent}%")), JobSeparator, width);

    // Every block shows one sample of the grid: a sample per block on a large screen, a pixel per block on a small one.
    // The blocks of a row that get the same color are drawn as one box.
    private void DrawGround(int size)
    {
        var count = site.Ground.Count;
        var blocks = Math.Min(count, size);
        var left = (int)plotLeft;
        var top = (int)plotTop;
        for (var blockRow = 0; blockRow < blocks; blockRow++)
        {
            var row = Math.Min(count - 1, (int)((blockRow + 0.5) * count / blocks));
            var rowTop = top + blockRow * size / blocks;
            var rowHeight = top + (blockRow + 1) * size / blocks - rowTop;
            var runStart = 0;
            var runColor = GroundColor(Math.Min(count - 1, (int)(0.5 * count / blocks)), row);
            for (var block = 1; block <= blocks; block++)
            {
                var color = block < blocks ? GroundColor(Math.Min(count - 1, (int)((block + 0.5) * count / blocks)), row) : 0;
                if (block < blocks && color == runColor)
                {
                    continue;
                }

                var runLeft = left + runStart * size / blocks;
                var runRight = left + block * size / blocks;
                gameContext.DrawBox(runLeft, rowTop, runRight - runLeft, rowHeight, true, Color.FromArgb(runColor));
                runStart = block;
                runColor = color;
            }
        }
    }

    private int GroundColor(int column, int row)
    {
        var ground = site.Ground;
        var count = ground.Count;
        var index = ground.IndexOf(column, row);
        double height = ground.HeightOf(index);
        Color material;
        if (site.RoadLevelOf(index) != null)
        {
            material = site.IsPressed(index) ? Pressed : Gravel;
        }
        else if (site.IsPitCell(index) && site.IsDugToFloor(index))
        {
            material = PitFloor;
        }
        else
        {
            var moved = Math.Abs(height - ground.FirstHeightOf(index));
            material = Blend(Grass, Earth, Math.Round(Math.Min(1, moved / EarthDepth) * EarthSteps) / EarthSteps);
        }

        // The light comes from the upper left: a slope that rises to the right or downwards faces it.
        double east = ground.HeightOf(ground.IndexOf(Math.Min(count - 1, column + 1), row));
        double west = ground.HeightOf(ground.IndexOf(Math.Max(0, column - 1), row));
        double south = ground.HeightOf(ground.IndexOf(column, Math.Min(count - 1, row + 1)));
        double north = ground.HeightOf(ground.IndexOf(column, Math.Max(0, row - 1)));
        var light = 1 + HeightLight * height + SlopeLight * (east - west + south - north);
        light = Math.Round(Math.Clamp(light, 0.5, 1.4) * LightSteps) / LightSteps;
        return Shade(material, light).ToArgb();
    }

    private void DrawDumpSite()
    {
        var dump = site.Dump;
        FillArea(dump.X - dump.Radius, dump.Z - dump.Radius, dump.Radius * 2, dump.Radius * 2, Yard);
        DrawRing(dump.X, dump.Z, dump.Radius, YardRing);
        if (site.Hauled <= 0)
        {
            return;
        }

        // The soil heap grows with the hauled soil, as in the browser version. The frame looks along x (to the right),
        // so its right hand side is downwards: the lit side of the heap is up and to the left.
        var size = Math.Min(3.2, 0.5 + Math.Cbrt(site.Hauled) * 0.42);
        var frame = new Frame(dump.X, dump.Z, Math.PI / 2);
        FillOval(frame, 0, 0, size, size * 0.75, MoundShade);
        FillOval(frame, -0.08 * size, -0.06 * size, size * 0.85, size * 0.62, Mound);
        FillOval(frame, -0.25 * size, -0.2 * size, size * 0.4, size * 0.3, MoundLight);
    }

    private void DrawPourZone()
    {
        var zone = site.PourZone;
        var inviting = site.Progress.IsPrepared && site.Concrete < 1;
        gameContext.DrawBox(ScreenX(zone.X - zone.HalfWidth), ScreenY(zone.Z - zone.HalfLength),
            (float)(zone.HalfWidth * 2 * pixelsPerMetre), (float)(zone.HalfLength * 2 * pixelsPerMetre), false, inviting ? PourReady : PourIdle);
    }

    // The slab spreads from the middle as it is poured, the walls go round the slab, and the roof closes from its ridge.
    private void DrawHouse()
    {
        var stages = site.House;
        var pit = site.Pit;
        if (stages.Slab > 0)
        {
            var share = Math.Sqrt(stages.Slab);
            var slabWidth = (pit.Width - 1) * share;
            var slabLength = (pit.Length - 1) * share;
            FillArea(pit.X - slabWidth / 2, pit.Z - slabLength / 2, slabWidth, slabLength, Concrete);
        }

        var width = pit.Width - 1.4;
        var length = pit.Length - 1.4;
        if (stages.Walls > 0)
        {
            DrawWalls(pit.X, pit.Z, width, length, stages.Walls);
        }

        if (stages.Roof > 0)
        {
            var roofWidth = width + 1;
            var depth = (length / 2 + 0.6) * stages.Roof;
            FillArea(pit.X - roofWidth / 2, pit.Z - depth, roofWidth, depth, RoofLit);
            FillArea(pit.X - roofWidth / 2, pit.Z, roofWidth, depth, RoofShaded);
            gameContext.DrawSegment(ScreenX(pit.X - roofWidth / 2), ScreenY(pit.Z), ScreenX(pit.X + roofWidth / 2), ScreenY(pit.Z), RoofRidge,
                MathF.Max(1f, (float)(0.15 * pixelsPerMetre)));
        }
    }

    private void DrawWalls(double x, double z, double width, double length, double share)
    {
        const double thickness = 0.3;
        (double X, double Z)[] corners =
        [
            (x - width / 2, z - length / 2),
            (x + width / 2, z - length / 2),
            (x + width / 2, z + length / 2),
            (x - width / 2, z + length / 2)
        ];
        var left = share * 2 * (width + length);
        for (var i = 0; i < corners.Length && left > 0; i++)
        {
            var (fromX, fromZ) = corners[i];
            var (toX, toZ) = corners[(i + 1) % corners.Length];
            var side = double.Hypot(toX - fromX, toZ - fromZ);
            var built = Math.Min(side, left) / side;
            var endX = fromX + (toX - fromX) * built;
            var endZ = fromZ + (toZ - fromZ) * built;
            FillArea(Math.Min(fromX, endX) - thickness / 2, Math.Min(fromZ, endZ) - thickness / 2,
                Math.Abs(endX - fromX) + thickness, Math.Abs(endZ - fromZ) + thickness, Wall);
            left -= side;
        }

        if (share >= 1)
        {
            foreach (var windowX in new[] { x - width / 4, x + width / 4 })
            {
                FillArea(windowX - 0.6, z + length / 2 - 0.17, 1.2, 0.34, Window);
            }
        }
    }

    private void DrawCones()
    {
        var road = site.Road;
        for (var x = road.Start + 2; x < road.End; x += 5)
        {
            foreach (var side in new[] { -1, 1 })
            {
                DrawDot(x, road.Z + side * (road.Width / 2 + 0.4), 0.25, Cone);
            }
        }
    }

    // The tape is red and white where there is room for the stripes, the gate is the gap in its lower line.
    private void DrawTape()
    {
        var fence = site.Fence;
        (double X, double Z) southWest = (fence.West, fence.South);
        (double X, double Z) southEast = (fence.East, fence.South);
        (double X, double Z) northEast = (fence.East, fence.North);
        (double X, double Z) northWest = (fence.West, fence.North);
        (double X, double Z) gateEnd = (fence.GateEnd, fence.North);
        (double X, double Z) gateStart = (fence.GateStart, fence.North);
        var westPart = fence.GateStart > fence.West + 0.01;

        var lines = new List<((double X, double Z) From, (double X, double Z) To)> { (southWest, southEast), (southEast, northEast), (northEast, gateEnd) };
        if (westPart)
        {
            lines.Add((gateStart, northWest));
        }

        lines.Add((northWest, southWest));
        var thickness = MathF.Max(1f, (float)(0.12 * pixelsPerMetre));
        var striped = pixelsPerMetre >= 6;
        foreach (var (from, to) in lines)
        {
            var length = double.Hypot(to.X - from.X, to.Z - from.Z);
            var pieces = striped ? Math.Max(1, (int)Math.Ceiling(length / 0.6)) : 1;
            for (var piece = 0; piece < pieces; piece++)
            {
                var start = (double)piece / pieces;
                var end = (piece + 1.0) / pieces;
                gameContext.DrawSegment(
                    ScreenX(from.X + (to.X - from.X) * start), ScreenY(from.Z + (to.Z - from.Z) * start),
                    ScreenX(from.X + (to.X - from.X) * end), ScreenY(from.Z + (to.Z - from.Z) * end),
                    piece % 2 == 0 ? Tape : TapeWhite, thickness);
            }
        }

        var posts = new List<(double X, double Z)> { southWest, southEast, northEast, northWest, gateEnd };
        if (westPart)
        {
            posts.Add(gateStart);
        }

        foreach (var (x, z) in posts)
        {
            DrawDot(x, z, 0.14, Stake);
        }
    }

    // Where the excavator dumps its bucket: the truck takes the soil when its middle is in this ring.
    private void DrawTruckTarget()
    {
        var excavator = site.MachineOf(MachineKind.Excavator);
        var truck = site.MachineOf(MachineKind.Truck);
        var driving = site.ActiveMachine.Kind;
        var wanted = (driving == MachineKind.Excavator && excavator.Load > 0.01)
            || (driving == MachineKind.Truck && truck.Load < truck.Capacity && site.Progress.Haul < 1);
        if (!wanted || site.Building > 0)
        {
            return;
        }

        var (x, z) = MachineRules.DumpPointOf(excavator);
        var inReach = double.Hypot(truck.X - x, truck.Z - z) <= ConstructionSite.TruckReach;
        DrawRing(x, z, ConstructionSite.TruckReach, inReach ? TargetInReach : TargetRing);
    }

    private void DrawMachines()
    {
        var active = site.ActiveMachine;
        foreach (var machine in site.Machines)
        {
            if (machine != active)
            {
                DrawMachine(machine);
            }
        }

        DrawMachine(active);
        DrawRing(active.X, active.Z, MachineRules.RadiusOf(active.Kind), Highlight);
    }

    private void DrawMachine(SiteMachine machine)
    {
        switch (machine.Kind)
        {
            case MachineKind.Excavator:
                DrawExcavator(machine);
                break;
            case MachineKind.Roller:
                DrawRoller(machine);
                break;
            case MachineKind.Truck:
                DrawTruck(machine, mixer: false);
                break;
            default:
                DrawTruck(machine, mixer: true);
                break;
        }
    }

    // The tracks turn with the machine, the cab, the boom and the bucket swing to the right while it dumps.
    private void DrawExcavator(SiteMachine excavator)
    {
        var body = new Frame(excavator.X, excavator.Z, excavator.Yaw);
        FillPart(body, 0, 0, 2.6, 1.6, Dark);
        foreach (var side in new[] { -1.1, 1.1 })
        {
            FillPart(body, 0, side, 3.6, 0.7, Dark);
            DrawLinks(body, side, 3.6, 0.7, excavator.Travelled);
        }

        var cab = body with { Yaw = excavator.Yaw - MachineRules.SwingOf(excavator) };
        var scoop = excavator.Phase == MachinePhase.Scoop ? Math.Sin(Math.PI * Math.Min(1, excavator.PhaseTime / MachineRules.ScoopSeconds)) : 0;
        FillPart(cab, -0.3, 0, 3.0, 2.4, MachineYellow);
        FillPart(cab, -1.55, 0, 0.5, 2.4, MachineShade);
        FillPart(cab, 0.6, 0.6, 1.1, 1.0, CabRoof);
        FillPart(cab, 1.1, 0.6, 0.16, 0.9, Glass);

        // The boom reaches the bucket at its working distance; a raised bucket looks a little larger.
        const double boomStart = 0.9;
        const double boomEnd = MachineRules.Reach - 0.35;
        if (0.45 * pixelsPerMetre < 1.5)
        {
            var (fromX, fromZ) = cab.At(boomStart, 0);
            var (toX, toZ) = cab.At(boomEnd, 0);
            gameContext.DrawSegment(ScreenX(fromX), ScreenY(fromZ), ScreenX(toX), ScreenY(toZ), MachineYellow);
        }
        else
        {
            FillPart(cab, (boomStart + boomEnd) / 2, 0, boomEnd - boomStart, 0.45, MachineYellow);
            FillPart(cab, boomStart + 0.4, 0, 0.5, 0.6, MachineShade);
        }

        FillPart(cab, MachineRules.Reach, 0, 0.8 + 0.2 * scoop, 1.0 + 0.3 * scoop, Dark);
        if (excavator.Load > 0.01)
        {
            FillPart(cab, MachineRules.Reach, 0, 0.5, 0.7, Earth);
        }
    }

    // The drum in front turns as the roller rolls; the operator sits under the roof at the rear.
    private void DrawRoller(SiteMachine roller)
    {
        var body = new Frame(roller.X, roller.Z, roller.Yaw);
        foreach (var side in new[] { -1.0, 1.0 })
        {
            FillPart(body, -1.3, side * 0.85, 1.2, 0.5, Dark);
            FillPart(body, 0.8, side * 1.17, 1.3, 0.15, MachineShade);
        }

        FillPart(body, -1.0, 0, 2.4, 1.6, MachineYellow);
        FillPart(body, -0.8, 0, 1.3, 1.5, CabRoof);
        FillPart(body, -0.2, 0, 0.12, 1.3, Glass);
        FillPart(body, 1.4, 0, 1.5, 2.2, Steel);
        if (pixelsPerMetre >= 5)
        {
            var turn = roller.Travelled / 0.75;
            for (var rib = 0; rib < 4; rib++)
            {
                var angle = turn + rib * Math.PI / 2;
                if (Math.Cos(angle) > 0)
                {
                    FillPart(body, 1.4 + 0.75 * Math.Sin(angle), 0, 0.1, 2.2, SteelRib);
                }
            }
        }
    }

    // The truck carries a heap of soil in its bed, the mixer turns its drum and pours from the chute at its rear.
    private void DrawTruck(SiteMachine truck, bool mixer)
    {
        var body = new Frame(truck.X, truck.Z, truck.Yaw);
        foreach (var axle in new[] { -1.5, 1.35 })
        {
            foreach (var side in new[] { -1.0, 1.0 })
            {
                FillPart(body, axle, side, 1.1, 0.42, Dark);
            }
        }

        if (mixer)
        {
            FillPart(body, -0.5, 0, 3.4, 1.5, Bed);
            FillPart(body, -2.0, 0, 0.5, 0.3, Dark);
            FillPart(body, -0.65, 0, 2.4, 2.1, MixerDrum);
            var turn = truck.Phase == MachinePhase.Pour ? truck.PhaseTime * 1.7 : 0;
            if (pixelsPerMetre >= 4)
            {
                for (var stripe = 0; stripe < 3; stripe++)
                {
                    var along = ((turn / (2 * Math.PI) + stripe / 3.0) % 1.0) * 1.8 - 0.9;
                    FillStrip(body, (-0.65 + along - 0.25, -1.0), (-0.65 + along + 0.25, 1.0), 0.16, MixerStripe);
                }
            }

            if (truck.Phase == MachinePhase.Pour)
            {
                var size = 0.4 + 0.08 * Math.Sin(truck.PhaseTime * 9);
                FillOval(body, -2.45, 0, size, size, WetConcrete);
            }
        }
        else
        {
            FillPart(body, -0.5, 0, 3.2, 2.2, Bed);
            FillPart(body, -0.5, 0, 2.9, 1.9, BedInside);
            var fill = truck.Capacity > 0 ? Math.Clamp(truck.Load / truck.Capacity, 0, 1) : 0;
            if (fill > 0.01)
            {
                var size = 0.55 + 0.45 * fill;
                FillOval(body, -0.5, 0, 1.25 * size, 0.85 * size, Mound);
                FillOval(body, -0.4, -0.15, 0.7 * size, 0.45 * size, MoundLight);
            }
        }

        FillPart(body, 1.75, 0, 1.7, 2.0, TruckYellow);
        FillPart(body, 1.6, 0, 1.1, 1.7, CabRoof);
        FillPart(body, 2.52, 0, 0.18, 1.6, Glass);
    }

    // The links of a track run back as the machine drives forward.
    private void DrawLinks(Frame body, double side, double length, double width, double travelled)
    {
        const double spacing = 0.45;
        if (pixelsPerMetre * spacing < 3)
        {
            return;
        }

        var offset = (travelled % spacing + spacing) % spacing;
        for (var along = -length / 2 + spacing - offset; along < length / 2; along += spacing)
        {
            FillPart(body, along, side, 0.08, width, TrackLink);
        }
    }

    private void DrawOverlay(ScreenLayout shape)
    {
        var text = paused ? "Paused · P: go on" : site.IsDone ? SiteGuide.NoteOf(site) : null;
        if (text == null)
        {
            return;
        }

        var line = shape.LineHeight;
        var middle = MathF.Floor(shape.PlotTop + shape.PlotSize / 2f - line);
        gameContext.DrawBox(shape.PlotLeft, middle, shape.PlotSize, line * 2f, true, OverlayBack);
        var textWidth = TextWidth(text);
        gameContext.DrawLabel(MathF.Max(shape.PlotLeft, shape.PlotLeft + (shape.PlotSize - textWidth) / 2f), middle + MathF.Floor(line / 2f), text, color: LabelColor);
    }

    private float ScreenX(double x) => plotLeft + (float)((x + HalfExtent) * pixelsPerMetre);

    private float ScreenY(double z) => plotTop + (float)((z + HalfExtent) * pixelsPerMetre);

    private PointF ScreenPoint((double X, double Z) point) => new(ScreenX(point.X), ScreenY(point.Z));

    // A rectangle of the ground given by its corner nearest to the upper left and its size, in metres.
    private void FillArea(double x, double z, double width, double length, Color color)
    {
        gameContext.DrawBox(ScreenX(x), ScreenY(z), (float)(width * pixelsPerMetre), (float)(length * pixelsPerMetre), true, color);
    }

    // A box of a machine: its middle given forward and to the right of the middle of the frame, its length along the frame.
    private void FillPart(Frame frame, double forward, double right, double length, double width, Color color)
    {
        PointF[] corners =
        [
            ScreenPoint(frame.At(forward + length / 2, right + width / 2)),
            ScreenPoint(frame.At(forward + length / 2, right - width / 2)),
            ScreenPoint(frame.At(forward - length / 2, right - width / 2)),
            ScreenPoint(frame.At(forward - length / 2, right + width / 2))
        ];
        gameContext.DrawPolygon(corners, color);
    }

    // A band of the given width between two points of the frame.
    private void FillStrip(Frame frame, (double Forward, double Right) from, (double Forward, double Right) to, double width, Color color)
    {
        var along = double.Hypot(to.Forward - from.Forward, to.Right - from.Right);
        if (along <= 0)
        {
            return;
        }

        var normalForward = -(to.Right - from.Right) / along * width / 2;
        var normalRight = (to.Forward - from.Forward) / along * width / 2;
        PointF[] corners =
        [
            ScreenPoint(frame.At(from.Forward + normalForward, from.Right + normalRight)),
            ScreenPoint(frame.At(to.Forward + normalForward, to.Right + normalRight)),
            ScreenPoint(frame.At(to.Forward - normalForward, to.Right - normalRight)),
            ScreenPoint(frame.At(from.Forward - normalForward, from.Right - normalRight))
        ];
        gameContext.DrawPolygon(corners, color);
    }

    private void FillOval(Frame frame, double forward, double right, double radiusAlong, double radiusAcross, Color color)
    {
        const int corners = 14;
        var points = new PointF[corners];
        for (var i = 0; i < corners; i++)
        {
            var angle = 2 * Math.PI * i / corners;
            points[i] = ScreenPoint(frame.At(forward + Math.Cos(angle) * radiusAlong, right + Math.Sin(angle) * radiusAcross));
        }

        gameContext.DrawPolygon(points, color);
    }

    private void DrawRing(double x, double z, double radius, Color color)
    {
        gameContext.DrawDisc(ScreenX(x), ScreenY(z), MathF.Max(1f, (float)(radius * pixelsPerMetre)), false, color);
    }

    // A small round thing: a pixel when it would be smaller than one.
    private void DrawDot(double x, double z, double radius, Color color)
    {
        var size = (float)(radius * pixelsPerMetre);
        if (size < 1f)
        {
            gameContext.DrawBox(MathF.Floor(ScreenX(x)), MathF.Floor(ScreenY(z)), 1f, 1f, true, color);
        }
        else
        {
            gameContext.DrawDisc(ScreenX(x), ScreenY(z), size, true, color);
        }
    }

    private static Color Blend(Color from, Color to, double amount) => Color.FromArgb(
        (int)Math.Round(from.R + (to.R - from.R) * amount),
        (int)Math.Round(from.G + (to.G - from.G) * amount),
        (int)Math.Round(from.B + (to.B - from.B) * amount));

    private static Color Shade(Color color, double light) => Color.FromArgb(
        (int)Math.Clamp(Math.Round(color.R * light), 0, 255),
        (int)Math.Clamp(Math.Round(color.G * light), 0, 255),
        (int)Math.Clamp(Math.Round(color.B * light), 0, 255));

    // The words of the text in lines no wider than the width.
    private List<string> Wrap(string text, float width) =>
        TextWidth(text) <= width ? [text] : Pack(text.Split(' ', StringSplitOptions.RemoveEmptyEntries), " ", width);

    // The items in lines no wider than the width, joined by the separator; an item longer than the width gets a line of its own.
    private List<string> Pack(IEnumerable<string> items, string separator, float width)
    {
        var lines = new List<string>();
        var current = String.Empty;
        foreach (var item in items)
        {
            var longer = current.Length == 0 ? item : current + separator + item;
            if (current.Length > 0 && TextWidth(longer) > width)
            {
                lines.Add(current);
                current = item;
            }
            else
            {
                current = longer;
            }
        }

        if (current.Length > 0)
        {
            lines.Add(current);
        }

        return lines;
    }

    private float TextWidth(string text)
    {
        if (gameContext is ITextMeasureContext measure)
        {
            return measure.MeasureText(text, FontType.Normal).Width;
        }

        return text.Length * FontSize() * 0.55f;
    }

    private float TextHeight()
    {
        if (gameContext is ITextMeasureContext measure)
        {
            return measure.MeasureText("Ag", FontType.Normal).Height;
        }

        return FontSize() * 1.25f;
    }

    private static float FontSize()
    {
        var size = new TextPrimitive(0f, 0f, "A", FontType.Normal).Layout.FontSize;
        return size > 0f ? size : 12f;
    }
}

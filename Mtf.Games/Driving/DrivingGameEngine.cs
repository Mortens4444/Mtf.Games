using Mtf.Games.General;
using Mtf.Games.General.Arcade;
using Mtf.Games.Interfaces;
using Mtf.Games.Town;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.Numerics;

namespace Mtf.Games.Driving;

/// <summary>
/// Driving by the Hungarian Highway Code (KRESZ) in a small town among its traffic, seen from above: the "Driving" part
/// of the browser version's Highway Code page. The town has a main road with STOP and give way signs, a crossroads with
/// traffic lights, a roundabout, a school with a zebra crossing and a 30 limit, a one-way street, a stretch without
/// overtaking and an arm without a left turn; the others keep the rule of the right hand. The rules are watched
/// (<see cref="DrivingRules"/>): every fault gives penalty points, <see cref="DrivingRules.MaxPoints"/> of them revoke the
/// licence, a pedestrian hit at once. The tasks lead the car round the town; finishing all of them wins.
/// Up: gas, down: brake (pressed again at a standstill: reverse), left and right: steer, Q and E: the indicators,
/// H: the hazard lights, V: the view (<see cref="TownCamera"/>), A and D held: look left and right from the driver's
/// seat, Enter: back onto the nearest lane, Space: pause.
/// A host that shows the town itself (<see cref="ISceneContext"/>) is told what is in it (<see cref="Scenery"/>,
/// <see cref="Moment"/>) instead of the town being drawn on its canvas.
/// </summary>
/// <param name="context">The host.</param>
/// <param name="seed">The town's number; a random town without it.</param>
/// <param name="trafficCars">The number of the traffic's cars; the Traffic setting without it.</param>
/// <param name="layout">How the town is laid out; the Town setting without it.</param>
public sealed class DrivingGameEngine(IGameContext? context, int? seed = null, int? trafficCars = null, TownLayout? layout = null)
    : ArcadeGameEngineBase(context, null)
{
    private const float Step = 1f / 60f;
    private const int StepsPerMoment = 2;
    private const int TaskPoints = 100;
    private const int CleanBonus = 50;

    /// <summary>How far the driver turns the head to look aside (radians), and how fast (radians per second).</summary>
    public const float GlanceAngle = 1.3f;

    private const float GlanceRate = 5f;

    private static readonly Color HudBand = Color.FromArgb(22, 28, 36);
    private static readonly Color HudColour = TownMap.Hex(0xeef2f5);
    private static readonly Color HintText = TownMap.Hex(0xa9d4ff);
    private static readonly Color FaultText = TownMap.Hex(0xff8a80);
    private static readonly Color DoneText = TownMap.Hex(0x9be89b);

    // Field initializers run before the base constructor, which sets the first game up.
    private readonly int seed = seed ?? 0;
    private readonly int? trafficCars = trafficCars;
    private readonly TownLayout? layout = layout;
    private readonly TownHud hud = new(context!);
    private readonly TownView view = new(context!);
    private readonly TownCockpitView cockpit = new(context!);
    private readonly bool[] keysBefore = new bool[4];
    private readonly Stopwatch clock = Stopwatch.StartNew();
    private double lastMoment;

    // Assigned by SetupLevel, which the base constructor invokes.
    private TownMap town = null!;
    private TownCrossing zebra = null!;
    private TownTraffic traffic = null!;
    private TownWorld world = null!;
    private TownVehicle car = null!;
    private Color paint;
    private TownCarModel body;
    private bool engineSound = true;
    private DrivingRules rules = null!;
    private IReadOnlyList<DrivingTask> tasks = [];
    private TownRandom random = null!;
    private int signal;
    private bool hazard;
    private float time;
    private int taskIndex;
    private bool taskClean;
    private float parked;
    private float doneShown = -10f;
    private TownFollowCamera follow = new();
    private TownCamera viewMode = TownFollowCamera.Load(context, ViewSetting, chosenView);
    private float viewShown = -10f;
    private int faultsShown;
    private List<TownTrafficCar> buses = [];
    private TownMotorwayTraffic motorway = null!;
    private TownRailTraffic railTraffic = null!;
    private float bellRung = -10f;
    private float hornSounded = -10f;
    private float crossingRung = -10f;
    private bool wasOnRing;
    private int busesBefore;
    private TownScenery? scenery;
    private bool sceneryShown;
    private float glance;

    /// <summary>The town of the game.</summary>
    public TownMap Town => town;

    public TownVehicle Car => car;

    public TownTraffic Traffic => traffic;

    /// <summary>The traffic of the motorway.</summary>
    public TownMotorwayTraffic Motorway => motorway;

    /// <summary>The trams and the trains.</summary>
    public TownRailTraffic Rails => railTraffic;

    public DrivingRules Rules => rules;

    public IReadOnlyList<DrivingTask> Tasks => tasks;

    public int TasksDone => taskIndex;

    /// <summary>The indicator: -1 left, 1 right, 0 off.</summary>
    public int Signal => signal;

    /// <summary>The hazard lights: every indicator blinks, none of them tells a turn.</summary>
    public bool Hazard => hazard;

    /// <summary>How far the driver looks aside now (radians, + to the right): A and D held turn the head.</summary>
    public float Glance => glance;

    // The turn the indicators tell: none while the hazard lights blink.
    private int Told => hazard ? 0 : signal;

    public float GameTime => time;

    /// <summary>What stands still in the town of this game, for a host that shows the town itself (laid out when first asked for).</summary>
    public TownScenery Scenery => scenery ??= TownScenery.Of(town, world.Buildings, world.Trees, zebra);

    /// <summary>What moves in the town now: the player's car, the traffic, the walkers, the lights, the place of the task.</summary>
    public TownMoment Moment => TownMoment.Of(Scenery, Scene(), car, Look(), View, glance: glance);

    // The view chosen last: a new game starts with it, and the host keeps it for the next run under this name.
    private const string ViewSetting = "Driving.View";

    private static readonly MenuSetting ViewChoice = new("View", ViewSetting,
        [new("North up", nameof(TownCamera.NorthUp)), new("Heading up", nameof(TownCamera.HeadingUp)), new("Overview", nameof(TownCamera.Overview)), new("Driver's seat", nameof(TownCamera.Inside))]);

    private static readonly MenuSetting TrafficChoice = new("Traffic", "Driving.Traffic", [new("Light", "8"), new("Normal", "20"), new("Heavy", "36")], 1);

    private static readonly MenuSetting BodyChoice = new("Car", "Driving.CarBody",
    [
        new("Hatchback", nameof(TownCarModel.Hatchback)), new("Saloon", nameof(TownCarModel.Sedan)), new("Estate", nameof(TownCarModel.Estate)),
        new("SUV", nameof(TownCarModel.Suv)), new("Pickup", nameof(TownCarModel.Pickup)), new("Sports car", nameof(TownCarModel.Coupe)), new("Van", nameof(TownCarModel.Van))
    ]);

    private static readonly MenuSetting ColourChoice = new("Colour", "Driving.CarColour",
    [
        new("Red", "c92238"), new("Blue", "2f6fb5"), new("Green", "2e7d4f"), new("Yellow", "f2c230"),
        new("White", "f2f2f2"), new("Black", "2a2a2a"), new("Silver", "a8adb3"), new("Orange", "e8742a")
    ]);

    private static readonly MenuSetting SoundChoice = new("Engine sound", "Driving.EngineSound", [new("On", "on"), new("Off", "off")]);

    private static readonly MenuSetting TownChoice = new("Town", "Driving.Town", [new("Varied", nameof(TownLayout.Varied)), new("Classic grid", nameof(TownLayout.Grid))]);

    /// <summary>The settings of the menu's Settings page: the town, the view, the traffic, the car, its colour, the engine sound.</summary>
    public static IReadOnlyList<MenuSetting> Settings => [TownChoice, ViewChoice, TrafficChoice, BodyChoice, ColourChoice, SoundChoice];

    /// <summary>The paint of the player's car.</summary>
    public Color CarColour => paint;
    private static TownCamera chosenView;

    /// <summary>How the town is seen; V changes it, and the next game (and the next run) starts with the view chosen last.</summary>
    public TownCamera View
    {
        get => viewMode;
        set
        {
            viewMode = value;
            chosenView = value;
        }
    }

    protected override int InitialLives => 1;

    /// <summary>
    /// True (the default): a slow host gets more steps in a moment, so the town keeps the real time. False: every
    /// moment is two steps, 1/30 s, as tests and pictures want it.
    /// </summary>
    public bool RealTime { get; set; } = true;

    /// <summary>
    /// The small map in the top right corner, below the status lines, instead of the bottom right one: a host with
    /// buttons on a touch screen has them in the bottom corners.
    /// </summary>
    public bool MapAtTop { get; set; }

    public override string ResultLine => $"Score: {Score}   Tasks: {taskIndex}/{tasks.Count}   Penalty points: {rules.Points}";

    protected override int HudHeight => (int)MathF.Ceiling(hud.LineHeight * 3.3f) + 1;

    protected override void SetupLevel()
    {
        var number = seed > 0 ? seed : 1 + (int)((uint)Environment.TickCount % 9999);
        var store = gameContext as IGameSettings;
        town = new TownMap(number, layout ?? (Enum.TryParse<TownLayout>(TownChoice.ValueIn(store), out var chosen) ? chosen : TownLayout.Varied), rails: true);
        zebra = new TownCrossing(town);
        random = new TownRandom((uint)(number * 13 + 5));
        var start = Start(town);
        // The traffic setting is for the grid town; the bigger one gets as many cars for its size.
        var cars = trafficCars ?? (int)MathF.Round(int.Parse(TrafficChoice.ValueIn(store), CultureInfo.InvariantCulture) * town.Size / ((TownMap.Grid - 1) * TownMap.Block));
        traffic = new TownTraffic(town, Math.Max(0, cars), new TownRandom((uint)(number * 31 + 7)), start.Position, 25f);
        railTraffic = new TownRailTraffic(town, new TownRandom((uint)(number * 19 + 5)));
        traffic.Rails = railTraffic;

        // Not everyone keeps the rules; a police car and an ambulance are called out now and then.
        traffic.MakeReckless(6);
        traffic.AddService(TownVehicleKind.PoliceCar, 25f, start.Position, 40f);
        traffic.AddService(TownVehicleKind.Ambulance, 70f, start.Position, 40f);
        body = Enum.TryParse<TownCarModel>(BodyChoice.ValueIn(store), out var model) ? model : TownCarModel.Hatchback;
        paint = TownMap.Hex(int.Parse(ColourChoice.ValueIn(store), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
        engineSound = SoundChoice.ValueIn(store) != "off";
        var buildings = town.Lots.Where(lot => lot.House is not null).Select(lot => lot.House!).ToList();
        world = new TownWorld(town, buildings, [.. town.Lots.Select(lot => lot.Tree)]);
        car = new TownVehicle(TownVehicleSpec.Of(body), start);
        rules = new DrivingRules(town, true);
        tasks = DrivingTask.Of(town, zebra);
        buses = [.. traffic.Cars.Where(other => other.Bus)];
        motorway = new TownMotorwayTraffic(town.Motorway, new TownRandom((uint)(number * 17 + 3)));
        wasOnRing = false;
        busesBefore = 0;
        scenery = null;
        sceneryShown = false;
        signal = 0;
        hazard = false;
        time = 0f;
        taskIndex = 0;
        taskClean = true;
        parked = 0f;
        doneShown = -10f;
        faultsShown = 0;
        glance = 0f;
        bellRung = -10f;
        hornSounded = -10f;
        crossingRung = -10f;
        follow = new TownFollowCamera();
        follow.Place(start.Position);
    }

    /// <summary>The start: on the street by the market, heading east.</summary>
    public static TownPose Start(TownMap town)
    {
        ArgumentNullException.ThrowIfNull(town);
        var corner = town.JunctionAt(0, 0)!;
        var next = town.JunctionAt(1, 0)!;
        var arm = corner.Arms.First(arm => corner.StreetOf(arm)?.Other(corner) == next);
        return TownPath.Along(TownMap.LaneOf(corner, next, arm), 30f);
    }

    protected override void UpdateGame()
    {
        if (gameContext.GetButtonStates() is IKeyButtonStates keys)
        {
            Toggle(keys.IsKeyPressed('Q'), 0, -1);
            Toggle(keys.IsKeyPressed('E'), 1, 1);
            var down = keys.IsKeyPressed('V');
            if (down && !keysBefore[2])
            {
                View = TownFollowCamera.Next(View);
                TownFollowCamera.Save(gameContext, ViewSetting, View);
                viewShown = time;
                PlayTone(520, 30);
            }

            keysBefore[2] = down;
            var hazardKey = keys.IsKeyPressed('H');
            if (hazardKey && !keysBefore[3] && !rules.Failed)
            {
                hazard = !hazard;
                PlayTone(600, 40);
            }

            keysBefore[3] = hazardKey;
        }

        if (Buttons.WasPressed(ArcadeButton.Secondary))
        {
            Recover();
        }

        var throttle = Buttons.IsHeld(ArcadeButton.Up) ? 1f : 0f;
        var brake = Buttons.IsHeld(ArcadeButton.Down) ? 1f : 0f;
        var steer = Buttons.HorizontalAxis;
        var steps = StepsNow();
        var aside = gameContext.GetButtonStates() is IKeyButtonStates eyes ? (eyes.IsKeyPressed('D') ? 1f : 0f) - (eyes.IsKeyPressed('A') ? 1f : 0f) : 0f;
        Turn(aside * GlanceAngle, steps * Step);
        for (var k = 0; k < steps && inGame; k++)
        {
            Simulate(throttle, brake, steer, k == 0 && Buttons.WasPressed(ArcadeButton.Down));
        }

        // The engine sounds while the game runs; the host fades it out when the game stops setting it. The sirens of
        // the police car and the ambulance on a call sound by their distance.
        if (inGame && engineSound && gameContext is IVehicleSoundContext sound)
        {
            var (revolutions, load) = car.Engine(car.Reversing ? brake : throttle);
            sound.SetEngine(revolutions, load);
            foreach (var unit in traffic.Cars.Where(other => other.Siren))
            {
                var volume = Math.Clamp(1f - Vector2.Distance(unit.Pose.Position, car.Position) / 250f, 0f, 1f);
                if (volume > 0f)
                {
                    sound.SetSiren(unit.Kind == TownVehicleKind.PoliceCar ? SirenKind.Police : SirenKind.Ambulance, volume);
                }
            }
        }
    }

    // The steps of this moment: two for a moment of the planned length, more when the host is slower, so the town
    // keeps the real time.
    private int StepsNow()
    {
        if (!RealTime)
        {
            return StepsPerMoment;
        }

        var now = clock.Elapsed.TotalSeconds;
        var elapsed = now - lastMoment;
        lastMoment = now;
        return Math.Clamp((int)Math.Round(elapsed / Step), StepsPerMoment, 5);
    }

    /// <summary>One step of the simulation: the car with these pedals and this steering.</summary>
    public void Simulate(float throttle, float brake, float steer, bool freshBrake)
    {
        time += Step;
        zebra.Step(Step, random);
        var me = Contender();
        railTraffic.Step(Step, [.. traffic.Cars.Select(other => other.Obstacle), car.Obstacle]);
        traffic.Step(Step, me is null ? [] : [me], [car.Obstacle with { Hazard = hazard }, .. railTraffic.Obstacles()], zebra);
        RailSounds();
        if (traffic.Cars.Any(other => other.Honks && Vector2.Distance(other.Pose.Position, car.Position) < 40f))
        {
            PlayTone(415, 260);
        }

        motorway.Step(Step, rules.MotorwayPlace, car.Speed);
        world.SetMovers([.. traffic.Cars.Select(other => (other.Obstacle, (object)other)),
            .. motorway.Cars.Select(other => (motorway.ObstacleOf(other), (object)other)),
            .. railTraffic.Active.SelectMany(vehicle => vehicle.Obstacles().Select(obstacle => (obstacle, (object)vehicle)))]);
        car.Drive(Step, throttle, brake, steer, freshBrake, world);
        if (car.Bump != TownBump.None && car.Impact > 2f)
        {
            rules.Crashed(time);
            PlayTone(140, 80);
        }

        if (world.LastHit is TownTrafficCar hit)
        {
            hit.Stunned = 3f;
        }
        else if (world.LastHit is TownMotorwayCar rammed)
        {
            rammed.Stunned = 3f;
        }
        else if (world.LastHit is TownRailVehicle { Kind: TownRailKind.Train })
        {
            rules.HitByTrain(time);
        }

        var said = rules.Faults.Count;
        rules.Watch(new DrivingState(car.Position, car.Heading, car.Speed, Told, car.Spec.Length, car.Spec.Width),
            traffic.Cars.Select(other => other.Contender()).ToList(), time, Step, zebra, buses, motorway, railTraffic);
        if (rules.CancelSignal)
        {
            signal = 0;
        }

        if (rules.Faults.Count > said)
        {
            taskClean = false;
            PlayTone(330, 120);
        }

        CheckTask();
        if (rules.Failed)
        {
            Lost();
        }
    }

    private void CheckTask()
    {
        if (taskIndex >= tasks.Count)
        {
            return;
        }

        var task = tasks[taskIndex];
        bool reached;
        wasOnRing |= rules.MotorwayPlace is { Part: TownMotorwayPart.Ring, D: > 0f };
        if (task.Motorway)
        {
            reached = wasOnRing && rules.MotorwayPlace is { Part: TownMotorwayPart.Exit };
        }
        else if (task.Bus)
        {
            reached = rules.BusesLetOut > busesBefore;
        }
        else if (task.Park)
        {
            parked = TownMap.CarPark.Contains(car.Position.X, car.Position.Y) && MathF.Abs(car.Speed) < 0.3f ? parked + Step : 0f;
            reached = parked >= 1f;
        }
        else
        {
            reached = Vector2.Distance(car.Position, task.Point) < task.Radius;
        }

        if (!reached)
        {
            return;
        }

        AddScore(TaskPoints + (taskClean ? CleanBonus : 0));
        taskIndex++;
        busesBefore = rules.BusesLetOut;
        taskClean = true;
        parked = 0f;
        doneShown = time;
        PlayTone(880, 120);
        if (taskIndex >= tasks.Count)
        {
            Won();
        }
    }

    // The bell of a tram that brakes for something on its track, the horn of a train before a crossing, the bell of
    // a closed level crossing: when the player's car is near them.
    private void RailSounds()
    {
        foreach (var vehicle in railTraffic.Active)
        {
            var near = vehicle.CarPoses().Min(pose => Vector2.Distance(pose.Position, car.Position));
            if (vehicle.Warning && vehicle.Kind == TownRailKind.Tram && near < 60f && time - bellRung > 0.9f)
            {
                bellRung = time;
                PlayTone(1320, 70);
            }
            else if (vehicle.Warning && vehicle.Kind == TownRailKind.Train && near < 500f && time - hornSounded > 2.5f)
            {
                hornSounded = time;
                PlayTone(311, 700);
            }
        }

        if (time - crossingRung > 0.6f && town.RailCrossings.Any(crossing =>
            railTraffic.LightOf(crossing) == TownCrossingLight.Red && Vector2.Distance(crossing.Point, car.Position) < 90f))
        {
            crossingRung = time;
            PlayTone(1050, 50);
        }
    }

    // The player's car at the crossroads, as the traffic sees it: its turn guessed from the indicator.
    private TownContender? Contender()
    {
        if (rules.Place is not { } at)
        {
            return null;
        }

        var junction = at.Junction;
        var turn = Told < 0 ? TownTurn.Left : Told > 0 ? TownTurn.Right : TownTurn.Straight;
        var exit = junction.ExitOf(at.Arm, turn);
        exit = exit >= 0 ? exit : junction.ExitOf(at.Arm, TownTurn.Straight);
        exit = exit >= 0 ? exit : junction.Arms.Where(arm => arm != at.Arm).DefaultIfEmpty(at.Arm).First();
        return new TownContender(junction, at.Arm, exit, at.Distance < 0f, MathF.Max(0f, at.Distance))
        {
            Player = true,
            Speed = car.Speed,
            Pose = at.Junction.Round ? car.Pose : null
        };
    }

    // The head turns toward the way the driver wants to look, and back ahead when the key is let go.
    private void Turn(float wanted, float seconds) => glance += Math.Clamp(wanted - glance, -GlanceRate * seconds, GlanceRate * seconds);

    private void Toggle(bool down, int key, int side)
    {
        if (down && !keysBefore[key] && !rules.Failed)
        {
            signal = signal == side ? 0 : side;
            PlayTone(660, 30);
        }

        keysBefore[key] = down;
    }

    /// <summary>Puts the car somewhere standing, the camera with it.</summary>
    public void PlaceCar(TownPose pose)
    {
        car.Place(pose);
        rules.Placed();
        follow.Place(pose.Position);
    }

    /// <summary>
    /// A place on a lane a distance before a crossroads (by its first arm from a town street), or null: to show a
    /// place of the town.
    /// </summary>
    public static TownPose? Before(TownJunction junction, float distance)
    {
        ArgumentNullException.ThrowIfNull(junction);
        foreach (var arm in junction.Arms)
        {
            if (junction.StreetOf(arm) is { Highway: false } street && street.Other(junction) is var from && street.AllowedFrom(from))
            {
                var lane = TownMap.LaneOf(from, junction, from.ArmTo(street));
                return TownPath.Along(lane, MathF.Max(0f, TownPath.Length(lane) - distance));
            }
        }

        return null;
    }

    // Back onto the nearest lane, standing: for a car stuck among the houses.
    private void Recover()
    {
        if (town.NearestLane(car.Position, pose => traffic.CarNear(pose.Position, 7f) is null) is { } place)
        {
            car.Place(place);
            rules.Placed();
            signal = 0;
        }
    }

    protected override void DrawGame()
    {
        var field = new RectangleF(0f, HudHeight, gameContext.ScreenWidth, gameContext.ScreenHeight - HudHeight);
        if (gameContext is ISceneContext host)
        {
            // The host shows the town itself: it is told what is in it, and only the small map is drawn over it.
            if (!sceneryShown)
            {
                host.ShowScenery(Scenery);
                sceneryShown = true;
            }

            host.ShowMoment(Moment);
            follow.Place(car.Position);
            DrawMap(field);
            return;
        }

        if (View == TownCamera.Inside)
        {
            cockpit.Draw(field, Scene(), car, paint, signal, hazard: hazard, look: glance);
            follow.Place(car.Position);
            DrawMap(field);
            return;
        }

        follow.Aim(view, field, car, View, gameContext.ScreenHeight);
        view.DrawGround(town, zebra);
        if (taskIndex < tasks.Count)
        {
            view.DrawMarker(TaskPoint(), tasks[taskIndex].Bus ? 7f : tasks[taskIndex].Radius, DrivingTask.Colour, time);
        }

        view.DrawBuildings(world.Buildings, world.Trees);
        view.DrawSigns(town, time);
        view.DrawWalkers(zebra);
        view.DrawTraffic(traffic);
        view.DrawRailTraffic(railTraffic);
        view.DrawMotorwayTraffic(motorway, time);
        view.DrawVehicle(car.Pose, car.Spec.Length, car.Spec.Width, Look(), time);
        DrawMap(field);
    }

    // The town as the driver's seat view takes it: with its traffic, its walkers and the place of the task.
    private TownScene Scene() => new(town, world.Buildings, world.Trees, traffic, zebra, time)
    {
        Motorway = motorway,
        Rails = railTraffic,
        Beacons = taskIndex < tasks.Count ? [(TaskPoint(), DrivingTask.Colour)] : []
    };

    // The player's car as it looks now.
    private TownVehicleLook Look() => new(TownVehicleKind.Car, paint)
    {
        Model = body,
        Steer = car.Steer,
        Braking = car.Braking && car.Speed > 0.1f,
        Reversing = car.Reversing,
        Indicator = signal,
        Hazard = hazard
    };

    // The place of the task: the nearest bus for the bus task, else its place.
    private Vector2 TaskPoint() => tasks[taskIndex].Bus && buses.Count > 0
        ? buses.MinBy(bus => Vector2.Distance(bus.Pose.Position, car.Position))!.Pose.Position
        : tasks[taskIndex].Point;

    private void DrawMap(RectangleF field)
    {
        // On a small terminal the map would be a few blots of color.
        if (hud.Small)
        {
            return;
        }

        var size = MathF.Min(field.Width, field.Height) * 0.3f;
        var box = new RectangleF(field.Right - size - 4f, MapAtTop ? field.Top + 4f : field.Bottom - size - 4f, size, size);
        var marks = new List<(Vector2, Color)>
        {
            (town.Ring.Position, Color.White),
            (zebra.Position, TownMap.Hex(0xffcb68))
        };
        if (taskIndex < tasks.Count)
        {
            marks.Add((TaskPoint(), DrivingTask.Colour));
        }

        view.DrawMap(box, town, car.Pose, marks);
    }

    protected override void DrawHud()
    {
        var line = hud.LineHeight;
        gameContext.DrawBox(0f, 0f, gameContext.ScreenWidth, HudHeight, true, HudBand);
        // (in a crossroads of the open road its limit, not the town's)
        var limit = rules.MotorwayPlace?.Limit ?? rules.Place?.Street?.Limit ?? (rules.Place?.Junction.Highway == true ? TownMap.HighwayLimit : TownMap.TownLimit);
        var radius = line * 0.75f;
        float x;
        if (line >= 8f)
        {
            hud.LimitSign(radius + 4f, line * 0.95f, radius, (int)limit);
            x = radius * 2f + 10f;
        }
        else
        {
            // A terminal: the limit as a red number.
            var sign = $"[{(int)limit}] ";
            hud.Text(1f, 2f, sign, TownMap.Hex(0xff6b6b));
            x = 1f + hud.WidthOf(sign);
        }
        var speed = $"{(car.Speed < -0.15f ? "R " : string.Empty)}{MathF.Round(MathF.Abs(car.Speed) * 3.6f)} km/h";
        var arrow = (signal == 0 && !hazard) || time * 1.6f % 1f >= 0.5f ? string.Empty : hazard ? "  << >>" : signal < 0 ? "  <<" : "  >>";
        hud.Text(x, 2f, $"{speed}{arrow}   Penalty points: {rules.Points}/{DrivingRules.MaxPoints}   Tasks: {taskIndex}/{tasks.Count}   Score: {Score}", HudColour);
        var task = taskIndex < tasks.Count ? tasks[taskIndex].Text : "All tasks done!";
        hud.Text(x, 2f + line, time - doneShown < 3f ? $"Done! {task}" : task, time - doneShown < 3f ? DoneText : DrivingTask.Colour);
        hud.Text(x, 2f + 2f * line, Hint(), HintText);
        if (faultsShown < rules.Faults.Count && time - rules.Faults[^1].Time > 4f)
        {
            faultsShown = rules.Faults.Count;
        }

        if (faultsShown < rules.Faults.Count)
        {
            var fault = rules.Faults[^1];
            hud.Banner(BannerTop(line), $"+{fault.Points}  {fault.Text}", FaultText);
        }
        else if (time - viewShown < 2f)
        {
            hud.Banner(BannerTop(line), TownFollowCamera.Describe(View), HudColour);
        }
    }

    // Below the inner mirror in the driver's seat view, just below the status lines otherwise.
    private float BannerTop(float line) => View == TownCamera.Inside ? HudHeight + (gameContext.ScreenHeight - HudHeight) * 0.15f + line * 0.3f : HudHeight + line * 0.6f;

    private string MotorwayHint(TownMotorwayPlace at)
    {
        var road = town.Motorway;
        var extra = at.Part == TownMotorwayPart.Ring && at.Lane == TownMotorwayLane.Extra;
        var toExit = at.Part == TownMotorwayPart.Ring && at.D > 0f ? road.Ahead(at.S, road.Deceleration.From) : float.MaxValue;
        return at.Part switch
        {
            TownMotorwayPart.Entry => "Entry ramp: on the acceleration lane speed up to the traffic, then merge into a gap.",
            TownMotorwayPart.Exit => "Exit ramp: 70 km/h. The motorway ends at the link road.",
            _ when extra && at.S > road.Accelerating.From - 20f => "Acceleration lane: signal left, speed up and merge into a gap.",
            _ when extra && at.S > road.Deceleration.From => "Deceleration lane: slow down to 70 km/h for the exit ramp.",
            _ when toExit < 1000f => $"Exit in {MathF.Round(toExit / 50f) * 50f:0} m: signal right and move onto the deceleration lane.",
            _ => "Motorway: 130 km/h. Keep right, overtake on the left only."
        };
    }

    private string Hint()
    {
        var place = rules.Place;
        if (rules.BusAhead)
        {
            return "The bus is signalling. Let it pull out.";
        }

        if (rules.MotorwayPlace is { } on)
        {
            return MotorwayHint(on);
        }

        if (rules.SirenHint is { } siren)
        {
            return siren;
        }

        if (rules.RailHint is { } rail)
        {
            return rail;
        }

        if (traffic.Cars.Any(other => other.Horn > 0f && Vector2.Distance(other.Pose.Position, car.Position) < 25f))
        {
            return "A car behind is honking: you are holding up the traffic.";
        }

        if (rules.StopHint is { } stopped)
        {
            return stopped;
        }

        if (TownMap.CarPark.Contains(car.Position.X, car.Position.Y))
        {
            return parked >= 1f ? "Parked correctly!" : "Stop fully inside the car park for a second.";
        }

        if (place is null)
        {
            return "Q / E: indicators   H: hazard lights   V: view   A / D: look aside   Enter: back onto the road   Esc: menu";
        }

        if (place.Junction.Round)
        {
            return place.Distance < 0f ? "Signal right before leaving the roundabout." : "Roundabout: give way to the traffic already inside.";
        }

        var street = place.Street;
        if (street?.School == true)
        {
            return "School zebra: give way to anyone crossing your lane or stepping onto the road.";
        }

        if (street is not null && street == town.Hill && (place.Distance > 35f || !place.Junction.DeadEnd))
        {
            return "Hill road: hairpin bends, 30 km/h. Slow down before each bend and keep to your own lane.";
        }

        if (place.Junction.DeadEnd)
        {
            return "Dead end: turn round in the turning circle at its end.";
        }

        var hint = string.Empty;
        if (place.Junction == town.Star && place.Distance is >= 0f and < 60f)
        {
            hint = "Six equal roads meet: give way to everyone coming from your right.";
        }
        else if (place.Distance is >= 0f and < 48f && place.Junction.ArmCount > 2)
        {
            hint = place.Junction.Lights
                ? $"Traffic light ahead: {TownMap.LightOf(place.Junction, place.Arm, time).ToString().ToUpperInvariant()}."
                : place.Junction.ControlOf(place.Arm) switch
                {
                    TownControl.Stop => "STOP ahead: stop at the line, then give way.",
                    TownControl.Yield => "Give way at the next crossroads.",
                    TownControl.Main => "You are on the main road.",
                    _ => "Next crossroads: the rule of the right hand."
                };
            if (place.Junction.NoLeftTurn(place.Arm))
            {
                hint += " No left turn here.";
            }
        }

        return street?.OneWay != 0 && street is not null ? "One-way street. " + hint : hint;
    }
}

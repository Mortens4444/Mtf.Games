using Mtf.Games.General;
using Mtf.Games.General.Arcade;
using Mtf.Games.Interfaces;
using Mtf.Games.Town;
using System.Drawing;
using System.Diagnostics;
using System.Globalization;
using System.Numerics;

namespace Mtf.Games.Rescue;

/// <summary>
/// The rescue game of the browser version, seen from above: a shift of five minutes in the town of the driving game
/// with a fire engine, a police car and an ambulance (<see cref="RescueShift"/>). Fires, accidents and thieves come one
/// after the other; the player drives one unit, the machine the others. Arrows: drive (down pressed again at a
/// standstill: reverse), Space: work (hold it for the water cannon or the ladder), T: the fire engine's tool (water
/// cannon or ladder), V: the view (<see cref="TownCamera"/>: from above or from the driver's seat), Enter: the next
/// unit, 1, 2, 3: the fire engine, the police car, the ambulance, Esc: menu.
/// </summary>
/// <param name="context">The host.</param>
/// <param name="seed">The town's number; a random town without it.</param>
/// <param name="layout">How the town is laid out; the Town setting without it.</param>
public sealed class RescueGameEngine(IGameContext? context, int? seed = null, TownLayout? layout = null) : ArcadeGameEngineBase(context, null)
{
    private const float Step = 1f / 60f;
    private const int StepsPerMoment = 2;

    // The numbers of the wrecked cars among the vehicles of a moment: this and the number of their alarm.
    private const int WreckIds = 10;

    private static readonly Color HudBand = Color.FromArgb(22, 28, 36);
    private static readonly Color HudColour = TownMap.Hex(0xeef2f5);
    private static readonly Color GuideColour = TownMap.Hex(0xa9d4ff);
    private static readonly Color FireColour = TownMap.Hex(0xff6a2a);
    private static readonly Color AccidentColour = TownMap.Hex(0xffffff);
    private static readonly Color ThiefColour = TownMap.Hex(0x4aa3ff);
    private static readonly Color WaterColour = Color.FromArgb(200, 120, 190, 255);
    private static readonly Color[] UnitPaints = [TownMap.Hex(0xc62828), TownMap.Hex(0x1f4e9c), TownMap.Hex(0xf4f4f0)];
    private static readonly string[] UnitNames = ["fire engine", "police car", "ambulance"];
    private static readonly string[] StationNames = ["Fire station", "Police station", "Hospital"];
    private static readonly string[] AlarmNames = ["a fire", "an accident", "a thief"];

    // Field initializers run before the base constructor, which sets the first game up.
    private readonly int seed = seed ?? 0;
    private readonly TownLayout? layout = layout;
    private readonly TownHud hud = new(context!);
    private readonly TownView view = new(context!);
    private readonly TownCockpitView cockpit = new(context!);
    private readonly bool[] keysBefore = new bool[5];
    private readonly Stopwatch clock = Stopwatch.StartNew();
    private double lastMoment;

    // Assigned by SetupLevel, which the base constructor invokes.
    private RescueShift shift = null!;
    private TownFollowCamera follow = new();
    private TownCamera viewMode = TownFollowCamera.Load(context, ViewSetting, chosenView);
    private string news = string.Empty;
    private float newsTime = -10f;
    private float sirenTone;
    private TownScenery? scenery;
    private bool sceneryShown;

    // The view chosen last: a new game starts with it, and the host keeps it for the next run under this name.
    private const string ViewSetting = "Rescue.View";

    private static readonly MenuSetting ViewChoice = new("View", ViewSetting,
        [new("North up", nameof(TownCamera.NorthUp)), new("Heading up", nameof(TownCamera.HeadingUp)), new("Overview", nameof(TownCamera.Overview)), new("Driver's seat", nameof(TownCamera.Inside))]);

    private static readonly MenuSetting TownChoice = new("Town", "Rescue.Town", [new("Varied", nameof(TownLayout.Varied)), new("Classic grid", nameof(TownLayout.Grid))]);

    private static readonly MenuSetting TrafficChoice = new("Traffic", "Rescue.Traffic", [new("Light", "6"), new("Normal", "14"), new("Heavy", "24")], 1);

    private static readonly MenuSetting AutoChoice = new("Other units", "Rescue.Auto", [new("Driven by the machine", "on"), new("Standing", "off")]);

    private static readonly MenuSetting SoundChoice = new("Engine and sirens", "Rescue.Sound", [new("On", "on"), new("Off", "off")]);

    private bool vehicleSound = true;

    /// <summary>The settings of the menu's Settings page: the town, the view, the traffic, the other units, the sounds.</summary>
    public static IReadOnlyList<MenuSetting> Settings => [TownChoice, ViewChoice, TrafficChoice, AutoChoice, SoundChoice];
    private static TownCamera chosenView;

    public RescueShift Shift => shift;

    /// <summary>
    /// What stands still in the town of this game, for a host that shows the town itself (laid out when first asked
    /// for): the stations are among its places by their names.
    /// </summary>
    public TownScenery Scenery => scenery ??= TownScenery.Of(shift.City.Town, shift.City.Buildings, shift.City.Trees, null,
        building => shift.City.Stations.Values.FirstOrDefault(station => station.Building == building) is { } found ? StationNames[(int)found.Kind] : null);

    /// <summary>
    /// What moves in the town now: the units (the one the player drives among them) and the traffic, the fires, the
    /// people, the ladder and the water, a beacon over every alarm.
    /// </summary>
    public TownMoment Moment
    {
        get
        {
            var me = shift.Player;
            return TownMoment.Of(Scenery, Scene(), me.Vehicle, LookOf(shift.Active), View, shift.Active);
        }
    }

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

    public override string ResultLine => $"Score: {Score}   Alarms done: {shift.Saved}   People saved: {shift.Rescued}";

    // Space is the work button.
    protected override bool CenterButtonPauses => false;

    protected override int HudHeight => (int)MathF.Ceiling(hud.LineHeight * 3.3f) + 1;

    protected override void SetupLevel()
    {
        var number = seed > 0 ? seed : 1 + (int)((uint)Environment.TickCount % 9999);
        var store = gameContext as IGameSettings;
        var plan = layout ?? (Enum.TryParse<TownLayout>(TownChoice.ValueIn(store), out var chosen) ? chosen : TownLayout.Varied);
        shift = new RescueShift(number, int.Parse(TrafficChoice.ValueIn(store), CultureInfo.InvariantCulture), plan) { Auto = AutoChoice.ValueIn(store) != "off" };
        vehicleSound = SoundChoice.ValueIn(store) != "off";
        follow = new TownFollowCamera();
        follow.Place(shift.Player.Vehicle.Position);
        scenery = null;
        sceneryShown = false;
        news = "The shift begins: wait for the alarms.";
        newsTime = 0f;
    }

    protected override void UpdateGame()
    {
        var pick = 0;
        var tool = false;
        if (gameContext.GetButtonStates() is IKeyButtonStates keys)
        {
            for (var k = 0; k < 5; k++)
            {
                var down = keys.IsKeyPressed(k < 3 ? (char)('1' + k) : k == 3 ? 'T' : 'V');
                if (down && !keysBefore[k])
                {
                    if (k < 3)
                    {
                        pick = k + 1;
                    }
                    else if (k == 3)
                    {
                        tool = true;
                    }
                    else
                    {
                        View = TownFollowCamera.Next(View);
                        TownFollowCamera.Save(gameContext, ViewSetting, View);
                        Say(TownFollowCamera.Describe(View));
                        PlayTone(520, 30);
                    }
                }

                keysBefore[k] = down;
            }
        }

        var swap = Buttons.WasPressed(ArcadeButton.Secondary);
        var hands = new RescueHands(Buttons.HorizontalAxis, Buttons.IsHeld(ArcadeButton.Up) ? 1f : 0f,
            Buttons.IsHeld(ArcadeButton.Down) ? 1f : 0f, Buttons.IsHeld(ArcadeButton.Center), Buttons.WasPressed(ArcadeButton.Down));
        var steps = StepsNow();
        for (var k = 0; k < steps && inGame; k++)
        {
            shift.Step(Step, k == 0 ? hands : hands with { Reverse = false }, k == 0 ? pick : 0, k == 0 && swap, k == 0 && tool);
            Listen();
        }

        if (inGame && vehicleSound && gameContext is IVehicleSoundContext sound)
        {
            Sound(sound, hands);
        }
    }

    // The engine of the unit driven, and the siren of every unit on its way to an alarm: its own loud, the others
    // fainter with their distance; a unit standing at its alarm switches its siren off.
    private void Sound(IVehicleSoundContext sound, RescueHands hands)
    {
        var me = shift.Player.Vehicle;
        var (revolutions, load) = me.Engine(me.Reversing ? hands.Brake : hands.Throttle);
        sound.SetEngine(revolutions, load);
        Span<float> loudest = stackalloc float[3];
        for (var i = 0; i < shift.Units.Count; i++)
        {
            var unit = shift.Units[i];
            if (!shift.Busy(unit) || MathF.Abs(unit.Vehicle.Speed) < 1f)
            {
                continue;
            }

            var volume = i == shift.Active ? 1f : 0.7f * MathF.Max(0f, 1f - Vector2.Distance(unit.Vehicle.Position, me.Position) / 150f);
            var kind = (int)SirenOf(unit.Kind);
            loudest[kind] = MathF.Max(loudest[kind], volume);
        }

        for (var k = 0; k < loudest.Length; k++)
        {
            if (loudest[k] > 0f)
            {
                sound.SetSiren((SirenKind)k, loudest[k]);
            }
        }
    }

    private static SirenKind SirenOf(RescueKind kind) => kind switch
    {
        RescueKind.Fire => SirenKind.Fire,
        RescueKind.Police => SirenKind.Police,
        _ => SirenKind.Ambulance
    };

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

    private void Listen()
    {
        foreach (var happened in shift.Events)
        {
            switch (happened)
            {
                case "FIRE":
                case "ACCIDENT":
                case "THIEF":
                    var kind = Enum.Parse<RescueCallKind>(happened, true);
                    Say($"Alarm: {AlarmNames[(int)kind]}! The {UnitNames[(int)RescueCall.UnitOf(kind)]} is called.");
                    PlayTone(900, 160);
                    break;
                case "done":
                    Say("Well done!");
                    PlayTone(784, 120);
                    break;
                case "missed":
                    Say($"Too late: -{RescueShift.MissedPoints} points.");
                    PlayTone(200, 250);
                    break;
                case "load":
                    PlayTone(500, 80);
                    break;
                case "swap":
                    PlayTone(620, 40);
                    break;
                case "bump":
                    PlayTone(140, 60);
                    break;
                case "tool":
                    Say(shift.Player.Tool == RescueTool.Ladder ? "Tool: the ladder." : "Tool: the water cannon.");
                    PlayTone(700, 40);
                    break;
                case "ladder":
                    PlayTone(560, 60);
                    break;
                case "rescued":
                    Say($"A person is down the ladder: +{RescueShift.PersonPoints} points.");
                    PlayTone(988, 100);
                    break;
                case "end":
                    EndShift();
                    break;
            }
        }

        sirenTone -= Step;
        var me = shift.Player;
        // A host without vehicle sounds gets the siren in short tones.
        if (gameContext is not IVehicleSoundContext && sirenTone <= 0f && shift.Busy(me) && MathF.Abs(me.Vehicle.Speed) > 5f)
        {
            PlayTone(shift.Time % 0.9f < 0.45f ? 950 : 650, 90);
            sirenTone = 0.45f;
        }
    }

    private void EndShift()
    {
        AddScore(Math.Max(0, shift.Score));
        if (shift.Score > 0)
        {
            Won();
        }
        else
        {
            Lost();
        }
    }

    private void Say(string words)
    {
        news = words;
        newsTime = shift.Time;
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
            follow.Place(shift.Player.Vehicle.Position);
            DrawMap(field);
            return;
        }

        if (View == TownCamera.Inside)
        {
            var me = shift.Player;
            cockpit.Draw(field, Scene(), me.Vehicle, UnitPaints[shift.Active], 0, shift.Busy(me));
            follow.Place(me.Vehicle.Position);
            DrawMap(field);
            return;
        }

        var time = shift.Time;
        follow.Aim(view, field, shift.Player.Vehicle, View, gameContext.ScreenHeight, 78f);
        view.DrawGround(shift.City.Town, null);
        foreach (var call in shift.Calls.Where(c => c.Open))
        {
            view.DrawMarker(Goal(call), call.Kind == RescueCallKind.Fire ? 14f : 8f, ColourOf(call.Kind), time);
        }

        var burning = shift.Calls.Where(c => c.Open && c.Kind == RescueCallKind.Fire).ToDictionary(c => c.Building!, c => c);
        view.DrawBuildings(shift.City.Buildings, shift.City.Trees, building => burning.ContainsKey(building) ? FireColour : null);
        DrawStations();
        view.DrawSigns(shift.City.Town, shift.Traffic.Time);
        foreach (var call in shift.Calls)
        {
            DrawCall(call, burning, time);
        }

        DrawWindows(time);

        view.DrawTraffic(shift.Traffic);
        for (var i = 0; i < shift.Units.Count; i++)
        {
            var unit = shift.Units[i];
            var vehicle = unit.Vehicle;
            if (unit.Spraying && shift.Calls.FirstOrDefault(c => c.Open && c.Kind == RescueCallKind.Fire) is { Building: { } house })
            {
                var target = new Vector2(house.X, house.Z);
                var nozzle = vehicle.Position + vehicle.Heading * (vehicle.Spec.Length * 0.3f);
                var toward = nozzle + Vector2.Normalize(target - nozzle) * MathF.Min(Vector2.Distance(target, nozzle), RescueShift.Hose);
                view.WorldLine(nozzle, toward, WaterColour, 0.6f + 0.2f * MathF.Sin(time * 30f));
            }

            view.DrawVehicle(vehicle.Pose, vehicle.Spec.Length, vehicle.Spec.Width, LookOf(i), time);
            DrawLadder(unit, i == shift.Active);
        }

        DrawMap(field);
    }

    // A unit as it looks now: its wheels and lamps, its blue lights on its way to an alarm, a ring round the one the
    // player drives.
    private TownVehicleLook LookOf(int number)
    {
        var unit = shift.Units[number];
        var vehicle = unit.Vehicle;
        return new TownVehicleLook((TownVehicleKind)(number + 1), UnitPaints[number])
        {
            Steer = vehicle.Steer,
            Braking = vehicle.Braking && vehicle.Speed > 0.1f,
            Reversing = vehicle.Reversing,
            Siren = shift.Busy(unit),
            Ring = number == shift.Active ? Color.Gold : null
        };
    }

    // The town from the driver's seat of the unit the player drives: the other units with their blue lights, the
    // burning houses with their flames and smoke, the people at the windows, the raised ladders and the water jets,
    // the wrecks and the injured, the thieves; a beacon over every alarm.
    private TownScene Scene()
    {
        var vehicles = new List<TownSceneVehicle>();
        var figures = new List<TownFigure>();
        var ladders = new List<(Vector2, float, Vector2, float)>();
        var jets = new List<(Vector2, Vector2, float)>();
        for (var i = 0; i < shift.Units.Count; i++)
        {
            var unit = shift.Units[i];
            var vehicle = unit.Vehicle;
            if (i != shift.Active)
            {
                vehicles.Add(new TownSceneVehicle(vehicle.Pose, vehicle.Spec, (TownVehicleKind)(i + 1), UnitPaints[i], shift.Busy(unit), vehicle.Braking && vehicle.Speed > 0.1f) { Id = i });
            }

            if (unit.Ladder > 0f && unit.LadderTarget is { } person)
            {
                const float deck = 3f;
                var top = Vector2.Lerp(unit.LadderBase, person.Window, unit.Ladder);
                var height = deck + (person.Height - deck) * unit.Ladder;
                ladders.Add((unit.LadderBase, deck, top, height));
                if (unit.Ladder >= 1f && !person.Rescued)
                {
                    var down = unit.Climb / RescueShift.ClimbSeconds;
                    figures.Add(new TownFigure(Vector2.Lerp(person.Window, unit.LadderBase, down), person.Height - 1.3f + (deck - person.Height) * down, TownMap.Hex(0xffd23f)));
                }
            }

            if (unit.Spraying && shift.Calls.FirstOrDefault(c => c.Open && c.Kind == RescueCallKind.Fire) is { Building: { } house })
            {
                var nozzle = vehicle.Position + vehicle.Heading * (vehicle.Spec.Length * 0.3f);
                var target = new Vector2(house.X, house.Z);
                jets.Add((nozzle, nozzle + Vector2.Normalize(target - nozzle) * MathF.Min(Vector2.Distance(target, nozzle), RescueShift.Hose), 3f));
            }
        }

        var engine = shift.Units[(int)RescueKind.Fire];
        for (var number = 0; number < shift.Calls.Count; number++)
        {
            var call = shift.Calls[number];
            if (!call.Open)
            {
                continue;
            }

            switch (call.Kind)
            {
                case RescueCallKind.Fire:
                    figures.AddRange(call.Waiting.Where(person => !(engine.LadderTarget == person && engine.Ladder >= 1f))
                        .Select(person => new TownFigure(person.Window, person.Height - 1.3f, TownMap.Hex(0xffd23f), Waving: true)));
                    break;
                case RescueCallKind.Accident when call.Stage != RescueStage.Aboard:
                    vehicles.Add(new TownSceneVehicle(new TownPose(call.Position + new Vector2(-1.5f, 0f), Vector2.Normalize(new Vector2(1f, 0.6f))),
                        TownVehicleSpec.Car, TownVehicleKind.Car, TownMap.Hex(0x7a7a7a)) { Id = WreckIds + number });
                    figures.Add(new TownFigure(call.Position + new Vector2(2.2f, 1.5f), 0f, TownMap.Hex(0x2a4d8f), Lying: true));
                    break;
                case RescueCallKind.Thief:
                    figures.Add(new TownFigure(call.Position, MathF.Abs(MathF.Sin(shift.Time * 14f)) * 0.12f, TownMap.Hex(0x3a3a3a)) { Walking = true, Heading = call.Heading });
                    break;
            }
        }

        return new TownScene(shift.City.Town, shift.City.Buildings, shift.City.Trees, shift.Traffic, null, shift.Traffic.Time)
        {
            Beacons = [.. shift.Calls.Where(c => c.Open).Select(c => (Goal(c), ColourOf(c.Kind)))],
            Vehicles = vehicles,
            Fires = [.. shift.Calls.Where(c => c.Open && c.Kind == RescueCallKind.Fire).Select(c => (c.Building!, c.Flame))],
            Figures = figures,
            Ladders = ladders,
            Jets = jets
        };
    }

    // The people waiting at the windows of the burning houses: green ringed when the ladder reaches them from here.
    private void DrawWindows(float time)
    {
        var engine = shift.Units[(int)RescueKind.Fire];
        foreach (var call in shift.Calls.Where(c => c.Open && c.Kind == RescueCallKind.Fire))
        {
            foreach (var person in call.Waiting)
            {
                // The one on the raised ladder is drawn climbing down it.
                if (engine.LadderTarget == person && engine.Ladder >= 1f)
                {
                    continue;
                }

                var window = person.Window;
                var along = person.Wall * 0.9f;
                var outward = TownMap.RightOf(person.Wall) * 0.5f;
                view.Polygon([window - outward - along, window + outward - along, window + outward + along, window - outward + along], TownMap.Hex(0x2b3b4a));
                if (engine.Tool == RescueTool.Ladder && engine == shift.Player)
                {
                    view.Circle(window, 1.5f, RescueShift.Reaches(engine, person) ? Color.FromArgb(150, 80, 220, 90) : Color.FromArgb(110, 230, 60, 60));
                }

                var wave = time * 3f % 1f < 0.5f ? 0.35f : -0.35f;
                view.Circle(window + person.Wall * wave, 0.4f, TownMap.Hex(0xffe0b0));
                view.Circle(window, 0.6f, TownMap.Hex(0xffd23f));
                view.Label(window - new Vector2(0f, 2f), "HELP!", Color.White);
            }
        }
    }

    // The turntable ladder, raised toward its window, and the person climbing down it; for the engine the player
    // drives with the ladder chosen, its reach on the ground.
    private void DrawLadder(RescueUnit unit, bool driven)
    {
        if (unit.Kind != RescueKind.Fire)
        {
            return;
        }

        var foot = unit.LadderBase;
        if (driven && unit.Tool == RescueTool.Ladder && unit.Ladder <= 0f)
        {
            view.Circle(foot, RescueShift.LadderReach, Color.FromArgb(22, 255, 255, 255));
        }

        if (unit.Ladder <= 0f || unit.LadderTarget is not { } person)
        {
            return;
        }

        var top = Vector2.Lerp(foot, person.Window, unit.Ladder);
        var along = top - foot;
        if (along.LengthSquared() < 0.01f)
        {
            return;
        }

        var side = TownMap.RightOf(Vector2.Normalize(along)) * 0.45f;
        var rail = TownMap.Hex(0xd9d9d9);
        view.Circle(foot, 1.1f, TownMap.Hex(0x555555));
        view.WorldLine(foot - side, top - side, rail, 0.18f);
        view.WorldLine(foot + side, top + side, rail, 0.18f);
        var length = along.Length();
        for (var d = 0.6f; d < length; d += 0.9f)
        {
            var rung = foot + along * (d / length);
            view.WorldLine(rung - side, rung + side, rail, 0.12f);
        }

        if (unit.Ladder >= 1f && !person.Rescued)
        {
            var climber = Vector2.Lerp(person.Window, foot, unit.Climb / RescueShift.ClimbSeconds);
            view.Circle(climber, 0.6f, TownMap.Hex(0xffd23f));
            view.Circle(climber, 0.35f, TownMap.Hex(0xffe0b0));
        }
    }

    // Where the unit of an alarm has to go now.
    private Vector2 Goal(RescueCall call) => call.Kind == RescueCallKind.Accident && call.Stage == RescueStage.Aboard
        ? shift.City.Stations[RescueKind.Ambulance].Bay.Position
        : call.Position;

    private static Color ColourOf(RescueCallKind kind) => kind switch
    {
        RescueCallKind.Fire => FireColour,
        RescueCallKind.Accident => AccidentColour,
        _ => ThiefColour
    };

    private void DrawStations()
    {
        foreach (var station in shift.City.Stations.Values)
        {
            var building = station.Building;
            var middle = new Vector2(building.X, building.Z);
            switch (station.Kind)
            {
                case RescueKind.Ambulance:
                    // The red cross on the roof, turned as the building stands.
                    view.Polygon([building.At(-1.2f, -4f), building.At(1.2f, -4f), building.At(1.2f, 4f), building.At(-1.2f, 4f)], TownMap.Hex(0xd32f2f));
                    view.Polygon([building.At(-4f, -1.2f), building.At(4f, -1.2f), building.At(4f, 1.2f), building.At(-4f, 1.2f)], TownMap.Hex(0xd32f2f));
                    view.Label(middle + new Vector2(0f, building.Depth / 2f - 2f), "HOSPITAL", Color.Black);
                    break;
                case RescueKind.Fire:
                    view.Label(middle, "FIRE 105", Color.White);
                    break;
                default:
                    view.Label(middle, "POLICE 107", Color.White);
                    break;
            }

            view.DrawMarker(station.Bay.Position, 3f, UnitPaints[(int)station.Kind], 0f);
        }
    }

    private void DrawCall(RescueCall call, Dictionary<TownBuilding, RescueCall> burning, float time)
    {
        switch (call.Kind)
        {
            case RescueCallKind.Fire when call.Building is { } house && burning.ContainsKey(house):
                var flames = 3 + (int)(call.Flame / 20f);
                for (var k = 0; k < flames; k++)
                {
                    var angle = k * 2.4f + time * 0.7f;
                    var spot = new Vector2(house.X, house.Z) + new Vector2(MathF.Cos(angle) * house.Width * 0.3f, MathF.Sin(angle) * house.Depth * 0.3f);
                    var size = (1.2f + 0.8f * MathF.Sin(time * 9f + k)) * (0.5f + call.Flame / 200f);
                    view.Circle(spot, size * 1.6f, Color.FromArgb(180, 255, 90, 20));
                    view.Circle(spot, size, Color.FromArgb(230, 255, 210, 60));
                }

                view.Circle(new Vector2(house.X, house.Z) + new Vector2(3f, -3f) * (time % 2f), 3f + time % 2f, Color.FromArgb(60, 60, 60, 60));
                break;
            case RescueCallKind.Accident when call.Stage != RescueStage.Aboard:
                view.DrawVehicle(new TownPose(call.Position + new Vector2(-1.5f, 0f), Vector2.Normalize(new Vector2(1f, 0.6f))), 4.4f, 1.8f,
                    new TownVehicleLook(TownVehicleKind.Car, TownMap.Hex(0x7a7a7a)));
                view.Circle(call.Position + new Vector2(2.2f, 1.5f), 0.55f, TownMap.Hex(0x2a4d8f));
                view.Circle(call.Position + new Vector2(2.2f, 1.5f), 0.32f, TownMap.Hex(0xe8c39e));
                if (call.Open && time * 2f % 1f < 0.5f)
                {
                    view.Circle(call.Position + new Vector2(2.2f, 1.5f), 1.1f, Color.FromArgb(120, 255, 40, 40));
                }

                break;
            case RescueCallKind.Thief when call.Open:
                var right = TownMap.RightOf(call.Heading);
                var stride = MathF.Sin(time * 14f) * 0.4f;
                view.Circle(call.Position + right * stride, 0.35f, TownMap.Hex(0x222222));
                view.Circle(call.Position - right * stride, 0.35f, TownMap.Hex(0x222222));
                view.Circle(call.Position, 0.6f, TownMap.Hex(0x3a3a3a));
                view.Circle(call.Position + call.Heading * 0.2f, 0.36f, TownMap.Hex(0xe8c39e));
                break;
        }
    }

    private void DrawMap(RectangleF field)
    {
        // On a small terminal the map would be a few blots of color.
        if (hud.Small)
        {
            return;
        }

        var size = MathF.Min(field.Width, field.Height) * 0.3f;
        var box = new RectangleF(field.Right - size - 4f, MapAtTop ? field.Top + 4f : field.Bottom - size - 4f, size, size);
        var marks = new List<(Vector2, Color)>();
        marks.AddRange(shift.City.Stations.Values.Select(station => (station.Bay.Position, Color.FromArgb(140, UnitPaints[(int)station.Kind]))));
        marks.AddRange(shift.Calls.Where(c => c.Open).Select(c => (Goal(c), ColourOf(c.Kind))));
        marks.AddRange(shift.Units.Where((_, i) => i != shift.Active).Select(unit => (unit.Vehicle.Position, UnitPaints[(int)unit.Kind])));
        view.DrawMap(box, shift.City.Town, shift.Player.Vehicle.Pose, marks);
    }

    protected override void DrawHud()
    {
        var line = hud.LineHeight;
        gameContext.DrawBox(0f, 0f, gameContext.ScreenWidth, HudHeight, true, HudBand);
        var left = MathF.Max(0f, RescueShift.ShiftSeconds - shift.Time);
        var me = shift.Player;
        var speed = MathF.Round(MathF.Abs(me.Vehicle.Speed) * 3.6f);
        var tool = me.Kind == RescueKind.Fire ? me.Tool == RescueTool.Ladder ? " (ladder)" : " (water cannon)" : string.Empty;
        hud.Text(4f, 2f, $"{shift.Player.Spec.Name}{tool} {speed} km/h  {Clock(left)}  Score {shift.Score}  Done {shift.Saved}  Missed {shift.Missed}  Saved {shift.Rescued}", HudColour);
        var x = 4f;
        foreach (var call in shift.Calls)
        {
            var text = call.Open
                ? $"{call.Kind.ToString().ToUpperInvariant()} {Clock(call.Left)}{(call.Stage == RescueStage.Aboard ? " (aboard)" : string.Empty)}   "
                : $"{call.Kind.ToString().ToUpperInvariant()} {(call.End == RescueEnd.Done ? "done" : "missed")}   ";
            hud.Text(x, 2f + line, text, call.Open ? ColourOf(call.Kind) : HudColour);
            x += hud.WidthOf(text);
        }

        if (shift.Calls.Count == 0)
        {
            hud.Text(x, 2f + line, "No alarm now.", HudColour);
        }

        hud.Text(4f, 2f + 2f * line, Guide(me), GuideColour);
        if (shift.Time - newsTime < 4f)
        {
            hud.Banner(View == TownCamera.Inside ? HudHeight + (gameContext.ScreenHeight - HudHeight) * 0.15f + line * 0.3f : HudHeight + line * 0.6f, news, HudColour);
        }
    }

    private string Guide(RescueUnit unit)
    {
        var call = shift.Calls.FirstOrDefault(c => c.Open && c.Unit == unit.Kind);
        return call switch
        {
            null => "No alarm for this unit: Enter or 1, 2, 3 takes another one.",
            { Kind: RescueCallKind.Fire } => FireGuide(unit, call),
            { Kind: RescueCallKind.Accident, Stage: RescueStage.Waiting } => "Accident: stop by the injured and press Space.",
            { Kind: RescueCallKind.Accident, Stage: RescueStage.Loading } => "Loading the injured: wait.",
            { Kind: RescueCallKind.Accident } => "To the hospital: stop in its bay.",
            _ => "Thief: drive into them before they get away."
        };
    }

    private static string FireGuide(RescueUnit unit, RescueCall call)
    {
        var waiting = call.Waiting.Count();
        if (unit.Tool == RescueTool.Water)
        {
            return waiting > 0
                ? $"Fire: {waiting} at the windows! T: the ladder. Or hold Space by the house: the water cannon."
                : "Fire: stop beside the burning house and hold Space.";
        }

        if (waiting == 0)
        {
            return unit.Ladder > 0f ? "Everyone is out: the ladder comes down." : "Everyone is out: T for the water cannon, then hold Space.";
        }

        if (unit.Ladder >= 1f)
        {
            return "Keep holding Space: the person climbs down the ladder.";
        }

        return call.Waiting.Any(person => RescueShift.Reaches(unit, person))
            ? "Stand still and hold Space: the ladder rises to the window."
            : "Ladder: stop in the street under a green window (T: water cannon).";
    }

    private static string Clock(float seconds) =>
        $"{(int)(seconds / 60f)}:{((int)(seconds % 60f)).ToString("00", CultureInfo.InvariantCulture)}";
}

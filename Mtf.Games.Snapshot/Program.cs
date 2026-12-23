using Mtf.Games.AlienAttack;
using Mtf.Games.Airwolf;
using Mtf.Games.Arkanoid;
using Mtf.Games.BuildingSite;
using Mtf.Games.Circles;
using Mtf.Games.Driving;
using Mtf.Games.F1;
using Mtf.Games.General;
using Mtf.Games.Interfaces;
using Mtf.Games.Pong;
using Mtf.Games.Rescue;
using Mtf.Games.Snake;
using Mtf.Games.Snapshot;
using Mtf.Games.Tetromino;
using Mtf.Games.Town;
using System.Globalization;
using System.Numerics;

// A picture of a game without its window: the game runs some moments with the buttons given, and its last frame is
// saved as a PNG, as the WinForms window paints it, as a terminal of true colors shows it, or (the town games) as a
// host that shows the town itself is told it.
const string Usage = """
    Mtf.Games.Snapshot <game> [options]
      game          driving, rescue, buildingsite, f1, airwolf, arkanoid, alienattack, pong, snake, tetromino, circles
      --host        winforms (default), console, or scene: the town of driving and rescue painted from above
                    from what the game tells a host that shows the town itself
      --size        WxH: pixels of the window (default 1200x900), or character cells of the terminal (default 120x30)
      --seed        the number of the town or the plot (driving, rescue, buildingsite)
      --view        northup, headingup, overview or inside (driving, rescue)
      --town        varied (default) or grid: the layout of the town (driving, rescue)
      --focus       ring, star, deadend, lights, zebra or hill: the driving game's car starts before it;
                    link: on the link road before the motorway's ramps; motorway: on its acceleration lane;
                    tram, railway: before the first crossing of the tram line or the railway
      --moments     the game moments to run; the picture is the last one (default 60)
      --hold        keys held in every moment, separated by commas:
                    up, down, left, right, space, enter, escape, or a letter or a digit
      --press       keys held in the first moment only
      --background  the empty screen of the terminal: black (default), white, a color name or #rrggbb (console only)
      --out         the PNG file (default <game>-<host>.png in the current folder)
      --record      a JSON file of the scenery and every moment of the run (scene only): what a web page of a host
                    that shows the town itself is sent
    """;

if (args.Length == 0 || args[0] is "-h" or "--help" or "/?")
{
    Console.WriteLine(Usage);
    return 0;
}

try
{
    return Run(args);
}
catch (Exception ex) when (ex is ArgumentException or FormatException or IndexOutOfRangeException or OverflowException)
{
    Console.Error.WriteLine(ex.Message);
    Console.Error.WriteLine(Usage);
    return 2;
}

int Run(string[] args)
{
var game = args[0].ToLowerInvariant();
var options = new Dictionary<string, string>();
for (var i = 1; i < args.Length; i += 2)
{
    if (!args[i].StartsWith("--", StringComparison.Ordinal) || i + 1 >= args.Length)
    {
        throw new ArgumentException($"Every option is a name and a value: {args[i]}");
    }

    options[args[i][2..].ToLowerInvariant()] = args[i + 1];
}

var known = new HashSet<string> { "host", "size", "seed", "view", "moments", "hold", "press", "out", "background", "town", "focus", "record" };
if (options.Keys.FirstOrDefault(name => !known.Contains(name)) is { } unknown)
{
    throw new ArgumentException($"Unknown option: --{unknown}");
}

string Option(string name, string fallback) => options.TryGetValue(name, out var value) ? value : fallback;
static HashSet<string> Keys(string list) => [.. list.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(key => key.ToLowerInvariant())];

var host = Option("host", "winforms").ToLowerInvariant();
if (host is not ("winforms" or "console" or "scene"))
{
    throw new ArgumentException($"Unknown host: {host}");
}

if (host == "scene" && args[0].ToLowerInvariant() is not ("driving" or "rescue"))
{
    throw new ArgumentException("Only driving and rescue tell their town to a scene host.");
}

var record = options.TryGetValue("record", out var recordPath) ? Path.GetFullPath(recordPath) : null;
if (record is not null && host != "scene")
{
    throw new ArgumentException("--record needs the scene host.");
}

var size = Option("size", host == "console" ? "120x30" : "1200x900").Split('x');
var width = int.Parse(size[0], CultureInfo.InvariantCulture);
var height = int.Parse(size[1], CultureInfo.InvariantCulture);
int? seed = options.TryGetValue("seed", out var number) ? int.Parse(number, CultureInfo.InvariantCulture) : null;
var moments = int.Parse(Option("moments", "60"), CultureInfo.InvariantCulture);
var held = Keys(Option("hold", string.Empty));
var pressed = Keys(Option("press", string.Empty));
string[] buttonNames = ["up", "down", "left", "right", "space", "enter", "escape"];
if (held.Concat(pressed).FirstOrDefault(key => !buttonNames.Contains(key) && !(key.Length == 1 && char.IsAsciiLetterOrDigit(key[0]))) is { } wrong)
{
    throw new ArgumentException($"Unknown key: {wrong}");
}
var output = Path.GetFullPath(Option("out", $"{game}-{host}.png"));
TownCamera? view = options.TryGetValue("view", out var named) ? Enum.Parse<TownCamera>(named, true) : null;
TownLayout? layout = options.TryGetValue("town", out var plan) ? Enum.Parse<TownLayout>(plan, true) : null;
var focus = Option("focus", string.Empty).ToLowerInvariant();
if (focus is not ("" or "ring" or "star" or "deadend" or "lights" or "zebra" or "hill" or "link" or "motorway" or "tram" or "railway"))
{
    throw new ArgumentException($"Unknown focus: {focus}");
}
var background = Option("background", "black") is var colour && colour.StartsWith('#') ? ColorTranslator.FromHtml(colour) : Color.FromName(colour);
if (!background.IsKnownColor && background.A == 0)
{
    throw new ArgumentException($"Unknown background: {colour}");
}

GameEngineBase Create(IGameContext context)
{
    GameEngineBase engine = game switch
    {
        "driving" => new DrivingGameEngine(context, seed, layout: layout ?? TownLayout.Varied),
        "rescue" => new RescueGameEngine(context, seed, layout ?? TownLayout.Varied),
        "buildingsite" => new BuildingSiteGameEngine(context, seed),
        "f1" => new F1GameEngine(context, F1CameraMode.Chase),
        "airwolf" => new AirwolfGameEngine(context),
        "arkanoid" => new ArkanoidGameEngine(context),
        "alienattack" => new AlienAttackGameEngine(context),
        "pong" => new PongGameEngine(context),
        "snake" => new SnakeGameEngine(context),
        "tetromino" => new TetromonoGameEngine(context),
        "circles" => new CirclesGameEngine(context),
        _ => throw new ArgumentException($"Unknown game: {game}")
    };
    switch (engine)
    {
        case DrivingGameEngine driving:
            driving.RealTime = false;
            driving.View = view ?? TownCamera.NorthUp;
            var town = driving.Town;
            var place = focus switch
            {
                "ring" => town.Ring,
                "star" => town.Star,
                "deadend" => town.DeadEnds.FirstOrDefault(),
                "lights" => town.Lit,
                "zebra" => town.School.To,
                _ => null
            };
            if (focus == "hill" && town.Hill is { } hill)
            {
                // On the hill road, a little before its first hairpin bend.
                driving.PlaceCar(TownPath.Along(TownMap.LaneOf(hill.From, hill.To, hill.Arm), 60f));
            }
            else if (focus == "link")
            {
                // On the link road, 60 m before the ramps of the motorway.
                driving.PlaceCar(new TownPose(town.LinkEnd.Position + new Vector2(-60f, TownMap.Lane), Vector2.UnitX));
            }
            else if (focus is "tram" or "railway")
            {
                // On the street, before the first crossing of the tram line or the railway, in the lane toward it.
                var crossing = town.RailCrossings.First(rail => rail.Line.Kind == (focus == "tram" ? TownRailKind.Tram : TownRailKind.Train));
                var before = crossing.Street.PoseAt(crossing.StreetAlong - (focus == "tram" ? 22f : 60f));
                driving.PlaceCar(new TownPose(before.Position + TownMap.RightOf(before.Heading) * TownMap.Lane, before.Heading));
            }
            else if (focus == "motorway")
            {
                // At the start of the acceleration lane.
                driving.PlaceCar(town.Motorway.PointAt(town.Motorway.Accelerating.From + 10f, TownMotorway.ExtraLane));
            }
            else if (focus.Length > 0)
            {
                var pose = place is null ? null : DrivingGameEngine.Before(place, focus == "zebra" ? town.School.Length / 2f + 25f : 25f);
                driving.PlaceCar(pose ?? throw new ArgumentException($"The town has no {focus}."));
            }

            break;
        case RescueGameEngine rescue:
            rescue.RealTime = false;
            rescue.View = view ?? TownCamera.NorthUp;
            break;
    }

    return engine;
}

HashSet<string> KeysOf(int moment) => moment == 0 ? [.. held, .. pressed] : held;

if (host == "console")
{
    var context = new ConsoleSnapshotContext(width, height) { Background = background };
    var engine = Create(context);
    for (var moment = 0; moment < moments && engine.IsInGame; moment++)
    {
        context.Keys = KeysOf(moment);
        context.Clear();
        engine.GameMoment();
        context.Update();
    }

    context.Save(output);
}
else
{
    using var form = new Form { ClientSize = new Size(width, height) };
    var context = host == "scene" ? new SceneSnapshotContext(form) { Record = record is not null } : new QuietWinFormsContext(form);
    var engine = Create(context);
    for (var moment = 0; moment < moments && engine.IsInGame; moment++)
    {
        context.ReleaseKeys();
        foreach (var key in KeysOf(moment))
        {
            context.KeyDown(KeyOf(key));
        }

        context.Clear();
        engine.GameMoment();
        context.Update();
    }

    using var image = new Bitmap(width, height);
    using (var graphics = Graphics.FromImage(image))
    {
        context.Render(graphics);
    }

    image.Save(output, System.Drawing.Imaging.ImageFormat.Png);
    if (record is not null && context is SceneSnapshotContext scene)
    {
        File.WriteAllText(record, scene.Recording);
    }
}

Console.WriteLine(output);
return 0;
}

static Keys KeyOf(string key) => key switch
{
    "up" => System.Windows.Forms.Keys.Up,
    "down" => System.Windows.Forms.Keys.Down,
    "left" => System.Windows.Forms.Keys.Left,
    "right" => System.Windows.Forms.Keys.Right,
    "space" => System.Windows.Forms.Keys.Space,
    "enter" => System.Windows.Forms.Keys.Enter,
    "escape" => System.Windows.Forms.Keys.Escape,
    _ when key.Length == 1 && char.IsAsciiLetterOrDigit(key[0]) => (Keys)char.ToUpperInvariant(key[0]),
    _ => throw new ArgumentException($"Unknown key: {key}")
};

using System.Drawing;
using System.Numerics;

namespace Mtf.Games.Town;

/// <summary>
/// A vehicle of a moment: which one it is (<see cref="Id"/> stays the same from moment to moment, so a host can keep
/// its model), its kind and body, where its middle is and the way it heads, its size and paint, and what its lamps and
/// wheels show.
/// </summary>
public sealed record TownMomentVehicle(int Id, TownVehicleKind Kind, TownCarModel Model, Vector2 Position, Vector2 Heading, float Length, float Width, Color Paint)
{
    /// <summary>Metres per second, negative backwards.</summary>
    public float Speed { get; init; }

    /// <summary>The front wheels turned, -1 left to 1 right.</summary>
    public float Steer { get; init; }

    public bool Braking { get; init; }

    public bool Reversing { get; init; }

    /// <summary>-1 the left indicator, 1 the right one, 0 none (they blink: <see cref="TownMoment.IndicatorsLit"/>).</summary>
    public int Indicator { get; init; }

    /// <summary>The hazard lights: all the indicators blink together.</summary>
    public bool Hazard { get; init; }

    /// <summary>The headlamps flash.</summary>
    public bool Flash { get; init; }

    /// <summary>The blue lights are on (they flash: <see cref="TownMoment.BlueLit"/>).</summary>
    public bool Siren { get; init; }

    /// <summary>The vehicle the player drives.</summary>
    public bool Driven { get; init; }
}

/// <summary>The eyes of the driver of the vehicle the player drives: where they are, the way they look, their height.</summary>
public sealed record TownMomentEye(Vector2 Position, Vector2 Heading, float Height);

/// <summary>
/// A rail crossing in a moment: the light of a level crossing (none at a tram's), whether its left and its right
/// lamp are lit (the red ones blink in turns, the white one is the left), and how far its half barriers are down (0 up, 1 down).
/// </summary>
public sealed record TownMomentCrossing(TownCrossingLight Light, bool LeftLit, bool RightLit, float Barrier);

/// <summary>A light over a place to drive to: a column of light in its colour.</summary>
public sealed record TownBeacon(Vector2 Point, Color Colour);

/// <summary>A burning building (its number in <see cref="TownScenery.Buildings"/>) and how much it still burns (100 to 0).</summary>
public sealed record TownFire(int Building, float Flame);

/// <summary>A raised ladder: its foot and its top with their heights.</summary>
public sealed record TownLadder(Vector2 Foot, float FootHeight, Vector2 Top, float TopHeight);

/// <summary>A water jet from a nozzle at a height to a place.</summary>
public sealed record TownJet(Vector2 From, Vector2 To, float Height);

/// <summary>
/// What moves in a town at a moment of a game, told without a way of drawing it, for a host that shows the town itself
/// (<see cref="Interfaces.ISceneContext"/>): the vehicles with their lamps, the people, what the traffic lights show,
/// the fires, ladders and water jets of a rescue, the places to drive to, and how the player wants to see it all. What
/// stands still is the <see cref="TownScenery"/> it belongs to.
/// </summary>
public sealed record TownMoment(float Time)
{
    /// <summary>The number of the vehicle the player drives in a game with one vehicle.</summary>
    public const int DrivenId = 0;

    /// <summary>The numbers of the town's traffic start here: this and the number of the car.</summary>
    public const int TrafficIds = 1000;

    /// <summary>The numbers of the motorway's traffic start here: this and the number of the car.</summary>
    public const int MotorwayIds = 2000;

    /// <summary>The numbers of the trams' and the trains' cars start here: this, ten times the vehicle's number, and the car's.</summary>
    public const int RailIds = 5000;

    /// <summary>The level crossings and the tram crossings, in the order of <see cref="TownMap.RailCrossings"/>: their lamps and barriers.</summary>
    public IReadOnlyList<TownMomentCrossing> Crossings { get; init; } = [];

    /// <summary>The view the player has chosen: a host may show the town from above or from the driver's seat by it.</summary>
    public TownCamera View { get; init; }

    /// <summary>The eyes of the driver, for the view from the driver's seat.</summary>
    public TownMomentEye Eye { get; init; } = new(Vector2.Zero, Vector2.UnitX, 1.2f);

    /// <summary>Every vehicle: the one the player drives, the traffic of the town and of the motorway, the others of the game.</summary>
    public IReadOnlyList<TownMomentVehicle> Vehicles { get; init; } = [];

    /// <summary>What every traffic light shows, in the order of <see cref="TownScenery.Signals"/>.</summary>
    public IReadOnlyList<TownLight> Lights { get; init; } = [];

    /// <summary>The people: walking over the zebra, waving at a window, lying, running.</summary>
    public IReadOnlyList<TownFigure> Figures { get; init; } = [];

    public IReadOnlyList<TownBeacon> Beacons { get; init; } = [];

    public IReadOnlyList<TownFire> Fires { get; init; } = [];

    public IReadOnlyList<TownLadder> Ladders { get; init; } = [];

    public IReadOnlyList<TownJet> Jets { get; init; } = [];

    /// <summary>The indicators that are on are lit now (they blink together all over the town).</summary>
    public bool IndicatorsLit => Blinks(Time);

    /// <summary>The blue lights that are on are lit now.</summary>
    public bool BlueLit => Flashes(Time);

    /// <summary>Whether a blinking indicator is lit at a time.</summary>
    public static bool Blinks(float time) => time * 1.6f % 1f < 0.5f;

    /// <summary>Whether a flashing blue light is lit at a time.</summary>
    public static bool Flashes(float time) => time * 4f % 1f < 0.5f;

    /// <summary>
    /// The moment of a scene of the driver's seat view, with the vehicle the player drives added to it (the scene
    /// leaves it out: its driver does not see it): its look, and its number among the vehicles. The driver's eyes look
    /// the way of the vehicle, turned by <paramref name="glance"/> (radians, + to the right) when the driver looks aside.
    /// </summary>
    public static TownMoment Of(TownScenery scenery, TownScene scene, TownVehicle driven, TownVehicleLook look, TownCamera view, int drivenId = DrivenId, float glance = 0f)
    {
        ArgumentNullException.ThrowIfNull(scenery);
        ArgumentNullException.ThrowIfNull(scene);
        ArgumentNullException.ThrowIfNull(driven);
        ArgumentNullException.ThrowIfNull(look);
        var vehicles = new List<TownMomentVehicle>
        {
            new(drivenId, look.Kind, look.Model, driven.Position, driven.Heading, driven.Spec.Length, driven.Spec.Width, look.Paint)
            {
                Speed = driven.Speed,
                Steer = look.Steer,
                Braking = look.Braking,
                Reversing = look.Reversing,
                Indicator = look.Indicator,
                Hazard = look.Hazard,
                Flash = look.Flash,
                Siren = look.Siren,
                Driven = true
            }
        };
        for (var k = 0; k < scene.Vehicles.Count; k++)
        {
            var other = scene.Vehicles[k];
            vehicles.Add(new TownMomentVehicle(other.Id >= 0 ? other.Id : 100 + k, other.Kind, other.Model, other.Pose.Position, other.Pose.Heading,
                other.Spec.Length, other.Spec.Width, other.Paint)
            {
                Braking = other.Braking,
                Siren = other.Siren
            });
        }

        foreach (var car in scene.Traffic.Cars)
        {
            var pose = car.Pose;
            vehicles.Add(new TownMomentVehicle(TrafficIds + car.Id, car.Kind, car.Model, pose.Position, pose.Heading,
                car.Length, car.Width, car.Paint)
            {
                Speed = car.Speed,
                Braking = car.Braking,
                Indicator = car.Indicator,
                Flash = car.Flash,
                Siren = car.Siren
            });
        }

        if (scene.Motorway is { } motorway)
        {
            foreach (var car in motorway.Cars)
            {
                var pose = motorway.PoseOf(car);
                vehicles.Add(new TownMomentVehicle(MotorwayIds + car.Id, car.Lorry ? TownVehicleKind.Lorry : TownVehicleKind.Car, car.Model, pose.Position, pose.Heading,
                    car.Length, car.Width, car.Paint)
                {
                    Speed = car.Speed,
                    Braking = car.Braking,

                    // While it changes lanes: toward the lane it moves to.
                    Indicator = car.From is { } from ? (car.Lane > from ? -1 : 1) : 0
                });
            }
        }

        var crossings = new List<TownMomentCrossing>();
        if (scene.Rails is { } rails)
        {
            foreach (var vehicle in rails.Active)
            {
                var k = 0;
                foreach (var pose in vehicle.CarPoses())
                {
                    var kind = vehicle.Kind == TownRailKind.Tram ? TownVehicleKind.Tram : k == 0 ? TownVehicleKind.Locomotive : TownVehicleKind.Coach;
                    vehicles.Add(new TownMomentVehicle(RailIds + vehicle.Id * 10 + k, kind, TownCarModel.Sedan, pose.Position, pose.Heading,
                        vehicle.CarLength, vehicle.Width, kind == TownVehicleKind.Locomotive ? TownMap.Hex(0xb8312f) : vehicle.Paint)
                    {
                        Speed = vehicle.Speed,
                        Braking = vehicle.Braking && k == vehicle.Cars - 1
                    });
                    k++;
                }
            }

            crossings.AddRange(scene.Town.RailCrossings.Select(crossing => new TownMomentCrossing(rails.LightOf(crossing), rails.Lit(crossing, 0), rails.Lit(crossing, 1), rails.BarrierOf(crossing))));
        }

        var figures = new List<TownFigure>(scene.Figures);
        if (scene.Zebra is { } zebra)
        {
            figures.AddRange(zebra.Walkers.Select(walker => new TownFigure(zebra.PlaceOf(walker), 0f, TownMap.Hex(0x2a4d8f))
            {
                Walking = true,
                Heading = zebra.Across * walker.Way
            }));
        }

        var town = scene.Town;
        var (seat, height) = TownCockpitView.SeatOf(driven);
        return new TownMoment(scene.Time)
        {
            View = view,
            Eye = new TownMomentEye(seat, glance == 0f ? driven.Heading : TownPath.HeadingOf(TownPath.AngleOf(driven.Heading) + glance), height),
            Vehicles = vehicles,
            Crossings = crossings,
            Lights = [.. scenery.Signals.Select(signal => TownMap.LightOf(town.Junctions[signal.Junction], signal.Arm, scene.Time))],
            Figures = figures,
            Beacons = [.. scene.Beacons.Select(beacon => new TownBeacon(beacon.Point, beacon.Colour))],
            Fires = [.. scene.Fires.Select(fire => new TownFire(scenery.IndexOf(fire.Building), fire.Flame))],
            Ladders = [.. scene.Ladders.Select(ladder => new TownLadder(ladder.Foot, ladder.FootHeight, ladder.Top, ladder.TopHeight))],
            Jets = [.. scene.Jets.Select(jet => new TownJet(jet.From, jet.To, jet.Height))]
        };
    }
}

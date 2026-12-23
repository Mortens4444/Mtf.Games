using System.Numerics;

namespace Mtf.Games.Town;

/// <summary>
/// The size and the engine of a vehicle the player drives: metres, metres per second and their changes, radians.
/// </summary>
public sealed record TownVehicleSpec(string Name, float Length, float Width, float TopSpeed, float Acceleration, float Brake,
    float Wheelbase, float SteerAngle)
{
    public static readonly TownVehicleSpec Car = new("Car", 4.3f, 1.8f, 25f, 3.4f, 7.5f, 2.6f, 0.62f);
    public static readonly TownVehicleSpec FireEngine = new("Fire engine", 9f, 2.5f, 19f, 1.9f, 6f, 5f, 0.55f) { EyeHeight = 2.4f, CabOver = true };
    public static readonly TownVehicleSpec PoliceCar = new("Police car", 4.8f, 1.9f, 33f, 4.6f, 8f, 2.8f, 0.6f);
    public static readonly TownVehicleSpec Ambulance = new("Ambulance", 6f, 2.2f, 26f, 2.7f, 7f, 3.6f, 0.58f) { EyeHeight = 1.9f, CabOver = true };

    /// <summary>
    /// The car the player drives with a body: its size, its engine and the height of its seat. It reaches its top
    /// speed on the road (a small car some 170 km/h, the sports car 250), so the motorway can be driven at its 130.
    /// </summary>
    public static TownVehicleSpec Of(TownCarModel model)
    {
        var (length, width) = TownTrafficCar.SizeOf(model);
        return Reaching(model switch
        {
            TownCarModel.Hatchback => Car with { Name = "Hatchback", Length = length, Width = width, TopSpeed = 48f, Acceleration = 3.4f, Wheelbase = 2.5f },
            TownCarModel.Estate => Car with { Name = "Estate", Length = length, Width = width, TopSpeed = 53f, Acceleration = 3.3f, Wheelbase = 2.75f },
            TownCarModel.Suv => Car with { Name = "SUV", Length = length, Width = width, TopSpeed = 50f, Acceleration = 3.2f, Wheelbase = 2.7f, EyeHeight = 1.45f },
            TownCarModel.Pickup => Car with { Name = "Pickup", Length = length, Width = width, TopSpeed = 46f, Acceleration = 3f, Wheelbase = 3.1f, SteerAngle = 0.55f, EyeHeight = 1.5f },
            TownCarModel.Coupe => Car with { Name = "Sports car", Length = length, Width = width, TopSpeed = 69f, Acceleration = 5f, Brake = 9f, EyeHeight = 1.05f },
            TownCarModel.Van => Car with { Name = "Van", Length = length, Width = width, TopSpeed = 42f, Acceleration = 2.6f, Wheelbase = 3f, SteerAngle = 0.56f, EyeHeight = 1.9f, CabOver = true },
            _ => Car with { Name = "Saloon", Length = length, Width = width, TopSpeed = 55f, Acceleration = 3.5f, Wheelbase = 2.7f }
        });
    }

    // A spec whose air holds it back just as much as its engine pushes it at its top speed on the road.
    private static TownVehicleSpec Reaching(TownVehicleSpec spec) =>
        spec with { Air = MathF.Max(0f, spec.Acceleration - TownVehicle.Rolling - TownVehicle.RollingBySpeed * spec.TopSpeed) / (spec.TopSpeed * spec.TopSpeed) };

    /// <summary>
    /// How hard the air holds the vehicle back at speed: metres per second squared for every (metre per second)
    /// squared. Null: as hard as the engine pushes at <see cref="TopSpeed"/>, so the vehicle stays well under it (the
    /// units of the rescue game, made for the town); set, the vehicle gets up to its top speed on the road.
    /// </summary>
    public float? Air { get; init; }

    /// <summary>The height of the driver's eyes over the street.</summary>
    public float EyeHeight { get; init; } = 1.2f;

    /// <summary>The driver sits over the front wheels, with no bonnet before the windscreen (a lorry, a van).</summary>
    public bool CabOver { get; init; }
}

/// <summary>What the vehicle ran into in a step.</summary>
public enum TownBump
{
    None,
    Building,
    Vehicle,
    Edge
}

/// <summary>
/// A vehicle driven by the player or by the machine, seen from above: a simple car with a bicycle steering model.
/// The brake held at a standstill backs it (pressed again after it stopped), a car let go rolls out slowly,
/// the grass holds it back (it gets slower up to speed there, not as fast, brakes longer and turns wider). It does
/// not drive through the houses, the trees, the island of the roundabout and the other vehicles: it stops at them,
/// and the hit is reported with its speed.
/// </summary>
public sealed class TownVehicle(TownVehicleSpec spec, TownPose pose)
{
    private const float ReverseSpeed = 5f;

    // The grass: what it holds a rolling vehicle back by (metres per second squared, and more with the speed), and the
    // share of the brakes that grips on it.
    private const float GrassDrag = 0.5f;
    private const float GrassDragBySpeed = 0.02f;
    private const float GrassGrip = 0.6f;

    // The soft ground's hold at speed for a vehicle made for the open road (its air alone would let it race on the
    // grass): about as much as a car of the town feels there.
    private const float GrassAir = 0.0055f;

    /// <summary>What holds a rolling vehicle back on the road (metres per second squared), and more with the speed.</summary>
    internal const float Rolling = 0.6f;

    internal const float RollingBySpeed = 0.03f;

    public TownVehicleSpec Spec { get; } = spec ?? throw new ArgumentNullException(nameof(spec));

    public Vector2 Position { get; set; } = pose.Position;

    /// <summary>The heading angle on the screen: 0 east, growing clockwise.</summary>
    public float Angle { get; set; } = TownPath.AngleOf(pose.Heading);

    public Vector2 Heading => TownPath.HeadingOf(Angle);

    public TownPose Pose => new(Position, Heading);

    /// <summary>Metres per second, negative backwards.</summary>
    public float Speed { get; set; }

    /// <summary>The steering, -1 left to 1 right, as the wheels are turned now.</summary>
    public float Steer { get; private set; }

    public bool Braking { get; private set; }

    public bool Reversing { get; private set; }

    /// <summary>The speed of the last hit, 0 when the last step hit nothing.</summary>
    public float Impact { get; private set; }

    public TownBump Bump { get; private set; }

    /// <summary>The seconds it has stood still: the traffic may go round a vehicle that stands.</summary>
    public float Still { get; private set; }

    public TownObstacle Obstacle => new(Position, Heading, Spec.Length, Spec.Width, false, Still);

    /// <summary>
    /// The engine for its sound: the revolutions (0 idle, 1 the red line) through four gears (five in a car made for
    /// the open road) up to the top speed, the revolutions dropping at every change up; at a standstill the gas revs it
    /// a little. The load is the pedal pressed.
    /// </summary>
    public (float Revolutions, float Load) Engine(float pedal)
    {
        var speed = MathF.Abs(Speed);
        // (a car made for the open road has a fifth gear)
        ReadOnlySpan<float> gears = Spec.Air is null ? [0.22f, 0.42f, 0.66f, 1f] : [0.16f, 0.3f, 0.46f, 0.66f, 1f];
        var low = 0f;
        foreach (var share in gears)
        {
            var high = share * Spec.TopSpeed;
            if (speed <= high || share >= 1f)
            {
                var through = Math.Clamp((speed - low) / (high - low), 0f, 1f);
                var floor = low == 0f ? 0.1f : 0.35f;
                var idle = speed < 0.3f ? 0.25f * pedal : 0f;
                return (Math.Clamp(floor + (0.95f - floor) * through + idle, 0f, 1f), Math.Clamp(pedal, 0f, 1f));
            }

            low = high;
        }

        return (0.1f, 0f);
    }

    /// <summary>Puts the vehicle somewhere, standing.</summary>
    public void Place(TownPose place)
    {
        Position = place.Position;
        Angle = TownPath.AngleOf(place.Heading);
        Speed = 0f;
        Steer = 0f;
        Reversing = false;
        Still = 0f;
    }

    /// <summary>
    /// One step: <paramref name="throttle"/> and <paramref name="brake"/> from 0 to 1, <paramref name="steer"/> from
    /// -1 (left) to 1 (right). <paramref name="freshBrake"/> is true in the step the brake was pressed.
    /// </summary>
    public void Drive(float seconds, float throttle, float brake, float steer, bool freshBrake, TownWorld world)
    {
        ArgumentNullException.ThrowIfNull(world);
        var speed = MathF.Abs(Speed);
        if (brake <= 0.02f)
        {
            Reversing = false;
        }
        else if (freshBrake && speed < 0.25f)
        {
            Reversing = true;
        }

        Braking = brake > 0.02f && !Reversing;
        var onGrass = !world.Town.IsOnRoad(Position);
        if (Reversing)
        {
            Speed = MathF.Max(-ReverseSpeed, Speed - Spec.Acceleration * 0.7f * brake * seconds);
        }
        else if (Speed < 0f)
        {
            // The gas or the brake while rolling back stops it first.
            Speed = MathF.Min(0f, Speed + (Spec.Brake * MathF.Max(brake, throttle) + 1.5f) * seconds);
        }
        else if (Braking)
        {
            // (the wheels grip the grass less)
            Speed = MathF.Max(0f, Speed - Spec.Brake * (onGrass ? GrassGrip : 1f) * brake * seconds);
        }
        else
        {
            // The grass is soft under the wheels: it holds the vehicle back more, so it picks up speed slower there and
            // does not get as fast as on the road (a car some 60 km/h, a heavy fire engine half that), no more.
            var air = Spec.Air ?? Spec.Acceleration / (Spec.TopSpeed * Spec.TopSpeed);
            if (onGrass && Spec.Air is not null)
            {
                air = MathF.Max(air, GrassAir);
            }

            var drag = Rolling + RollingBySpeed * Speed + Speed * Speed * air + (onGrass ? GrassDrag + GrassDragBySpeed * Speed : 0f);
            Speed = MathF.Max(0f, Speed + (Spec.Acceleration * throttle - drag) * seconds);
        }

        if (throttle <= 0f && !Reversing && MathF.Abs(Speed) < 0.05f)
        {
            Speed = 0f;
        }

        // The wheels turn over a fraction of a second, less at speed.
        // (on the grass it slides wider at speed)
        var wanted = Math.Clamp(steer, -1f, 1f) / (1f + MathF.Pow(MathF.Abs(Speed) / (onGrass ? 10f : 14f), 2f));
        Steer += Math.Clamp(wanted - Steer, -4f * seconds, 4f * seconds);
        var turn = Speed / Spec.Wheelbase * MathF.Tan(Steer * Spec.SteerAngle) * seconds;
        var oldPosition = Position;
        var oldAngle = Angle;
        Angle = TownPath.Wrap(Angle + turn);
        Position += Heading * Speed * seconds;
        Bump = world.Collides(this);
        Impact = 0f;
        if (Bump != TownBump.None)
        {
            Impact = MathF.Abs(Speed);
            Position = oldPosition;
            Angle = oldAngle;
            // It bounces back a little, slower than a reversing car.
            Speed = -MathF.Sign(Speed) * MathF.Min(0.8f, 0.2f * MathF.Abs(Speed));
        }

        Still = MathF.Abs(Speed) < 0.3f ? Still + seconds : 0f;
    }
}

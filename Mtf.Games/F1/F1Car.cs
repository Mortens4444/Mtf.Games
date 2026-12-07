using System.Drawing;

namespace Mtf.Games.F1;

/// <summary>
/// Represents an F1 car in the race - either the player's car or an opponent.
/// X is the lateral position of the left side of the car, the car takes the distance from
/// <see cref="DistanceTraveled"/> (its rear) to <see cref="DistanceTraveled"/> + <see cref="Height"/> (its front wing).
/// </summary>
public class F1Car
{
    public const int CarWidth = 8;
    public const int CarLength = 3;

    /// <summary>
    /// How strongly a corner pushes the car to its outside: drift = curve * speed^2 * factor.
    /// </summary>
    public const float CentrifugalFactor = 28f;

    // The lateral speed builds up while the player steers, and drops faster when the wheel is let go.
    private const float SteeringResponse = 0.25f;
    private const float SteeringRelease = 0.4f;
    private const float MinSteeringSpeed = 0.9f;
    private const float SteeringSpeedPerSpeed = 0.4f;

    /// <summary>
    /// How many frames an oil slick makes the car slide.
    /// </summary>
    public const int SlipDuration = 40;

    // While sliding the tires barely grip, the car keeps its sideways speed and fishtails.
    private const float SlipGrip = 0.15f;
    private const float SlipKick = 0.8f;
    private const float FishtailStrength = 0.1f;

    private const float AiAcceleration = 0.015f;
    private const float AiMaxSteeringPerFrame = 1.2f;
    private const float AiRoadMargin = 4f;

    private static readonly Color PlayerColor = Color.FromArgb(0, 150, 85);

    private static readonly Color[] RivalColors =
    [
        Color.FromArgb(215, 25, 30),
        Color.FromArgb(25, 85, 215),
        Color.FromArgb(255, 130, 0),
        Color.FromArgb(185, 190, 200),
        Color.FromArgb(240, 195, 0),
        Color.FromArgb(125, 55, 200),
        Color.FromArgb(0, 165, 200),
        Color.FromArgb(235, 235, 235)
    ];

    private static readonly Color[] HelmetColors =
    [
        Color.Gold,
        Color.White,
        Color.FromArgb(255, 90, 160),
        Color.FromArgb(120, 220, 255),
        Color.FromArgb(255, 70, 40)
    ];

    // Where the AI car drives between the edges of the road: 0 is the left edge, 1 is the right one.
    private float? laneFraction;

    public F1Car(float x, bool isAI = false, float initialDistance = 0f)
    {
        X = x;
        Y = F1GameEngine.PlayerScreenY;
        CruiseSpeed = isAI
            ? 0.80f + Random.Shared.NextSingle() * 0.15f
            : 1.0f;
        TargetSpeed = CruiseSpeed;
        Speed = CruiseSpeed;
        IsAI = isAI;
        DistanceTraveled = initialDistance;
        BodyColor = isAI ? RivalColors[Random.Shared.Next(RivalColors.Length)] : PlayerColor;
        HelmetColor = isAI ? HelmetColors[Random.Shared.Next(HelmetColors.Length)] : Color.Gold;
    }

    /// <summary>
    /// Lateral position of the left side of the car (0-100).
    /// </summary>
    public float X { get; set; }

    /// <summary>
    /// Lateral movement of the car in a frame, built up by steering.
    /// </summary>
    public float LateralSpeed { get; private set; }

    /// <summary>
    /// -1 while the car steers left, 1 while it steers right, 0 otherwise.
    /// </summary>
    public int SteeringDirection { get; private set; }

    /// <summary>
    /// Frames the car still slides after an oil slick.
    /// </summary>
    public int SlipFrames { get; private set; }

    /// <summary>
    /// The brake light is on.
    /// </summary>
    public bool IsBraking { get; set; }

    /// <summary>
    /// Y position on screen, controlled by the game engine.
    /// </summary>
    public int Y { get; private set; }

    /// <summary>
    /// Current speed in distance units per frame.
    /// Higher values mean faster cars.
    /// </summary>
    public float Speed { get; set; }

    /// <summary>
    /// The speed an AI car drives with on a free road.
    /// </summary>
    public float CruiseSpeed { get; }

    /// <summary>
    /// The speed an AI car accelerates or slows down to.
    /// </summary>
    public float TargetSpeed { get; set; }

    /// <summary>
    /// Width of the car in game units
    /// </summary>
    public int Width { get; } = CarWidth;

    /// <summary>
    /// Length of the car in distance units
    /// </summary>
    public int Height { get; } = CarLength;

    /// <summary>
    /// Is this an AI-controlled opponent?
    /// </summary>
    public bool IsAI { get; }

    /// <summary>
    /// Total distance traveled during the race.
    /// </summary>
    public float DistanceTraveled { get; private set; }

    public Color BodyColor { get; }

    public Color HelmetColor { get; }

    /// <summary>
    /// Advances the car along the race track.
    /// Screen position is calculated separately by the game engine.
    /// </summary>
    public void UpdatePosition()
    {
        DistanceTraveled += Speed;
    }

    public void SetScreenY(int y) => Y = y;

    /// <summary>
    /// Moves the car sideways: steering builds up a lateral speed, and a corner pushes the car to its outside.
    /// </summary>
    /// <param name="direction">-1 steers left, 1 steers right, 0 lets the wheel go.</param>
    /// <param name="curve">Curvature of the road under the car.</param>
    public void Steer(int direction, float curve)
    {
        direction = Math.Sign(direction);
        SteeringDirection = direction;

        float maxLateralSpeed = MinSteeringSpeed + SteeringSpeedPerSpeed * Speed;
        float target = direction * maxLateralSpeed;

        // Building up a turn is gradual. Letting go or turning to the other side reacts faster.
        bool buildingUp = direction != 0 && LateralSpeed * direction >= 0f;
        float rate = buildingUp ? SteeringResponse : SteeringRelease;

        if (SlipFrames > 0)
        {
            SlipFrames--;
            rate *= SlipGrip;
            LateralSpeed += MathF.Sin(SlipFrames * 0.45f) * FishtailStrength;
        }

        LateralSpeed += Math.Clamp(target - LateralSpeed, -rate, rate);
        X += LateralSpeed - GetCentrifugalDrift(curve);
    }

    /// <summary>
    /// How far a corner pushes the car to its outside in a frame. It grows with the square of the speed.
    /// </summary>
    public float GetCentrifugalDrift(float curve) => curve * Speed * Speed * CentrifugalFactor;

    /// <summary>
    /// Starts sliding on an oil slick: the car is pushed sideways and hardly reacts to the steering for a while.
    /// </summary>
    /// <param name="direction">-1 pushes the car to the left, 1 to the right.</param>
    public void StartSlip(int direction)
    {
        SlipFrames = SlipDuration;
        LateralSpeed += Math.Sign(direction) * SlipKick;
    }

    /// <summary>
    /// Knocks the car sideways, for example in a pothole.
    /// </summary>
    public void Bump(float lateralKick)
    {
        LateralSpeed += lateralKick;
    }

    /// <summary>
    /// Keeps the car between the lateral bounds. A car pressed against a bound loses its lateral speed.
    /// </summary>
    public void ClampX(float min, float max)
    {
        if (X < min)
        {
            X = min;
            LateralSpeed = MathF.Max(0f, LateralSpeed);
        }
        else if (X > max)
        {
            X = max;
            LateralSpeed = MathF.Min(0f, LateralSpeed);
        }
    }

    /// <summary>
    /// Updates AI car speed and steering: it keeps the lane it started in.
    /// </summary>
    public void UpdateAI(RoadSegment targetSegment)
    {
        ArgumentNullException.ThrowIfNull(targetSegment);

        if (!IsAI)
        {
            return;
        }

        IsBraking = Speed > TargetSpeed + 0.01f;
        Speed = Speed < TargetSpeed
            ? MathF.Min(TargetSpeed, Speed + AiAcceleration)
            : MathF.Max(TargetSpeed, Speed - AiAcceleration * 3f);

        float roadLeft = targetSegment.Left + AiRoadMargin;
        float roadRight = targetSegment.Right - Width - AiRoadMargin;

        if (roadRight < roadLeft)
        {
            return;
        }

        float availableWidth = roadRight - roadLeft;
        laneFraction ??= availableWidth > 0f
            ? Math.Clamp((X - roadLeft) / availableWidth, 0f, 1f)
            : 0.5f;

        float targetX = roadLeft + availableWidth * laneFraction.Value;

        X += Math.Clamp(
            targetX - X,
            -AiMaxSteeringPerFrame,
            AiMaxSteeringPerFrame);

        X = Math.Clamp(X, roadLeft, roadRight);
    }

    /// <summary>
    /// Checks if this car collides with another car
    /// </summary>
    public bool CollidesWith(F1Car other)
    {
        ArgumentNullException.ThrowIfNull(other);

        return !(X + Width < other.X || X > other.X + other.Width ||
                Y + Height < other.Y || Y > other.Y + other.Height);
    }

    /// <summary>
    /// Gets the color for drawing this car
    /// </summary>
    public Color GetColor() => BodyColor;

    /// <summary>
    /// Returns the car's position and size as a bounding box
    /// </summary>
    public (int X, int Y, int Width, int Height) GetBounds() => ((int)MathF.Round(X), Y, Width, Height);

    /// <summary>
    /// Resets car to starting position for new race
    /// </summary>
    public void Reset()
    {
        Y = F1GameEngine.PlayerScreenY;
        DistanceTraveled = 0;
        LateralSpeed = 0f;
        SlipFrames = 0;
    }
}

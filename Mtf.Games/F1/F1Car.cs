using System.Drawing;

namespace Mtf.Games.F1;

/// <summary>
/// Represents an F1 car in the race - either the player's car or an opponent.
/// Cars have position, speed, and collision state.
/// </summary>
public class F1Car
{
    private readonly float aiLaneBias;

    public const int CarWidth = 8;

    /// <summary>
    /// X position on the screen (0-100)
    /// </summary>
    public int X { get; set; }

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
    /// Width of the car in game units
    /// </summary>
    public int Width { get; } = CarWidth;

    /// <summary>
    /// Height of the car in game units
    /// </summary>
    public int Height { get; } = 5;

    /// <summary>
    /// Is this an AI-controlled opponent?
    /// </summary>
    public bool IsAI { get; }

    /// <summary>
    /// Total distance traveled during the race.
    /// </summary>
    public float DistanceTraveled { get; private set; }

    public F1Car(int x, bool isAI = false, float initialDistance = 0f)
    {
        X = x;
        Y = 70;
        Speed = isAI
            ? 0.80f + Random.Shared.NextSingle() * 0.15f
            : 1.0f;

        aiLaneBias = isAI
            ? Random.Shared.NextSingle() * 0.6f - 0.3f
            : 0f;

        IsAI = isAI;
        DistanceTraveled = initialDistance;
    }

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
    /// Updates AI car steering behavior
    /// </summary>
    public void UpdateAI(RoadSegment targetSegment)
    {
        if (!IsAI)
        {
            return;
        }

        const int roadMargin = 3;
        const int maxSteeringPerFrame = 2;

        int roadLeft = targetSegment.CenterX -
            targetSegment.Width / 2 + roadMargin;

        int roadRight = targetSegment.CenterX +
            targetSegment.Width / 2 - Width - roadMargin;

        if (roadRight < roadLeft)
        {
            return;
        }

        int availableWidth = roadRight - roadLeft;

        int targetX = roadLeft + (int)Math.Round(
            availableWidth * (0.5f + aiLaneBias));

        int difference = targetX - X;

        X += Math.Clamp(
            difference,
            -maxSteeringPerFrame,
            maxSteeringPerFrame);

        X = Math.Clamp(X, roadLeft, roadRight);
    }

    /// <summary>
    /// Checks if this car collides with another car
    /// </summary>
    public bool CollidesWith(F1Car other)
    {
        return !(X + Width < other.X || X > other.X + other.Width ||
                Y + Height < other.Y || Y > other.Y + other.Height);
    }

    /// <summary>
    /// Gets the color for drawing this car
    /// </summary>
    public Color GetColor() => IsAI ? Color.Red : Color.Green;

    /// <summary>
    /// Returns the car's position and size as a bounding box
    /// </summary>
    public (int X, int Y, int Width, int Height) GetBounds() => (X, Y, Width, Height);

    /// <summary>
    /// Resets car to starting position for new race
    /// </summary>
    public void Reset()
    {
        Y = F1GameEngine.PlayerScreenY;
        DistanceTraveled = 0;
    }
}

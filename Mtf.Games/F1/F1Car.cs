using System.Drawing;

namespace Mtf.Games.F1;

/// <summary>
/// Represents an F1 car in the race - either the player's car or an opponent.
/// Cars have position, speed, and collision state.
/// </summary>
public class F1Car
{
    /// <summary>
    /// X position on the screen (0-100)
    /// </summary>
    public int X { get; set; }

    /// <summary>
    /// Y position on screen (20 = car position, 0-100 = scrolling road)
    /// </summary>
    public int Y { get; private set; }

    /// <summary>
    /// Current speed (units per frame, lower is faster on screen)
    /// </summary>
    public float Speed { get; set; }

    /// <summary>
    /// Width of the car in game units
    /// </summary>
    public int Width { get; } = 8;

    /// <summary>
    /// Height of the car in game units
    /// </summary>
    public int Height { get; } = 5;

    /// <summary>
    /// Is this an AI-controlled opponent?
    /// </summary>
    public bool IsAI { get; }

    /// <summary>
    /// Current distance traveled in race
    /// </summary>
    public int DistanceTraveled { get; set; }

    /// <summary>
    /// AI behavior: -1 = move left, 0 = stay, 1 = move right
    /// </summary>
    private int aiDirection;

    /// <summary>
    /// AI behavior countdown for next decision
    /// </summary>
    private int aiDecisionCountdown;

    private readonly Random random;

    public F1Car(int x, bool isAI = false)
    {
        X = x;
        Y = 70; // Player/cars start near bottom of screen
        Speed = isAI ? 0.8f + ((Random.Shared.Next(0, 20)) / 100f) : 1.0f; // Slight variation in AI speeds
        IsAI = isAI;
        DistanceTraveled = 0;
        aiDirection = 0;
        aiDecisionCountdown = 0;
        random = new Random();
    }

    /// <summary>
    /// Updates car position based on speed (for scrolling perspective)
    /// </summary>
    public void UpdatePosition()
    {
        Y -= (int)Speed; // Move up screen (toward camera)
        if (Y < 0)
        {
            Y = 100; // Wrap around for infinite road
            DistanceTraveled += 100;
        }
    }

    /// <summary>
    /// Updates AI car steering behavior
    /// </summary>
    public void UpdateAI(RoadSegment targetSegment)
    {
        if (!IsAI)
            return;

        aiDecisionCountdown--;
        if (aiDecisionCountdown <= 0)
        {
            // Make new steering decision
            int distToEdge = targetSegment.GetDistanceToEdge(X, Width);
            int roadLeft = targetSegment.CenterX - targetSegment.Width / 2;
            int roadRight = targetSegment.CenterX + targetSegment.Width / 2;

            // Stay within road bounds
            if (X < roadLeft + 5)
            {
                aiDirection = 1; // Move right
            }
            else if (X > roadRight - 5 - Width)
            {
                aiDirection = -1; // Move left
            }
            else
            {
                // Random gentle steering or center seeking
                int rand = random.Next(100);
                if (rand < 40)
                {
                    aiDirection = 0; // Maintain course
                }
                else if (rand < 70)
                {
                    aiDirection = -1; // Move slightly left
                }
                else
                {
                    aiDirection = 1; // Move slightly right
                }
            }

            aiDecisionCountdown = random.Next(5, 15);
        }

        // Apply AI steering
        X += aiDirection * 2;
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
    public Color GetColor()
    {
        return IsAI ? Color.Red : Color.Green;
    }

    /// <summary>
    /// Returns the car's position and size as a bounding box
    /// </summary>
    public (int X, int Y, int Width, int Height) GetBounds()
    {
        return (X, Y, Width, Height);
    }

    /// <summary>
    /// Resets car to starting position for new race
    /// </summary>
    public void Reset()
    {
        Y = 70;
        DistanceTraveled = 0;
    }
}

namespace Mtf.Games.F1;

/// <summary>
/// Generates road segments with varying curves, soft turns, and hard turns
/// to create an engaging racing course.
/// </summary>
public class RoadGenerator
{
    private const int MinRoadWidth = 40;
    private const int MaxRoadWidth = 80;
    private const int ScreenWidth = 100;

    private readonly Random random;
    private int currentCenterX;
    private int currentWidth;
    private int turnDirection; // -1 = left, 0 = straight, 1 = right
    private int turnCountdown;

    public RoadGenerator(int seed = 0)
    {
        random = new Random(seed != 0 ? seed : Environment.TickCount);
        currentCenterX = ScreenWidth / 2;
        currentWidth = (MinRoadWidth + MaxRoadWidth) / 2;
        turnDirection = 0;
        turnCountdown = 0;
    }

    /// <summary>
    /// Generates the next road segment
    /// </summary>
    public RoadSegment GenerateNextSegment(int distance)
    {
        // Handle turn countdown
        if (turnCountdown > 0)
        {
            turnCountdown--;
        }
        else
        {
            // Randomly decide on a new turn
            int rand = random.Next(100);
            if (rand < 30) // 30% chance of a directional turn
            {
                turnDirection = random.Next(3) - 1; // -1, 0, or 1
                bool isSoftTurn = random.Next(100) < 60;
                turnCountdown = isSoftTurn ? 15 : 8; // Soft turns last longer
            }
            else
            {
                turnDirection = 0; // Straight for a while
                turnCountdown = random.Next(8, 20);
            }
        }

        // Apply turn to center X
        if (turnDirection != 0)
        {
            currentCenterX += turnDirection * 3; // 3 units per turn step
        }

        // Keep road within screen bounds
        int minCenter = currentWidth / 2;
        int maxCenter = ScreenWidth - currentWidth / 2;
        currentCenterX = Math.Max(minCenter, Math.Min(maxCenter, currentCenterX));

        // Occasionally change road width (narrower on turns, wider on straights)
        if (turnDirection == 0)
        {
            currentWidth = Math.Min(MaxRoadWidth, currentWidth + 2);
        }
        else
        {
            currentWidth = Math.Max(MinRoadWidth, currentWidth - 2);
        }

        return new RoadSegment(currentCenterX, currentWidth, distance);
    }

    /// <summary>
    /// Generates multiple segments ahead for peeking at upcoming road
    /// </summary>
    public List<RoadSegment> GenerateSegmentsAhead(int currentDistance, int segmentsNeeded)
    {
        var segments = new List<RoadSegment>();
        var tempCenterX = currentCenterX;
        var tempWidth = currentWidth;
        var tempTurnDirection = turnDirection;
        var tempTurnCountdown = turnCountdown;
        var tempRandom = new Random(random.Next());

        for (int i = 0; i < segmentsNeeded; i++)
        {
            if (tempTurnCountdown > 0)
            {
                tempTurnCountdown--;
            }
            else
            {
                int rand = tempRandom.Next(100);
                if (rand < 30)
                {
                    tempTurnDirection = tempRandom.Next(3) - 1;
                    bool isSoftTurn = tempRandom.Next(100) < 60;
                    tempTurnCountdown = isSoftTurn ? 15 : 8;
                }
                else
                {
                    tempTurnDirection = 0;
                    tempTurnCountdown = tempRandom.Next(8, 20);
                }
            }

            if (tempTurnDirection != 0)
            {
                tempCenterX += tempTurnDirection * 3;
            }

            int minCenter = tempWidth / 2;
            int maxCenter = ScreenWidth - tempWidth / 2;
            tempCenterX = Math.Max(minCenter, Math.Min(maxCenter, tempCenterX));

            if (tempTurnDirection == 0)
            {
                tempWidth = Math.Min(MaxRoadWidth, tempWidth + 2);
            }
            else
            {
                tempWidth = Math.Max(MinRoadWidth, tempWidth - 2);
            }

            segments.Add(new RoadSegment(tempCenterX, tempWidth, currentDistance + i));
        }

        return segments;
    }
}

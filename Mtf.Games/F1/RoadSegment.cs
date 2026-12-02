namespace Mtf.Games.F1;

/// <summary>
/// Represents a segment of road at a given Y position on the screen.
/// The road has a center line position and width for steering challenge.
/// </summary>
public class RoadSegment
{
    /// <summary>
    /// The X position of the center of the road (0-100, where 50 is center screen)
    /// </summary>
    public int CenterX { get; set; }

    /// <summary>
    /// The width of the road in game units. Narrower road = harder to navigate.
    /// </summary>
    public int Width { get; set; }

    /// <summary>
    /// Distance scrolled so far (used for scoring)
    /// </summary>
    public int Distance { get; set; }

    public RoadSegment(int centerX, int width, int distance)
    {
        CenterX = centerX;
        Width = width;
        Distance = distance;
    }

    /// <summary>
    /// Checks if a car is within the road boundaries
    /// </summary>
    public bool IsCarOnRoad(int carX, int carWidth)
    {
        int roadLeft = CenterX - Width / 2;
        int roadRight = CenterX + Width / 2;
        int carLeft = carX;
        int carRight = carX + carWidth;

        return carLeft >= roadLeft && carRight <= roadRight;
    }

    /// <summary>
    /// Gets the distance from car to the nearest road edge
    /// </summary>
    public int GetDistanceToEdge(int carX, int carWidth)
    {
        int roadLeft = CenterX - Width / 2;
        int roadRight = CenterX + Width / 2;
        int carLeft = carX;
        int carRight = carX + carWidth;

        if (IsCarOnRoad(carX, carWidth))
        {
            int distToLeftEdge = carLeft - roadLeft;
            int distToRightEdge = roadRight - carRight;
            return Math.Min(distToLeftEdge, distToRightEdge);
        }

        return -1; // Off road
    }
}

namespace Mtf.Games.F1;

/// <summary>
/// A short piece of the track at a given distance. X positions are lateral positions in the same units as the cars.
/// The curve bends the road on the screen and pushes the cars to the outside of the corner.
/// </summary>
public class RoadSegment
{
    public RoadSegment(
        int centerX,
        float width,
        int distance,
        float curve = 0f,
        IReadOnlyList<RoadsideTree>? trees = null,
        IReadOnlyList<RoadHazard>? hazards = null)
    {
        CenterX = centerX;
        Width = width;
        Distance = distance;
        Curve = curve;
        Trees = trees ?? [];
        Hazards = hazards ?? [];
    }

    /// <summary>
    /// The lateral position of the center of the road (0-100, where 50 is the middle of the world).
    /// </summary>
    public int CenterX { get; set; }

    /// <summary>
    /// The width of the road in game units, the curbs included. Narrower road = harder to navigate.
    /// </summary>
    public float Width { get; set; }

    /// <summary>
    /// Distance of the segment from the start line.
    /// </summary>
    public int Distance { get; set; }

    /// <summary>
    /// Curvature of the track: positive turns right, negative turns left, 0 is straight.
    /// </summary>
    public float Curve { get; set; }

    /// <summary>
    /// Trees beside this piece of the road.
    /// </summary>
    public IReadOnlyList<RoadsideTree> Trees { get; }

    /// <summary>
    /// Oil slicks and potholes on this piece of the road.
    /// </summary>
    public IReadOnlyList<RoadHazard> Hazards { get; }

    public float Left => CenterX - Width / 2f;

    public float Right => CenterX + Width / 2f;

    /// <summary>
    /// Checks if a car is within the road boundaries
    /// </summary>
    public bool IsCarOnRoad(float carX, float carWidth)
    {
        return carX >= Left && carX + carWidth <= Right;
    }

    /// <summary>
    /// Gets the distance from car to the nearest road edge
    /// </summary>
    public int GetDistanceToEdge(int carX, int carWidth)
    {
        if (!IsCarOnRoad(carX, carWidth))
        {
            return -1; // Off road
        }

        return (int)MathF.Min(carX - Left, Right - (carX + carWidth));
    }
}

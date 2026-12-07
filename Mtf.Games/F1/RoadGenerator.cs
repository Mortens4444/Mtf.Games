namespace Mtf.Games.F1;

/// <summary>
/// Generates the track piece by piece: straights and soft, medium and hard corners.
/// The curvature eases in and out, so a corner tightens and opens gradually. The road narrows in the corners,
/// and trees grow beside it.
/// </summary>
public class RoadGenerator
{
    public const int RoadCenterX = 50;
    public const float SoftCurve = 0.012f;
    public const float MediumCurve = 0.02f;
    public const float HardCurve = 0.03f;

    /// <summary>
    /// The most the curvature changes from one segment to the next.
    /// </summary>
    public const float CurveEasing = 0.0015f;

    /// <summary>
    /// A tree beside the road keeps at least this much room from the road edge.
    /// </summary>
    public const float MinTreeGap = 5f;

    /// <summary>
    /// At least this many segments follow each other between two hazards.
    /// </summary>
    public const int MinHazardGap = 40;

    /// <summary>
    /// The first hazard comes after this distance.
    /// </summary>
    public const int FirstHazardDistance = 60;

    private const int InitialStraightDistance = 40;
    private const float StartWidth = 60f;
    private const float WidthEasing = 0.35f;
    private const float ObstacleTreeChance = 0.07f;
    private const float SceneryTreeChance = 0.16f;
    private const float HazardChance = 0.015f;
    private const float HazardRoadMargin = 4f;

    private readonly Random random;
    private float curve;
    private float targetCurve;
    private float width;
    private float targetWidth;
    private int sectionRemaining;
    private int lastTurnDirection;
    private bool inCorner;
    private int segmentsSinceHazard;

    public RoadGenerator(int seed = 0)
    {
        random = new Random(seed != 0 ? seed : Environment.TickCount);
        width = StartWidth;
        targetWidth = StartWidth;
        lastTurnDirection = 1;
    }

    private RoadGenerator(RoadGenerator source, Random random)
    {
        this.random = random;
        curve = source.curve;
        targetCurve = source.targetCurve;
        width = source.width;
        targetWidth = source.targetWidth;
        sectionRemaining = source.sectionRemaining;
        lastTurnDirection = source.lastTurnDirection;
        inCorner = source.inCorner;
        segmentsSinceHazard = source.segmentsSinceHazard;
    }

    /// <summary>
    /// Generates the next road segment
    /// </summary>
    public RoadSegment GenerateNextSegment(int distance)
    {
        if (distance <= InitialStraightDistance)
        {
            curve = 0f;
            targetCurve = 0f;
            sectionRemaining = 0;
            inCorner = false;
        }
        else
        {
            if (sectionRemaining <= 0)
            {
                StartNextSection();
            }

            sectionRemaining--;
            curve = Approach(curve, targetCurve, CurveEasing);
            width = Approach(width, targetWidth, WidthEasing);
        }

        var hazards = distance >= FirstHazardDistance ? GenerateHazards() : null;
        return new RoadSegment(RoadCenterX, width, distance, curve, GenerateTrees(), hazards);
    }

    /// <summary>
    /// Generates multiple segments ahead for peeking at upcoming road
    /// </summary>
    public List<RoadSegment> GenerateSegmentsAhead(int currentDistance, int segmentsNeeded)
    {
        var preview = new RoadGenerator(this, new Random(random.Next()));
        var segments = new List<RoadSegment>(segmentsNeeded);

        for (int i = 0; i < segmentsNeeded; i++)
        {
            segments.Add(preview.GenerateNextSegment(currentDistance + i));
        }

        return segments;
    }

    private void StartNextSection()
    {
        if (!inCorner)
        {
            // Mostly the corners alternate, sometimes the track turns the same way again.
            StartCorner(random.NextDouble() < 0.6 ? -lastTurnDirection : lastTurnDirection);
        }
        else if (random.NextDouble() < 0.3)
        {
            // An S bend: the next corner follows at once, to the other side.
            StartCorner(-lastTurnDirection);
        }
        else
        {
            inCorner = false;
            targetCurve = 0f;
            targetWidth = 60f + random.NextSingle() * 10f;
            sectionRemaining = random.Next(25, 71);
        }
    }

    private void StartCorner(int direction)
    {
        inCorner = true;
        lastTurnDirection = direction;

        int kind = random.Next(100);
        if (kind < 45)
        {
            targetCurve = direction * SoftCurve;
            targetWidth = 56f + random.NextSingle() * 6f;
            sectionRemaining = random.Next(50, 91);
        }
        else if (kind < 80)
        {
            targetCurve = direction * MediumCurve;
            targetWidth = 52f + random.NextSingle() * 6f;
            sectionRemaining = random.Next(40, 71);
        }
        else
        {
            targetCurve = direction * HardCurve;
            targetWidth = 46f + random.NextSingle() * 6f;
            sectionRemaining = random.Next(30, 51);
        }
    }

    private List<RoadsideTree>? GenerateTrees()
    {
        List<RoadsideTree>? trees = null;

        for (int side = -1; side <= 1; side += 2)
        {
            float edge = RoadCenterX + side * width / 2f;

            // Close to the road: a car that runs wide can hit it.
            if (random.NextSingle() < ObstacleTreeChance)
            {
                (trees ??= []).Add(CreateTree(edge + side * (MinTreeGap + random.NextSingle() * 16f)));
            }

            // Further out: scenery.
            if (random.NextSingle() < SceneryTreeChance)
            {
                (trees ??= []).Add(CreateTree(edge + side * (24f + random.NextSingle() * 60f)));
            }
        }

        return trees;
    }

    private List<RoadHazard>? GenerateHazards()
    {
        segmentsSinceHazard++;
        if (segmentsSinceHazard < MinHazardGap || random.NextSingle() >= HazardChance)
        {
            return null;
        }

        segmentsSinceHazard = 0;
        var kind = random.NextDouble() < 0.5 ? HazardKind.Oil : HazardKind.Pothole;
        var hazard = new RoadHazard(RoadCenterX, kind, 0.8f + random.NextSingle() * 0.4f);

        // Anywhere on the asphalt, not on the curbs.
        float left = RoadCenterX - width / 2f + HazardRoadMargin + hazard.HalfWidth;
        float right = RoadCenterX + width / 2f - HazardRoadMargin - hazard.HalfWidth;
        return [hazard with { X = left + random.NextSingle() * MathF.Max(0f, right - left) }];
    }

    private RoadsideTree CreateTree(float x)
    {
        var kind = random.NextDouble() < 0.45 ? TreeKind.Pine : TreeKind.Round;
        return new RoadsideTree(x, kind, 0.8f + random.NextSingle() * 0.5f);
    }

    private static float Approach(float value, float target, float step)
    {
        return value < target
            ? MathF.Min(target, value + step)
            : MathF.Max(target, value - step);
    }
}

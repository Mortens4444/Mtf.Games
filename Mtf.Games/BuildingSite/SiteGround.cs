namespace Mtf.Games.BuildingSite;

/// <summary>
/// The ground of the building site as a square grid of heights in metres, one sample every <see cref="Cell"/> metres.
/// The heights are kept as single precision numbers, as the browser version keeps them, while every calculation runs
/// in double precision. The machines dig it out round a point (never deeper than a floor), heap it up round a point,
/// and press it towards an even level under the drum of the roller.
/// </summary>
public sealed class SiteGround
{
    private readonly float[] heights;
    private readonly float[] firstHeights;

    /// <param name="size">The length of a side of the square in metres.</param>
    /// <param name="cell">The distance of two samples in metres.</param>
    /// <param name="heightOf">The height of the ground at the start, at a point given by its x and z.</param>
    public SiteGround(double size, double cell, Func<double, double, double> heightOf)
    {
        ArgumentNullException.ThrowIfNull(heightOf);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(size);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(cell);

        Size = size;
        Cell = cell;
        Count = (int)RoundHalfUp(size / cell) + 1;
        heights = new float[Count * Count];
        firstHeights = new float[Count * Count];
        for (var row = 0; row < Count; row++)
        {
            for (var column = 0; column < Count; column++)
            {
                var height = (float)heightOf(column * cell - size / 2, row * cell - size / 2);
                heights[row * Count + column] = height;
                firstHeights[row * Count + column] = height;
            }
        }
    }

    /// <summary>
    /// The length of a side of the square in metres. The middle of the square is the point 0, 0.
    /// </summary>
    public double Size { get; }

    /// <summary>
    /// The distance of two samples in metres.
    /// </summary>
    public double Cell { get; }

    /// <summary>
    /// The number of samples along a side.
    /// </summary>
    public int Count { get; }

    /// <summary>
    /// The number of all samples. A sample is found by its index: its row times <see cref="Count"/> plus its column.
    /// </summary>
    public int Length => heights.Length;

    /// <summary>
    /// Counts the changes made by digging, heaping and rolling. A drawing or a measurement made at the same count is still valid.
    /// </summary>
    public int ChangeCount { get; private set; }

    public float HeightOf(int index) => heights[index];

    /// <summary>
    /// The height of the sample before the machines changed it.
    /// </summary>
    public float FirstHeightOf(int index) => firstHeights[index];

    public int IndexOf(int column, int row) => row * Count + column;

    /// <summary>
    /// Where the sample of the index lies, in metres.
    /// </summary>
    public (double X, double Z) PointOf(int index) => PointOf(index % Count, index / Count);

    public (double X, double Z) PointOf(int column, int row) => (column * Cell - Size / 2, row * Cell - Size / 2);

    /// <summary>
    /// The height anywhere between the samples, blended from the four samples around the point.
    /// </summary>
    public double HeightAt(double x, double z)
    {
        var (columnAt, rowAt) = GridPositionOf(x, z);
        var column = (int)Math.Max(0, Math.Min(Count - 2, Math.Floor(columnAt)));
        var row = (int)Math.Max(0, Math.Min(Count - 2, Math.Floor(rowAt)));
        var across = Math.Max(0, Math.Min(1, columnAt - column));
        var down = Math.Max(0, Math.Min(1, rowAt - row));
        double At(int right, int below) => heights[(row + below) * Count + column + right];
        return At(0, 0) * (1 - across) * (1 - down) + At(1, 0) * across * (1 - down) + At(0, 1) * (1 - across) * down + At(1, 1) * across * down;
    }

    /// <summary>
    /// Digs round the point: at most <paramref name="depth"/> metres in the middle, less towards the rim,
    /// and never below the floor of a sample.
    /// </summary>
    /// <returns>The volume taken in cubic metres.</returns>
    public double Dig(double x, double z, double radius, double depth, Func<int, double> floor)
    {
        ArgumentNullException.ThrowIfNull(floor);

        var taken = 0.0;
        VisitRound(x, z, radius, (index, weight) =>
        {
            var lowest = floor(index);
            var cut = Math.Max(0, Math.Min(depth * weight, heights[index] - lowest));
            heights[index] = (float)(heights[index] - cut);
            taken += cut * Cell * Cell;
        });
        ChangeCount++;
        return taken;
    }

    /// <summary>
    /// Heaps the volume up round the point, the most in the middle. All of it stays on the ground.
    /// </summary>
    public void Pile(double x, double z, double radius, double volume)
    {
        var weight = 0.0;
        VisitRound(x, z, radius, (_, part) => weight += part);
        if (weight == 0)
        {
            return;
        }

        VisitRound(x, z, radius, (index, part) => heights[index] = (float)(heights[index] + volume * part / weight / (Cell * Cell)));
        ChangeCount++;
    }

    /// <summary>
    /// Presses the footprint of a drum: a rectangle round the point turned by the yaw, <paramref name="width"/> across and
    /// <paramref name="length"/> along. Every sample under it goes the <paramref name="rate"/> part of the way to its level;
    /// a sample without a level of its own goes towards the mean height under the drum.
    /// </summary>
    /// <returns>The number of samples under the drum.</returns>
    public int Roll(double x, double z, double yaw, double width, double length, Func<int, double?> level, double rate)
    {
        ArgumentNullException.ThrowIfNull(level);

        var cells = new List<int>();
        var cosine = Math.Cos(yaw);
        var sine = Math.Sin(yaw);
        VisitRound(x, z, double.Hypot(width, length) / 2 + Cell, (index, _) =>
        {
            var (pointX, pointZ) = PointOf(index);
            var offsetX = pointX - x;
            var offsetZ = pointZ - z;
            var across = offsetX * cosine - offsetZ * sine;
            var along = offsetX * sine + offsetZ * cosine;
            if (Math.Abs(across) <= width / 2 && Math.Abs(along) <= length / 2)
            {
                cells.Add(index);
            }
        });
        if (cells.Count == 0)
        {
            return 0;
        }

        var sum = 0.0;
        foreach (var index in cells)
        {
            sum += heights[index];
        }

        var mean = sum / cells.Count;
        foreach (var index in cells)
        {
            var target = level(index) ?? mean;
            heights[index] = (float)(heights[index] + (target - heights[index]) * rate);
        }

        ChangeCount++;
        return cells.Count;
    }

    // JavaScript rounds a half up, towards the larger number; the footprints of the tools depend on it.
    private static double RoundHalfUp(double value) => Math.Floor(value + 0.5);

    private (double Column, double Row) GridPositionOf(double x, double z) => ((x + Size / 2) / Cell, (z + Size / 2) / Cell);

    // The samples closer to the point than the radius, each with its weight: 1 in the middle, 0 at the rim.
    private void VisitRound(double x, double z, double radius, Action<int, double> visit)
    {
        var (columnAt, rowAt) = GridPositionOf(x, z);
        var reach = (int)Math.Ceiling(radius / Cell);
        var middleColumn = (int)RoundHalfUp(columnAt);
        var middleRow = (int)RoundHalfUp(rowAt);
        for (var row = Math.Max(0, middleRow - reach); row <= Math.Min(Count - 1, middleRow + reach); row++)
        {
            for (var column = Math.Max(0, middleColumn - reach); column <= Math.Min(Count - 1, middleColumn + reach); column++)
            {
                var distance = double.Hypot(column - columnAt, row - rowAt) * Cell;
                if (distance < radius)
                {
                    var share = distance / radius;
                    visit(row * Count + column, 1 - share * share);
                }
            }
        }
    }
}

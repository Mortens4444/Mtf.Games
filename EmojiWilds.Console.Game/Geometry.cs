namespace EmojiWilds.Console.Game;

internal enum Direction
{
    None,
    Up,
    Down,
    Left,
    Right
}

/// <summary>
/// A cell of the map. A cell is two terminal columns wide and one row high, so it looks almost square.
/// </summary>
internal readonly record struct Position(int X, int Y)
{
    public Position Offset(int dx, int dy) => new(X + dx, Y + dy);

    public Position Step(Direction direction)
    {
        var (dx, dy) = direction.Delta();
        return new Position(X + dx, Y + dy);
    }

    public int ChebyshevDistance(Position other) => Math.Max(Math.Abs(X - other.X), Math.Abs(Y - other.Y));

    public int ManhattanDistance(Position other) => Math.Abs(X - other.X) + Math.Abs(Y - other.Y);

    public double Distance(Position other)
    {
        var dx = X - other.X;
        var dy = Y - other.Y;
        return Math.Sqrt(dx * dx + dy * dy);
    }
}

internal static class Directions
{
    public static readonly Direction[] All = [Direction.Up, Direction.Down, Direction.Left, Direction.Right];

    /// <summary>
    /// The eight directions of the lava bombs of a volcano.
    /// </summary>
    public static readonly (int Dx, int Dy)[] Compass = [(0, -1), (1, -1), (1, 0), (1, 1), (0, 1), (-1, 1), (-1, 0), (-1, -1)];

    public static (int Dx, int Dy) Delta(this Direction direction) => direction switch
    {
        Direction.Up => (0, -1),
        Direction.Down => (0, 1),
        Direction.Left => (-1, 0),
        Direction.Right => (1, 0),
        _ => (0, 0)
    };

    public static Direction Opposite(this Direction direction) => direction switch
    {
        Direction.Up => Direction.Down,
        Direction.Down => Direction.Up,
        Direction.Left => Direction.Right,
        Direction.Right => Direction.Left,
        _ => Direction.None
    };

    /// <summary>
    /// The direction that brings <paramref name="from"/> closer to <paramref name="to"/> along the longer axis.
    /// </summary>
    public static Direction Toward(Position from, Position to)
    {
        var dx = to.X - from.X;
        var dy = to.Y - from.Y;
        if (dx == 0 && dy == 0)
        {
            return Direction.None;
        }

        if (Math.Abs(dx) >= Math.Abs(dy))
        {
            return dx > 0 ? Direction.Right : Direction.Left;
        }

        return dy > 0 ? Direction.Down : Direction.Up;
    }
}

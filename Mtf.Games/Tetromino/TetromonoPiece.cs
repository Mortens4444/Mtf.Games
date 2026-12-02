using System.Drawing;

namespace Mtf.Games.Tetromino;

public enum PieceType
{
    I, // Cyan
    O, // Yellow
    T, // Purple
    S, // Green
    Z, // Red
    L, // Orange
    J  // Blue
}

public class TetromonoPiece
{
    private int x;
    private int y;
    private int rotation;
    public PieceType Type { get; set; }

    public TetromonoPiece(PieceType type, int x, int y)
    {
        Type = type;
        this.x = x;
        this.y = y;
        rotation = 0;
    }

    public int X
    {
        get => x;
        set => x = value;
    }

    public int Y
    {
        get => y;
        set => y = value;
    }

    public int Rotation
    {
        get => rotation;
        set => rotation = value % 4;
    }

    public Color GetColor()
    {
        return Type switch
        {
            PieceType.I => Color.Cyan,
            PieceType.O => Color.Yellow,
            PieceType.T => Color.Magenta,
            PieceType.S => Color.Lime,
            PieceType.Z => Color.Red,
            PieceType.L => Color.Orange,
            PieceType.J => Color.Blue,
            _ => Color.White
        };
    }

    /// <summary>
    /// Gets the block positions relative to the piece origin for the current rotation.
    /// Each piece is 4x4, so coordinates are 0-3.
    /// </summary>
    public (int, int)[] GetBlockPositions()
    {
        return Type switch
        {
            PieceType.I => GetIShape(),
            PieceType.O => GetOShape(),
            PieceType.T => GetTShape(),
            PieceType.S => GetSShape(),
            PieceType.Z => GetZShape(),
            PieceType.L => GetLShape(),
            PieceType.J => GetJShape(),
            _ => []
        };
    }

    private (int, int)[] GetIShape()
    {
        return Rotation switch
        {
            0 or 2 => [(0, 1), (1, 1), (2, 1), (3, 1)],
            _ => [(1, 0), (1, 1), (1, 2), (1, 3)]
        };
    }

    private (int, int)[] GetOShape()
    {
        // O piece doesn't rotate
        return [(1, 0), (2, 0), (1, 1), (2, 1)];
    }

    private (int, int)[] GetTShape()
    {
        return Rotation switch
        {
            0 => [(1, 0), (0, 1), (1, 1), (2, 1)],
            1 => [(1, 0), (1, 1), (2, 1), (1, 2)],
            2 => [(0, 1), (1, 1), (2, 1), (1, 2)],
            _ => [(1, 0), (0, 1), (1, 1), (1, 2)]
        };
    }

    private (int, int)[] GetSShape()
    {
        return Rotation switch
        {
            0 or 2 => [(1, 0), (2, 0), (0, 1), (1, 1)],
            _ => [(1, 0), (1, 1), (2, 1), (2, 2)]
        };
    }

    private (int, int)[] GetZShape()
    {
        return Rotation switch
        {
            0 or 2 => [(0, 0), (1, 0), (1, 1), (2, 1)],
            _ => [(2, 0), (1, 1), (2, 1), (1, 2)]
        };
    }

    private (int, int)[] GetLShape()
    {
        return Rotation switch
        {
            0 => [(0, 0), (0, 1), (1, 1), (2, 1)],
            1 => [(1, 0), (2, 0), (1, 1), (1, 2)],
            2 => [(0, 1), (1, 1), (2, 1), (2, 2)],
            _ => [(1, 0), (1, 1), (1, 2), (0, 2)]
        };
    }

    private (int, int)[] GetJShape()
    {
        return Rotation switch
        {
            0 => [(2, 0), (0, 1), (1, 1), (2, 1)],
            1 => [(1, 0), (1, 1), (1, 2), (2, 2)],
            2 => [(0, 1), (1, 1), (2, 1), (0, 2)],
            _ => [(0, 0), (1, 0), (1, 1), (1, 2)]
        };
    }
}

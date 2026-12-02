namespace Mtf.Games.Tetromino;

/// <summary>
/// Represents the game grid for Tetromino.
/// Grid is 10 columns x 20 rows.
/// </summary>
public class TetromoniGrid
{
    private const int Width = 10;
    private const int Height = 20;

    // 0 = empty, 1 = filled
    private readonly byte[,] grid = new byte[Height, Width];

    public int GridWidth => Width;
    public int GridHeight => Height;

    public TetromoniGrid()
    {
        Clear();
    }

    public void Clear()
    {
        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
            {
                grid[y, x] = 0;
            }
        }
    }

    public bool CanPlacePiece(TetromonoPiece piece)
    {
        var blocks = piece.GetBlockPositions();
        foreach (var (bx, by) in blocks)
        {
            int gridX = piece.X + bx;
            int gridY = piece.Y + by;

            if (gridX < 0 || gridX >= Width || gridY < 0 || gridY >= Height)
            {
                return false;
            }

            if (grid[gridY, gridX] != 0)
            {
                return false;
            }
        }
        return true;
    }

    public void PlacePiece(TetromonoPiece piece)
    {
        var blocks = piece.GetBlockPositions();
        foreach (var (bx, by) in blocks)
        {
            int gridX = piece.X + bx;
            int gridY = piece.Y + by;

            if (gridY >= 0 && gridY < Height && gridX >= 0 && gridX < Width)
            {
                grid[gridY, gridX] = 1;
            }
        }
    }

    public bool IsGameOver()
    {
        // Check if top rows are filled
        for (int x = 0; x < Width; x++)
        {
            if (grid[0, x] != 0)
            {
                return true;
            }
        }
        return false;
    }

    public int ClearLines()
    {
        int linesCleared = 0;

        for (int y = Height - 1; y >= 0; y--)
        {
            if (IsLineFull(y))
            {
                RemoveLine(y);
                linesCleared++;
                y++; // Check this row again since we shifted lines down
            }
        }

        return linesCleared;
    }

    private bool IsLineFull(int row)
    {
        for (int x = 0; x < Width; x++)
        {
            if (grid[row, x] == 0)
            {
                return false;
            }
        }
        return true;
    }

    private void RemoveLine(int row)
    {
        // Shift all rows above down
        for (int y = row; y > 0; y--)
        {
            for (int x = 0; x < Width; x++)
            {
                grid[y, x] = grid[y - 1, x];
            }
        }

        // Clear top row
        for (int x = 0; x < Width; x++)
        {
            grid[0, x] = 0;
        }
    }

    public bool IsCellFilled(int x, int y)
    {
        if (x < 0 || x >= Width || y < 0 || y >= Height)
        {
            return false;
        }
        return grid[y, x] != 0;
    }

    public byte[,] GetGridCopy()
    {
        return (byte[,])grid.Clone();
    }
}

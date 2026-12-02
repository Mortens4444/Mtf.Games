namespace Mtf.Games.Tetromino;

public static class PieceFactory
{
    private static readonly Random random = new(Environment.TickCount);

    public static TetromonoPiece CreateRandomPiece()
    {
        var type = (PieceType)random.Next(0, 7);
        // Spawn at top center of grid (column 3, row 0)
        return new TetromonoPiece(type, 3, 0);
    }

    public static TetromonoPiece CreatePieceOfType(PieceType type)
    {
        return new TetromonoPiece(type, 3, 0);
    }
}

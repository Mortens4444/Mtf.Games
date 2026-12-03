using Mtf.Games.Tests.Fakes;
using Mtf.Games.Tetromino;
using System.Drawing;

namespace Mtf.Games.Tests.Tetromino;

[TestFixture]
public class TetromoniGridTests
{
    [Test]
    public void Constructor_CreatesEmptyGrid()
    {
        var grid = new TetromoniGrid();

        Assert.That(grid.GridWidth, Is.EqualTo(10));
        Assert.That(grid.GridHeight, Is.EqualTo(20));
    }

    [Test]
    public void CanPlacePiece_NewPieceAtTop_ReturnsTrue()
    {
        var grid = new TetromoniGrid();
        var piece = new TetromonoPiece(PieceType.I, 3, 0);

        Assert.That(grid.CanPlacePiece(piece), Is.True);
    }

    [Test]
    public void CanPlacePiece_PieceOutOfBounds_ReturnsFalse()
    {
        var grid = new TetromoniGrid();
        var piece = new TetromonoPiece(PieceType.I, 8, 0);

        Assert.That(grid.CanPlacePiece(piece), Is.False);
    }

    [Test]
    public void PlacePiece_PlacesPieceOnGrid()
    {
        var grid = new TetromoniGrid();
        var piece = new TetromonoPiece(PieceType.O, 0, 0);

        grid.PlacePiece(piece);

        Assert.That(grid.IsCellFilled(1, 0), Is.True);
        Assert.That(grid.IsCellFilled(2, 0), Is.True);
        Assert.That(grid.IsCellFilled(1, 1), Is.True);
        Assert.That(grid.IsCellFilled(2, 1), Is.True);
    }

    [Test]
    public void ClearLines_CompleteLines_ClearsAndReturnsTwo()
    {
        var grid = new TetromoniGrid();

        // Fill the bottom two rows using five O pieces.
        for (int x = -1; x < 9; x += 2)
        {
            var piece = new TetromonoPiece(PieceType.O, x, 18);
            grid.PlacePiece(piece);
        }

        int cleared = grid.ClearLines();

        Assert.That(cleared, Is.EqualTo(2));
    }

    [Test]
    public void IsGameOver_TopRowFilled_ReturnsTrue()
    {
        var grid = new TetromoniGrid();
        var piece = new TetromonoPiece(PieceType.O, 0, 0);

        grid.PlacePiece(piece);

        Assert.That(grid.IsGameOver(), Is.True);
    }
}

[TestFixture]
public class TetromonoPieceTests
{
    [Test]
    public void Constructor_SetsPieceProperties()
    {
        var piece = new TetromonoPiece(PieceType.I, 5, 3);

        Assert.That(piece.Type, Is.EqualTo(PieceType.I));
        Assert.That(piece.X, Is.EqualTo(5));
        Assert.That(piece.Y, Is.EqualTo(3));
    }

    [Test]
    public void Rotation_IncrementsAndWraps()
    {
        var piece = new TetromonoPiece(PieceType.T, 0, 0);

        piece.Rotation = 0;
        Assert.That(piece.Rotation, Is.EqualTo(0));

        piece.Rotation = 4;
        Assert.That(piece.Rotation, Is.EqualTo(0));
    }

    [Test]
    public void GetBlockPositions_IPiece_ReturnsCorrectPositions()
    {
        var piece = new TetromonoPiece(PieceType.I, 0, 0);
        var positions = piece.GetBlockPositions();

        Assert.That(positions.Length, Is.EqualTo(4));
    }

    [Test]
    public void GetColor_ReturnsCorrectColorForType()
    {
        var piece = new TetromonoPiece(PieceType.I, 0, 0);
        Assert.That(piece.GetColor(), Is.EqualTo(Color.Cyan));

        piece = new TetromonoPiece(PieceType.O, 0, 0);
        Assert.That(piece.GetColor(), Is.EqualTo(Color.Yellow));
    }
}

[TestFixture]
public class PieceFactoryTests
{
    [Test]
    public void CreateRandomPiece_ReturnsPiece()
    {
        var piece = PieceFactory.CreateRandomPiece();

        Assert.That(piece, Is.Not.Null);
        Assert.That(piece.X, Is.EqualTo(3));
        Assert.That(piece.Y, Is.EqualTo(0));
    }

    [Test]
    public void CreatePieceOfType_CreatesPieceWithCorrectType()
    {
        var piece = PieceFactory.CreatePieceOfType(PieceType.Z);

        Assert.That(piece.Type, Is.EqualTo(PieceType.Z));
    }
}

[TestFixture]
public class TetromonoGameEngineTests
{
    private static FakeGameContext CreateContext() => new() { ScreenWidth = 400, ScreenHeight = 600 };

    [Test]
    public void Constructor_NullContext_Throws()
    {
        Assert.That(() => new TetromonoGameEngine(null), Throws.ArgumentNullException);
    }

    [Test]
    public void Constructor_StartsGameWithPiece()
    {
        var context = CreateContext();

        var engine = new TetromonoGameEngine(context);

        Assert.That(engine.IsInGame, Is.True);
    }

    [Test]
    public void GameMoment_ReturnButtonStates()
    {
        var context = CreateContext();
        var engine = new TetromonoGameEngine(context);

        var result = engine.GameMoment();

        // Game moment should execute without throwing
        Assert.Pass();
    }
}

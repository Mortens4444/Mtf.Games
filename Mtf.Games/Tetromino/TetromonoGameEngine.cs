using Mtf.Drawing;
using Mtf.Games.General;
using Mtf.Games.General.Arcade;
using Mtf.Games.Interfaces;
using System.Drawing;

namespace Mtf.Games.Tetromino;

public class TetromonoGameEngine : GameEngineBase
{
    private TetromoniGrid grid = null!;
    private TetromonoPiece? currentPiece;
    private TetromonoPiece? nextPiece;
    private ScoreCounter scoreCounter = new();
    private int linesClearedTotal = 0;
    private int fallSpeed = 30; // Speed in milliseconds
    private int fallCounter = 0;
    private DirectionHandler? directionHandler;

    public TetromonoGameEngine(IGameContext? gameContext) : base(gameContext)
    {
    }

    // The layout of a window. A host with a smaller screen (a terminal) overrides it.

    /// <summary>
    /// Width and height of a cell of the grid, in pixels.
    /// </summary>
    protected virtual int CellSize => 20;

    /// <summary>
    /// The left edge of the grid.
    /// </summary>
    protected virtual int LeftMargin => 50;

    /// <summary>
    /// The top edge of the grid. The score line is above it.
    /// </summary>
    protected virtual int TopMargin => 50;

    /// <summary>
    /// The distance of the score line from the top of the grid.
    /// </summary>
    protected virtual int ScoreGap => 25;

    protected override void StartNewGame()
    {
        grid = new TetromoniGrid();
        scoreCounter = new ScoreCounter();
        currentPiece = PieceFactory.CreateRandomPiece();
        nextPiece = PieceFactory.CreateRandomPiece();
        directionHandler = new DirectionHandler(new DummyDirectable());
        linesClearedTotal = 0;
        fallCounter = 0;
        inGame = true;
        message = GameOver;
    }

    public override IButtonStates? GameMoment()
    {
        if (!inGame)
        {
            return null;
        }

        fallCounter++;

        if (currentPiece == null)
        {
            Lost();
            return null;
        }

        // Move piece down based on fall speed
        if (fallCounter >= fallSpeed)
        {
            fallCounter = 0;
            if (!MoveCurrentPieceDown())
            {
                // Piece can't move down, place it and spawn new piece
                grid.PlacePiece(currentPiece);

                // Clear completed lines
                int linesCleared = grid.ClearLines();
                int points = linesCleared switch
                {
                    1 => 40,
                    2 => 100,
                    3 => 300,
                    4 => 1200,
                    _ => 0
                };
                scoreCounter.Add(points);
                linesClearedTotal += linesCleared;

                // Spawn new piece
                currentPiece = nextPiece;
                nextPiece = PieceFactory.CreateRandomPiece();

                // Check if new piece fits
                if (!grid.CanPlacePiece(currentPiece))
                {
                    Lost();
                    return null;
                }
            }
        }

        // Handle input
        HandleInput();

        // Draw game
        DrawGame();

        return directionHandler?.HandleKeyPress(gameContext);
    }

    private bool MoveCurrentPieceDown()
    {
        if (currentPiece == null)
            return false;

        currentPiece.Y++;
        if (grid.CanPlacePiece(currentPiece))
        {
            return true;
        }

        currentPiece.Y--;
        return false;
    }

    private void HandleInput()
    {
        if (currentPiece == null)
            return;

        var buttonStates = gameContext.GetButtonStates();
        if (buttonStates == null)
            return;

        // Left
        if (buttonStates.IsLeftButtonPressed())
        {
            currentPiece.X--;
            if (!grid.CanPlacePiece(currentPiece))
            {
                currentPiece.X++;
            }
        }

        // Right
        if (buttonStates.IsRightButtonPressed())
        {
            currentPiece.X++;
            if (!grid.CanPlacePiece(currentPiece))
            {
                currentPiece.X--;
            }
        }

        // Down (soft drop)
        if (buttonStates.IsDownButtonPressed())
        {
            if (MoveCurrentPieceDown())
            {
                scoreCounter.Add(1);
            }
        }

        // Rotate (Up)
        if (buttonStates.IsUpButtonPressed())
        {
            int originalRotation = currentPiece.Rotation;
            currentPiece.Rotation++;

            if (!grid.CanPlacePiece(currentPiece))
            {
                currentPiece.Rotation = originalRotation;
            }
        }
    }

    private void DrawGame()
    {
        // Draw grid background
        gameContext.DrawBox(LeftMargin, TopMargin, 
            grid.GridWidth * CellSize, grid.GridHeight * CellSize, 
            false, Color.Black);

        // Draw placed blocks
        var gridCopy = grid.GetGridCopy();
        for (int y = 0; y < grid.GridHeight; y++)
        {
            for (int x = 0; x < grid.GridWidth; x++)
            {
                if (gridCopy[y, x] != 0)
                {
                    DrawCell(x, y, Color.DarkGray, fill: true);
                }
            }
        }

        // Draw current falling piece
        if (currentPiece != null)
        {
            var blocks = currentPiece.GetBlockPositions();
            var color = currentPiece.GetColor();
            foreach (var (bx, by) in blocks)
            {
                int gridX = currentPiece.X + bx;
                int gridY = currentPiece.Y + by;

                if (gridY >= 0 && gridY < grid.GridHeight && gridX >= 0 && gridX < grid.GridWidth)
                {
                    DrawCell(gridX, gridY, color, fill: true);
                }
            }
        }

        // Draw next piece preview (optional - could be implemented later)
        // if (nextPiece != null) { ... }

        // Draw score at the top left corner
        gameContext.DrawLabel(LeftMargin, TopMargin - ScoreGap, $"Score: {scoreCounter.Score}  Lines: {linesClearedTotal}", FontType.Normal, Color.Black);
    }

    private void DrawCell(int gridX, int gridY, Color color, bool fill = true)
    {
        float x = LeftMargin + gridX * CellSize;
        float y = TopMargin + gridY * CellSize;
        gameContext.DrawBox(x, y, CellSize, CellSize, fill, color);

        if (!fill)
        {
            gameContext.DrawBox(x, y, CellSize, CellSize, false);
        }
    }

    // Dummy directable for DirectionHandler
    private class DummyDirectable : IDirectable
    {
        public Direction Direction { get; set; }

        public void ChangeDirection(Direction newDirection)
        {
            Direction = newDirection;
        }
    }
}

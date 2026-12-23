using Mtf.Games.Interfaces;
using Mtf.Games.Tetromino;

namespace Tetromino.Console.Game;

/// <summary>
/// Tetromino on a terminal: the score on the first text row, the grid from the third one,
/// its cells as large as the height of the window allows and the grid centered.
/// A cell of two pixels is two characters wide and one text row high.
/// </summary>
internal sealed class ConsoleTetrominoGameEngine(IGameContext? context) : TetromonoGameEngine(context)
{
    protected override int TopMargin => 4;

    protected override int ScoreGap => 4;

    // The last pixel row stays free for the bottom edge of the grid.
    protected override int CellSize => Math.Max(1, (gameContext.ScreenHeight - TopMargin - 1) / TetromoniGrid.Rows);

    protected override int LeftMargin => Math.Max(0, (gameContext.ScreenWidth - TetromoniGrid.Columns * CellSize) / 2);
}

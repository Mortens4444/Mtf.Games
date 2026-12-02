using Mtf.Games.General;
using Mtf.Games.WinForms;

namespace Tetromino.WinForms.Game;

/// <summary>
/// Custom GameForm for Tetromino with larger default window size.
/// </summary>
public class TetromonoGameForm : GameForm
{
    public TetromonoGameForm(string title, Func<WinFormsGameContext, GameEngineBase> createEngine, int frameTime = 50)
        : base(title, createEngine, frameTime)
    {
        // Set larger window size for Tetromino
        Width = 600;
        Height = 600;
    }
}

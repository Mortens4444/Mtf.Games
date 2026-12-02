using Mtf.Games.F1;
using Mtf.Games.General;
using Mtf.Games.WinForms;

namespace F1.WinForms.Game;

/// <summary>
/// Custom GameForm for F1 Racing with appropriate window size for racing game.
/// </summary>
public class F1GameForm : GameForm
{
    public F1GameForm(string title, Func<WinFormsGameContext, GameEngineBase> createEngine, int frameTime = 50)
        : base(title, createEngine, frameTime)
    {
        // Set window size appropriate for racing game
        Width = 800;
        Height = 600;
    }
}

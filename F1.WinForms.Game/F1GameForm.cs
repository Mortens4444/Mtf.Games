using Mtf.Games.General;
using Mtf.Games.WinForms;

namespace F1.WinForms.Game;

/// <summary>
/// Custom GameForm for F1 Racing with appropriate window size for racing game.
/// </summary>
public class F1GameForm : GameForm
{
    public F1GameForm(string title, Func<WinFormsGameContext, GameEngineBase> createEngine, int frameTime = 33)
        : base(title, createEngine, frameTime)
    {
        Width = 1200;
        Height = 900;
    }
}

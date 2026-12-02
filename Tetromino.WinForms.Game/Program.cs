using Mtf.Games.Tetromino;
using Mtf.Games.WinForms;

namespace Tetromino.WinForms.Game;

internal static class Program
{
    /// <summary>
    ///  The main entry point for the application.
    /// </summary>
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        Application.Run(new TetromonoGameForm("Mtf Tetromino", context => new TetromonoGameEngine(context)));
    }
}

using Mtf.Games.F1;
using Mtf.Games.WinForms;

namespace F1.WinForms.Game;

internal static class Program
{
    /// <summary>
    ///  The main entry point for the application.
    /// </summary>
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        Application.Run(new F1GameForm("Mtf F1 Racing", context => new F1GameEngine(context, F1CameraMode.Chase)));
    }
}

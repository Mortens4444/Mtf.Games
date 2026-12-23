using Mtf.Games.Driving;
using Mtf.Games.General;
using Mtf.Games.Interfaces;
using Mtf.Games.WinForms;

namespace Driving.WinForms.Game;

internal static class Program
{
    private static readonly string[] Credits =
    [
        "Driving by the Highway Code, a Mtf.Games sample",
        "",
        "Up: gas    Down: brake, pressed again at a standstill: reverse",
        "Left / Right: steer    Q / E: indicators",
        "V: view (north up, heading up, overview, driver's seat)",
        "Enter: back onto the road    Space: pause",
        "Esc: menu    F11: full screen"
    ];

    private static readonly MenuAppearance Appearance = new(
        BackdropTop: Color.FromArgb(30, 44, 58),
        BackdropBottom: Color.FromArgb(62, 88, 70),
        Title: Color.FromArgb(255, 214, 64),
        TitleShadow: Color.FromArgb(12, 18, 24),
        Item: Color.FromArgb(232, 238, 242),
        Selected: Color.FromArgb(198, 40, 40),
        SelectedText: Color.White,
        Hint: Color.FromArgb(169, 212, 255),
        SelectionAccent: Color.FromArgb(255, 214, 64));

    /// <summary>
    ///  The main entry point for the application.
    /// </summary>
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        Application.Run(new GameForm("Mtf Driving", CreateMenu, 33)
        {
            Width = 1200,
            Height = 900
        });
    }

    private static MenuGameEngine CreateMenu(IGameContext context) =>
        new(context, "DRIVING", game => new DrivingGameEngine(game), Credits) { Appearance = Appearance, Settings = DrivingGameEngine.Settings };
}

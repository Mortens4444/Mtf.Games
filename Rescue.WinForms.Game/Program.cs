using Mtf.Games.General;
using Mtf.Games.Interfaces;
using Mtf.Games.Rescue;
using Mtf.Games.WinForms;

namespace Rescue.WinForms.Game;

internal static class Program
{
    private static readonly string[] Credits =
    [
        "Rescue, a Mtf.Games sample",
        "",
        "Arrows: drive (down pressed again at a standstill: reverse)",
        "Space: work, hold it for the water cannon or the ladder",
        "T: the fire engine's tool, water cannon or ladder",
        "V: view (north up, heading up, overview, driver's seat)",
        "Enter: next unit    1, 2, 3: fire engine, police car, ambulance",
        "Fire: stop beside the house and hold Space",
        "People at the windows: T for the ladder, stop under the window, hold Space",
        "Accident: stop by the injured, Space, then to the hospital",
        "Thief: drive into them",
        "Esc: menu    F11: full screen"
    ];

    private static readonly MenuAppearance Appearance = new(
        BackdropTop: Color.FromArgb(20, 24, 44),
        BackdropBottom: Color.FromArgb(70, 30, 34),
        Title: Color.FromArgb(255, 106, 42),
        TitleShadow: Color.FromArgb(10, 10, 20),
        Item: Color.FromArgb(236, 238, 244),
        Selected: Color.FromArgb(31, 78, 156),
        SelectedText: Color.White,
        Hint: Color.FromArgb(169, 212, 255),
        SelectionAccent: Color.FromArgb(74, 163, 255));

    /// <summary>
    ///  The main entry point for the application.
    /// </summary>
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        Application.Run(new GameForm("Mtf Rescue", CreateMenu, 33)
        {
            Width = 1200,
            Height = 900
        });
    }

    private static MenuGameEngine CreateMenu(IGameContext context) =>
        new(context, "RESCUE", game => new RescueGameEngine(game), Credits) { Appearance = Appearance, Settings = RescueGameEngine.Settings };
}

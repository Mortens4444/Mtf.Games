using Mtf.Games.BuildingSite;
using Mtf.Games.General;
using Mtf.Games.Interfaces;
using Mtf.Games.WinForms;

namespace BuildingSite.WinForms.Game;

internal static class Program
{
    private static readonly string[] Credits =
    [
        "Building Site, a Mtf.Games sample",
        "after the building site game of Mtf.ImageTo3D",
        "",
        "Arrows: drive    Space: dig, dump, unload, pour",
        "Enter: next machine    1 2 3 4: pick a machine",
        "P: pause    R: start again",
        "Esc: menu    F11: full screen"
    ];

    // The colors of the site: dark soil, the yellow of the machines, the orange of the cones.
    private static readonly MenuAppearance Appearance = new(
        BackdropTop: Color.FromArgb(36, 28, 20),
        BackdropBottom: Color.FromArgb(96, 74, 46),
        Title: Color.FromArgb(242, 178, 27),
        TitleShadow: Color.FromArgb(18, 12, 6),
        Item: Color.FromArgb(240, 230, 210),
        Selected: Color.FromArgb(122, 91, 58),
        SelectedText: Color.FromArgb(255, 246, 225),
        Hint: Color.FromArgb(196, 180, 150),
        SelectionAccent: Color.FromArgb(255, 122, 26));

    /// <summary>
    ///  The main entry point for the application.
    /// </summary>
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();

        // 30 moments a second: the site runs two steps of a sixtieth of a second in every moment.
        Application.Run(new GameForm("Mtf Building Site", CreateMenu, frameTime: 33)
        {
            Width = 1200,
            Height = 900
        });
    }

    private static MenuGameEngine CreateMenu(IGameContext context) =>
        new(context, "BUILDING SITE", game => new BuildingSiteGameEngine(game), Credits) { Appearance = Appearance };
}

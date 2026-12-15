using Mtf.Games.Airwolf;
using Mtf.Games.General;
using Mtf.Games.General.Arcade;
using Mtf.Games.Interfaces;
using Mtf.Games.WinForms;

namespace Airwolf.WinForms.Game;

internal static class Program
{
    private static readonly string[] Credits =
    [
        "Airwolf, a Mtf.Games sample",
        "",
        "Arrows: fly    Space: fire    Enter: bomb",
        "Esc: menu    F11: full screen"
    ];

    private static readonly MenuAppearance Appearance = new(
        BackdropTop: Color.FromArgb(15, 26, 43),
        BackdropBottom: Color.FromArgb(48, 67, 76),
        Title: Color.FromArgb(250, 225, 185),
        TitleShadow: Color.FromArgb(8, 17, 26),
        Item: Color.FromArgb(227, 240, 240),
        Selected: Color.FromArgb(48, 99, 109),
        SelectedText: Color.FromArgb(251, 249, 236),
        Hint: Color.FromArgb(182, 206, 211),
        SelectionAccent: Color.FromArgb(238, 182, 111),
        Backdrop: DrawMenuBackdrop);

    /// <summary>
    ///  The main entry point for the application.
    /// </summary>
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        Application.Run(new GameForm(
            "Mtf Airwolf",
            CreateMenu)
        {
            FullScreen = true
        });
    }

    private static MenuGameEngine CreateMenu(IGameContext context) =>
        new(context, "AIRWOLF", game => new AirwolfGameEngine(game), Credits) { Appearance = Appearance };

    private static void DrawMenuBackdrop(IGameContext context)
    {
        var field = new RectangleF(0, 0, context.ScreenWidth, context.ScreenHeight);
        if (context is IAirwolfSceneryCanvas scenery)
        {
            scenery.DrawAirwolfScenery(field, scroll: 780f, dusk: true);
            context.DrawBox(0, 0, field.Width, field.Height, true, Color.FromArgb(166, 12, 25, 37));
            return;
        }

        context.DrawBox(0, 0, field.Width, field.Height, true, Appearance.BackdropTop);
    }
}

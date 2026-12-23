using Mtf.Games.BuildingSite;
using Mtf.Games.Console;
using Mtf.Games.General;
using System.Drawing;

string[] credits =
[
    "Building Site, a Mtf.Games sample",
    "",
    "Arrows: drive    Space: dig, dump, unload, pour",
    "Enter: next machine    1 2 3 4: pick a machine",
    "P: pause    R: start again    Esc: menu"
];

// The colors of the site: dark soil, the yellow of the machines, the orange of the cones.
var appearance = new MenuAppearance(
    BackdropTop: Color.FromArgb(36, 28, 20),
    BackdropBottom: Color.FromArgb(96, 74, 46),
    Title: Color.FromArgb(242, 178, 27),
    TitleShadow: Color.FromArgb(18, 12, 6),
    Item: Color.FromArgb(240, 230, 210),
    Selected: Color.FromArgb(122, 91, 58),
    SelectedText: Color.FromArgb(255, 246, 225),
    Hint: Color.FromArgb(196, 180, 150),
    SelectionAccent: Color.FromArgb(255, 122, 26));

// The window of a terminal with 24 bit colors, the larger the better: every character is one pixel wide,
// and the whole plot is fitted into the height of the window.
using var context = new ConsoleGameContext();

var engine = new MenuGameEngine(context, "BUILDING SITE", game => new BuildingSiteGameEngine(game), credits) { Appearance = appearance };

// Ctrl+C ends the game loop, and the terminal gets its screen back from the thread that draws on it.
System.Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    engine.RequestStop();
};

try
{
    // 30 moments a second: the site runs two steps of a sixtieth of a second in every moment.
    engine.GameLoop(33);
}
catch
{
    // An unhandled exception ends the process without disposing the context: the error would be written into the game screen.
    context.Dispose();
    throw;
}

using Airwolf.Console.Game;
using Mtf.Games.Console;
using Mtf.Games.General;

string[] credits =
[
    "Airwolf, a Mtf.Games sample",
    "",
    "Arrows: fly    Space: fire    Enter: bomb",
    "Esc: menu"
];

// The window of a terminal with 24 bit colors, the larger the better: every character is one pixel wide.
using var context = new ConsoleGameContext();

var engine = new MenuGameEngine(context, "AIRWOLF", game => new ConsoleAirwolfGameEngine(game), credits);

// Ctrl+C ends the game loop, and the terminal gets its screen back from the thread that draws on it.
System.Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    engine.RequestStop();
};

try
{
    engine.GameLoop(50);
}
catch
{
    // An unhandled exception ends the process without disposing the context: the error would be written into the game screen.
    context.Dispose();
    throw;
}

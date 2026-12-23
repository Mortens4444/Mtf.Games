using F1.Console.Game;
using Mtf.Games.Console;
using Mtf.Games.General;

string[] credits =
[
    "F1, a Mtf.Games sample",
    "",
    "Up: accelerate    Down: brake    Left / Right: steer",
    "Enter: chase / top-down camera    Esc: menu"
];

// The window of a terminal with 24 bit colors, the larger the better: every character is one pixel wide.
using var context = new ConsoleGameContext();

var engine = new MenuGameEngine(context, "F1", game => new ConsoleF1GameEngine(game), credits);

// Ctrl+C ends the game loop, and the terminal gets its screen back from the thread that draws on it.
System.Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    engine.RequestStop();
};

try
{
    // 30 frames per second: the start lights count in frames.
    engine.GameLoop(33);
}
catch
{
    // An unhandled exception ends the process without disposing the context: the error would be written into the game screen.
    context.Dispose();
    throw;
}

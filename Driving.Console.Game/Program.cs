using Mtf.Games.Console;
using Mtf.Games.Driving;
using Mtf.Games.General;

string[] credits =
[
    "Driving by the Highway Code, a Mtf.Games sample",
    "",
    "Up: gas    Down: brake, again at a standstill: reverse",
    "Left / Right: steer    Q / E: indicators    V: view",
    "Enter: back onto the road    Space: pause    Esc: menu"
];

// The window of a terminal with 24 bit colors, the larger the better: every character is one pixel wide.
using var context = new ConsoleGameContext();

var engine = new MenuGameEngine(context, "DRIVING", game => new DrivingGameEngine(game), credits) { Settings = DrivingGameEngine.Settings };

// Ctrl+C ends the game loop, and the terminal gets its screen back from the thread that draws on it.
System.Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    engine.RequestStop();
};

try
{
    // 30 game moments a second: the town moves in real time.
    engine.GameLoop(33);
}
catch
{
    // An unhandled exception ends the process without disposing the context: the error would be written into the game screen.
    context.Dispose();
    throw;
}

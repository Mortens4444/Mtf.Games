using Mtf.Games.Console;
using Mtf.Games.General;
using Mtf.Games.Rescue;

string[] credits =
[
    "Rescue, a Mtf.Games sample",
    "",
    "Arrows: drive    Space: work, hold it for the water or the ladder",
    "T: water cannon or ladder (fire engine)    V: view",
    "Enter: next unit    1, 2, 3: fire, police, ambulance",
    "Esc: menu"
];

// The window of a terminal with 24 bit colors, the larger the better: every character is one pixel wide.
using var context = new ConsoleGameContext();

var engine = new MenuGameEngine(context, "RESCUE", game => new RescueGameEngine(game), credits) { Settings = RescueGameEngine.Settings };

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

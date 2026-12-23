using Mtf.Games.Console;
using Mtf.Games.General;
using System.Drawing;
using Tetromino.Console.Game;

string[] credits =
[
    "Tetromino, a Mtf.Games sample",
    "",
    "Left / Right: move    Up: rotate    Down: drop faster",
    "Esc: menu"
];

// The grid and the score are black, as on a white window. The terminal needs 24 bit colors: every character is one pixel wide.
using var context = new ConsoleGameContext { Background = Color.White };

var engine = new MenuGameEngine(context, "TETROMINO", game => new ConsoleTetrominoGameEngine(game), credits);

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

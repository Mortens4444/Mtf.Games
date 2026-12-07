using EmojiWilds;
using EmojiWilds.Console.Game;
using System.Diagnostics;

if (System.Console.IsInputRedirected || System.Console.IsOutputRedirected)
{
    System.Console.Error.WriteLine("Emoji Wilds needs an interactive terminal with emoji and 24 bit colors, for example Windows Terminal.");
    return 1;
}

var app = new App(App.RandomFrom(args));
var terminal = new Terminal();
try
{
    Run(app, terminal);
}
catch
{
    // The terminal gets its screen back first, so the error is not written into the game.
    terminal.Dispose();
    throw;
}

terminal.Dispose();
return 0;

// Reads the keys, plays a game moment and draws a frame ten times a second.
static void Run(App app, Terminal terminal)
{
    var clock = Stopwatch.StartNew();
    var next = clock.ElapsedMilliseconds;
    while (app.IsRunning)
    {
        for (var i = 0; i < 32 && System.Console.KeyAvailable; i++)
        {
            app.HandleKey(System.Console.ReadKey(intercept: true));
        }

        if (!app.IsRunning)
        {
            break;
        }

        terminal.Present(app.Tick(terminal.Columns, terminal.Rows));

        next += App.TickMilliseconds;
        var wait = next - clock.ElapsedMilliseconds;
        if (wait > 0)
        {
            Thread.Sleep((int)wait);
        }
        else if (wait < -500)
        {
            // The program was stopped (for example by a selection in the window): no hurry to catch up.
            next = clock.ElapsedMilliseconds;
        }
    }
}

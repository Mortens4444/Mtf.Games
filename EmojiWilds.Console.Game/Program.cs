using EmojiWilds.Console.Game;
using System.Globalization;

if (System.Console.IsInputRedirected || System.Console.IsOutputRedirected)
{
    System.Console.Error.WriteLine("Emoji Wilds needs an interactive terminal with emoji and 24 bit colors, for example Windows Terminal.");
    return 1;
}

// "--seed 42" plays the same maps again.
var seedIndex = Array.IndexOf(args, "--seed");
var random = seedIndex >= 0 && seedIndex + 1 < args.Length && int.TryParse(args[seedIndex + 1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var seed)
    ? new Random(seed)
    : new Random();

var terminal = new Terminal();
try
{
    new App(terminal, random).Run();
}
catch
{
    // The terminal gets its screen back first, so the error is not written into the game.
    terminal.Dispose();
    throw;
}

terminal.Dispose();
return 0;
